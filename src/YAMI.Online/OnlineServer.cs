using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Threading.Channels;
using YAMI.Core;

namespace YAMI.Online;

/// <summary>
/// The online duel server (O03), wherever it runs: handshake, lobby and one serial loop per match, over WebSockets that others accept.
/// The rules run only in <see cref="MatchSession"/>; this class moves messages. See docs/architecture/online-mode.md.
/// </summary>
public sealed class OnlineServer
{
    private readonly Dictionary<ushort, Card> catalog;
    private readonly string catalogHash;
    private readonly Action<string> log;
    /// <summary>Unpredictable by default; tests fix it.</summary>
    private readonly Func<int> matchSeed;
    private readonly object lobbyLock = new();
    // A player waiting for an opponent, by room. A hosted game (2-Player Duel) is Listed: guests see it in GamesMessage.
    private readonly Dictionary<string, (Connection Connection, MatchPlayer Player, bool Listed, long Order)> waiting = [];
    // Guests looking at the list of hosted games; each gets a new GamesMessage when the list changes.
    private readonly HashSet<Connection> browsers = [];
    private long waitingOrder;
    private int hostedCount;
    // Matches in progress, for spectators (O08) and the status page; a match leaves when it ends.
    private readonly Dictionary<string, MatchHost> running = [];
    private int matchCount;

    /// <summary>The server's default move time limit (appsettings <c>Online:MoveTimeoutSeconds</c>).</summary>
    public static readonly TimeSpan DefaultMoveTimeout = TimeSpan.FromMinutes(5);

    /// <param name="matchLogDirectory">Where each match writes its readable log (<see cref="MatchLog"/>) as
    /// <c>&lt;matchId&gt;.log</c>; null writes none.</param>
    public OnlineServer(IEnumerable<Card> cards, Action<string>? log = null, TimeSpan? moveTimeout = null,
        string? matchLogDirectory = null, Func<int>? matchSeed = null)
    {
        this.matchSeed = matchSeed ?? (() => RandomNumberGenerator.GetInt32(1, int.MaxValue));
        MoveTimeout = moveTimeout ?? DefaultMoveTimeout;
        MatchLogDirectory = string.IsNullOrWhiteSpace(matchLogDirectory) ? null : Path.GetFullPath(matchLogDirectory);
        var list = cards.ToArray();
        catalog = list.GroupBy(c => c.Id).ToDictionary(g => g.Key, g => g.First());
        catalogHash = OnlineIdentity.CatalogHash(list);
        this.log = log ?? (_ => { });
    }

    public int MatchesStarted => matchCount;

    /// <summary>How long the side that must move (<see cref="Duel.ExpectedActor"/>) has after the server settles; it loses
    /// the match when the time runs out. The clock restarts with every accepted move.</summary>
    public TimeSpan MoveTimeout { get; }

    /// <summary>The folder of the per-match readable logs, or null.</summary>
    public string? MatchLogDirectory { get; }

    /// <summary>What the status page shows.</summary>
    public ServerStatus Status() => new("YAMI online duel server", OnlineProtocol.Version, OnlineIdentity.Build, catalogHash, matchCount, MoveTimeout.TotalSeconds, RunningMatches());

    /// <summary>One player's or spectator's connection, until it ends. Whoever accepted the socket disposes of it: YAMI.Server (ASP.NET Core), or
    /// the game of a player who hosts (<see cref="LanHost"/>).</summary>
    public async Task HandleAsync(WebSocket socket, CancellationToken cancellation)
    {
        var connection = new Connection(socket, cancellation);
        try
        {
            if (await connection.ReceiveAsync() is not HelloMessage hello)
            { connection.Fail("The first message must be hello."); return; }
            if (hello.Protocol != OnlineProtocol.Version)
            { connection.Fail($"Protocol {hello.Protocol} is not supported (server: {OnlineProtocol.Version})."); return; }
            if (hello.Build != OnlineIdentity.Build)
            { connection.Fail($"Build {hello.Build} differs from the server's {OnlineIdentity.Build}."); return; }
            if (hello.CatalogHash != catalogHash)
            { connection.Fail("The card catalogue (data.dat) differs from the server's."); return; }

            var entry = await connection.ReceiveAsync();
            if (entry is WatchMessage watch)
            {
                await WatchAsync(connection, watch);
                return;
            }
            if (entry is BrowseMessage or JoinGameMessage)
            {
                // A guest: it sees the hosted games until it joins one that is still there. One who found the game on the local network
                // (LanBrowser) asks for it at once.
                if (entry is BrowseMessage) Browse(connection);
                for (var next = entry as JoinGameMessage; ; next = null)
                {
                    var request = next ?? await connection.ReceiveAsync();
                    if (request is null) return;
                    if (request is BrowseMessage) { connection.Send(Games()); continue; }
                    if (request is not JoinGameMessage joinGame) { connection.Fail("Expected joinGame."); return; }
                    if (Resolve(connection, joinGame.Name, joinGame.Deck, joinGame.Persona) is not { } guest) return;
                    if (EnterGame(connection, guest, joinGame.Game)) break;
                    connection.Send(new JoinRefusedMessage(joinGame.Game, "The game is no longer available."));
                }
            }
            else if (entry is HostMessage host)
            {
                if (Resolve(connection, host.Name, host.Deck, host.Persona) is not { } player) return;
                if (!Host(connection, player)) { connection.Fail(NameTaken(player.Name)); return; }
            }
            else if (entry is JoinMessage join)
            {
                if (Resolve(connection, join.Name, join.Deck, join.Persona) is not { } player) return;
                Enter(connection, player, join.Room);
            }
            else { connection.Fail("Expected join, host, browse or watch."); return; }

            while (await connection.ReceiveAsync() is { } message)
            {
                if (connection.Match is { } match) match.Post(connection.Side, message);
                else { connection.Fail("Not in a match yet."); return; }
            }
        }
        catch (Exception ex) when (ex is WebSocketException or InvalidDataException or System.Text.Json.JsonException or OperationCanceledException)
        {
            log($"connection: {ex.GetType().Name}: {ex.Message}");
            connection.Fail("Malformed message or broken connection.");
        }
        finally
        {
            Leave(connection);
            connection.Match?.Post(connection.Side, null);
            connection.Watching?.Unwatch(connection);
            await connection.Completion;
        }
    }

    /// <summary>A spectator: it gets the match from its start, then follows it; whatever it sends is refused.</summary>
    private async Task WatchAsync(Connection connection, WatchMessage watch)
    {
        MatchHost? host;
        lock (lobbyLock)
            host = watch.MatchId is { } id ? running.GetValueOrDefault(id)
                : running.Values.Where(m => m.Room == (watch.Room ?? "").Trim()).OrderByDescending(m => m.Number).FirstOrDefault();
        if (host is null || !host.Watch(connection))
        {
            connection.Fail("No running match " + (watch.MatchId ?? $"in room '{watch.Room}'") + ".");
            return;
        }
        connection.Watching = host;
        while (await connection.ReceiveAsync() is { } message)
            connection.Send(new RejectedMessage(message is SubmitIntentMessage submit ? submit.ClientSeq : 0,
                "A spectator cannot move."));
    }

    /// <summary>The matches in progress, as the status page lists them.</summary>
    public IReadOnlyList<RunningMatch> RunningMatches()
    {
        lock (lobbyLock)
            return [.. running.Values.OrderBy(m => m.Number).Select(m => m.Describe())];
    }

    /// <summary>The player of a join/host/joinGame request, or null after failing the connection (bad deck or persona).</summary>
    private MatchPlayer? Resolve(Connection connection, string name, OnlineDeck deck, string? requestedPersona)
    {
        if (!OnlineIdentity.TryResolveDeck(deck, catalog, out var main, out var fusion, out string deckError))
        { connection.Fail(deckError); return null; }
        if (!OnlinePersonas.TryNormalize(requestedPersona, out string? persona))
        { connection.Fail($"Unknown persona {requestedPersona} (known: {string.Join(", ", OnlinePersonas.Known)})."); return null; }
        return new(OnlineIdentity.CleanName(name), main, fusion, persona);
    }

    /// <summary>A room join: the first player in a room waits, the second starts the match.</summary>
    private void Enter(Connection connection, MatchPlayer player, string? room)
    {
        string key = (room ?? "").Trim();
        MatchHost? host = null;
        bool listChanged;
        lock (lobbyLock)
        {
            if (waiting.Remove(key, out var opponent))
            {
                listChanged = opponent.Listed;
                host = StartMatch(key, opponent.Connection, opponent.Player, connection, player);
            }
            else
            {
                listChanged = false;
                waiting[key] = (connection, player, false, ++waitingOrder);
            }
        }
        if (listChanged) NotifyBrowsers();
        if (host is null) connection.Send(new WaitingMessage(key.Length == 0 ? null : key));
        else host.Start();
    }

    /// <summary>A hosted game (2-Player Duel): a room of its own, listed for guests until one joins it. False when a listed game already has that
    /// name: the guests could not tell them apart.</summary>
    private bool Host(Connection connection, MatchPlayer player)
    {
        string id;
        lock (lobbyLock)
        {
            if (waiting.Values.Any(game => game.Listed && game.Player.Name.Equals(player.Name, StringComparison.OrdinalIgnoreCase))) return false;
            id = $"g{++hostedCount}-{RandomNumberGenerator.GetHexString(4, lowercase: true)}";
            waiting[id] = (connection, player, true, ++waitingOrder);
        }
        connection.Send(new WaitingMessage(id));
        NotifyBrowsers();
        return true;
    }

    /// <summary>What a player is told when somebody already hosts under that name.</summary>
    public static string NameTaken(string name) => $"{name} is already hosting a game. Go back and choose another name.";

    /// <summary>A guest joins a hosted game; false when the game is gone (taken, or its host left).</summary>
    private bool EnterGame(Connection connection, MatchPlayer player, string game)
    {
        MatchHost? host = null;
        lock (lobbyLock)
        {
            if (!waiting.TryGetValue(game, out var opponent) || !opponent.Listed) return false;
            waiting.Remove(game);
            browsers.Remove(connection);
            host = StartMatch(game, opponent.Connection, opponent.Player, connection, player);
        }
        NotifyBrowsers();
        host.Start();
        return true;
    }

    private void Browse(Connection connection)
    {
        lock (lobbyLock) browsers.Add(connection);
        connection.Send(Games());
    }

    /// <summary>The hosted games waiting for a guest, oldest first.</summary>
    public IReadOnlyList<OpenGame> OpenGames()
    {
        lock (lobbyLock)
            return [.. waiting.Where(w => w.Value.Listed).OrderBy(w => w.Value.Order)
                .Select(w => new OpenGame(w.Key, w.Value.Player.Name))];
    }

    private GamesMessage Games() => new(OpenGames());

    private void NotifyBrowsers()
    {
        Connection[] targets;
        lock (lobbyLock) targets = [.. browsers];
        if (targets.Length == 0) return;
        var games = Games();
        foreach (var target in targets) target.Send(games);
    }

    /// <summary>Under <see cref="lobbyLock"/>: the match of two waiting players, first one on side 0.</summary>
    private MatchHost StartMatch(string key, Connection first, MatchPlayer firstPlayer, Connection second, MatchPlayer secondPlayer)
    {
        int id = Interlocked.Increment(ref matchCount);
        string matchId = $"m{id}-{RandomNumberGenerator.GetHexString(6, lowercase: true)}";
        var file = OpenMatchLog(matchId);
        var session = new MatchSession(matchId, firstPlayer, secondPlayer, matchSeed(),
            file is null ? null : file.WriteLine);
        var host = new MatchHost(session, [first, second], log, MoveTimeout, file, id, key,
            [firstPlayer, secondPlayer], ended => { lock (lobbyLock) running.Remove(ended.Session.MatchId); });
        running[matchId] = host;
        return host;
    }

    private StreamWriter? OpenMatchLog(string matchId)
    {
        if (MatchLogDirectory is null) return null;
        try
        {
            Directory.CreateDirectory(MatchLogDirectory);
            return new StreamWriter(Path.Combine(MatchLogDirectory, matchId + ".log")) { AutoFlush = true };
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            log($"{matchId}: no match log ({ex.Message})");
            return null;
        }
    }

    /// <summary>The readable log file of a match, when <see cref="MatchLogDirectory"/> is set.</summary>
    public string? MatchLogPath(string matchId) =>
        MatchLogDirectory is null ? null : Path.Combine(MatchLogDirectory, matchId + ".log");

    private void Leave(Connection connection)
    {
        bool listChanged = false;
        lock (lobbyLock)
        {
            browsers.Remove(connection);
            foreach (var entry in waiting.Where(e => e.Value.Connection == connection).ToArray())
            {
                waiting.Remove(entry.Key);
                listChanged |= entry.Value.Listed;
            }
        }
        if (listChanged) NotifyBrowsers();
    }

    /// <summary>One client socket: a single writer task sends queued messages in order.</summary>
    private sealed class Connection
    {
        private readonly WebSocket socket;
        private readonly CancellationToken cancellation;
        private readonly Channel<OnlineMessage> outgoing = Channel.CreateUnbounded<OnlineMessage>(new() { SingleReader = true });

        public Connection(WebSocket socket, CancellationToken cancellation)
        {
            this.socket = socket;
            this.cancellation = cancellation;
            Completion = Task.Run(WriteAsync);
        }

        public Task Completion { get; }
        public volatile MatchHost? Match;
        public int Side;
        // A spectator connection (O08): never a side of the match, so leaving does not forfeit anything.
        public volatile MatchHost? Watching;

        public Task<OnlineMessage?> ReceiveAsync() => OnlineSocket.ReceiveAsync(socket, cancellation);

        public void Send(OnlineMessage message) => outgoing.Writer.TryWrite(message);

        public void Close() => outgoing.Writer.TryComplete();

        public void Fail(string reason)
        {
            Send(new ErrorMessage(reason));
            Close();
        }

        private async Task WriteAsync()
        {
            try
            {
                await foreach (var message in outgoing.Reader.ReadAllAsync(cancellation))
                    await OnlineSocket.SendAsync(socket, message, cancellation);
                if (socket.State is WebSocketState.Open or WebSocketState.CloseReceived)
                    await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "", cancellation);
            }
            catch (Exception ex) when (ex is WebSocketException or OperationCanceledException) { }
        }
    }

    /// <summary>The serial loop of one match: socket readers post here, only this loop touches the duel.</summary>
    private sealed class MatchHost
    {
        private readonly MatchSession session;
        private readonly Connection[] connections;
        private readonly Action<string> log;
        private readonly TimeSpan moveTimeout;
        // A message from a side, a disconnect (null message), or a clock that ran out (Clock = the move it timed).
        // A spectator arriving (Watcher) or leaving (Watcher + Unwatch) goes through the same loop.
        private readonly record struct Inbound(int Side, OnlineMessage? Message, long? Clock = null,
            Connection? Watcher = null, bool Unwatch = false);
        private readonly Channel<Inbound> inbox = Channel.CreateUnbounded<Inbound>(new() { SingleReader = true });
        private long clockSeq = -1;
        private readonly StreamWriter? matchLog;
        private readonly IReadOnlyList<MatchPlayer> players;
        private readonly Action<MatchHost> ended;
        // Every message sent to both sides, from the start: a spectator replays it to rebuild the duel.
        private readonly List<OnlineMessage> history = [];
        private readonly List<Connection> spectators = [];
        private MatchStartedMessage? spectatorStart;
        private int spectatorCount;

        public MatchHost(MatchSession session, Connection[] connections, Action<string> log, TimeSpan moveTimeout,
            StreamWriter? matchLog, int number, string room, IReadOnlyList<MatchPlayer> players, Action<MatchHost> ended)
        {
            Number = number;
            Room = room;
            this.players = players;
            this.ended = ended;
            this.matchLog = matchLog;
            this.moveTimeout = moveTimeout;
            this.session = session;
            this.connections = connections;
            this.log = log;
            for (int side = 0; side < 2; side++)
            {
                connections[side].Side = side;
                connections[side].Match = this;
            }
        }

        public MatchSession Session => session;
        public int Number { get; }
        public string Room { get; }

        /// <summary>A message from a side, or null when that side disconnected.</summary>
        public void Post(int side, OnlineMessage? message) => inbox.Writer.TryWrite(new(side, message));

        /// <summary>Add a spectator; false once the match has ended.</summary>
        public bool Watch(Connection watcher) => inbox.Writer.TryWrite(new(-1, null, Watcher: watcher));

        public void Unwatch(Connection watcher) => inbox.Writer.TryWrite(new(-1, null, Watcher: watcher, Unwatch: true));

        public RunningMatch Describe() => new(session.MatchId, Room.Length == 0 ? null : Room,
            [.. session.Players.Select((p, side) => new RunningSeat(side, p.Name, p.Persona))], session.Seq,
            Volatile.Read(ref spectatorCount));

        public void Start()
        {
            log($"{session.MatchId}: started, seed {session.Seed}");
            _ = Task.Run(RunAsync);
        }

        private async Task RunAsync()
        {
            try
            {
                Route(session.Start());
                await foreach (var (side, message, clock, watcher, unwatch) in inbox.Reader.ReadAllAsync())
                {
                    if (watcher is not null)
                    {
                        if (unwatch) spectators.Remove(watcher);
                        else AddSpectator(watcher);
                        Volatile.Write(ref spectatorCount, spectators.Count);
                        continue;
                    }
                    if (session.Ended) continue; // drain: only spectators are still served
                    if (clock is long timed)
                    {
                        // Only the clock of the current position counts: an accepted move since then restarted it.
                        if (timed == session.Seq) Route(session.Abandon(side, MatchEndReason.Timeout));
                        continue;
                    }
                    Route(message is null ? session.Abandon(side, MatchEndReason.Disconnect) : session.Receive(side, message));
                }
            }
            catch (Exception ex)
            {
                // A rules fault: end the match for both instead of leaving it hanging.
                log($"{session.MatchId}: fault: {ex}");
                foreach (var connection in connections.Concat(spectators))
                    connection.Send(new ErrorMessage("The match stopped on a server error."));
            }
            finally
            {
                inbox.Writer.TryComplete();
                ended(this);
                log($"{session.MatchId}: ended, winner {session.Duel.Winner?.ToString() ?? "-"}, {session.Seq} moves, " +
                    $"{spectators.Count} spectators at the end");
                matchLog?.Dispose();
                foreach (var connection in connections.Concat(spectators)) connection.Close();
            }
        }

        private void AddSpectator(Connection watcher)
        {
            if (spectatorStart is null) { watcher.Fail("The match has not started yet."); return; }
            watcher.Send(spectatorStart);
            foreach (var message in history) watcher.Send(message);
            if (session.Ended) { watcher.Close(); return; }
            spectators.Add(watcher);
        }

        private void Route(IReadOnlyList<Outbound> outbound)
        {
            foreach (var o in outbound)
            {
                for (int side = 0; side < 2; side++)
                    if (o.To is null || o.To == side) connections[side].Send(o.Message);
                if (o.Message is MatchStartedMessage { YourSide: 0 } start)
                    spectatorStart = start with { YourSide = OnlineProtocol.SpectatorSide };
                if (o.To is not null) continue; // a rejection concerns only its sender
                history.Add(o.Message);
                foreach (var spectator in spectators) spectator.Send(o.Message);
            }
            if (session.Ended) { inbox.Writer.TryComplete(); return; }
            StartClock();
        }

        /// <summary>Start the move clock of the side that must act, once per accepted move (a rejected one keeps it running).</summary>
        private void StartClock()
        {
            if (clockSeq == session.Seq || session.Duel.ExpectedActor is not int actor) return;
            long seq = clockSeq = session.Seq;
            _ = Task.Delay(moveTimeout).ContinueWith(_ => inbox.Writer.TryWrite(new(actor, null, seq)), TaskScheduler.Default);
        }
    }
}

/// <summary>A match in progress on the status page.</summary>
public sealed record RunningMatch(string MatchId, string? Room, IReadOnlyList<RunningSeat> Seats, long Moves, int Spectators);

public sealed record RunningSeat(int Side, string Name, string? Persona);

/// <summary>The status page of a server.</summary>
public sealed record ServerStatus(string Service, int Protocol, string Build, string CatalogHash, int Matches, double MoveTimeoutSeconds, IReadOnlyList<RunningMatch> Running);
