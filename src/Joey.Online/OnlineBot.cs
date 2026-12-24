using System.Net.WebSockets;
using Joey.Core;

namespace Joey.Online;

/// <summary>
/// A headless CPU client over WebSocket (O03): hello, join, then the CPU plays its side on a
/// <see cref="MatchClient"/> mirror until the match ends. Used by tests and by <c>Joey.Lab online-bot</c>.
/// </summary>
/// <summary>How a client enters the lobby: a room join, a hosted 2-Player game, or a guest of one.</summary>
public enum OnlineLobbyEntry { Room, Host, Guest }

public static class OnlineBot
{
    public sealed record Outcome(MatchClient? Client, int Moves, string? Failure, ErrorMessage? ServerError);

    /// <param name="persona">The character this CPU seat reacts as (O06); the AI is the same for every persona.</param>
    /// <param name="moveDelay">A pause before each own move, so that people can follow the match.</param>
    /// <param name="lobby">How to enter: <see cref="OnlineLobbyEntry.Room"/> (a <see cref="JoinMessage"/> with
    /// <paramref name="room"/>), <see cref="OnlineLobbyEntry.Host"/> (open a 2-Player game) or
    /// <see cref="OnlineLobbyEntry.Guest"/> (browse and join the oldest hosted game, or ask for <paramref name="game"/> at once).</param>
    public static async Task<Outcome> RunAsync(Uri server, string name, OnlineDeck deck, IEnumerable<Card> catalog,
        string? room = null, CancellationToken cancellation = default, Action<string>? log = null,
        string? persona = "joey", TimeSpan? moveDelay = null, OnlineLobbyEntry lobby = OnlineLobbyEntry.Room, string? game = null)
    {
        var cards = catalog.ToArray();
        var byId = cards.GroupBy(c => c.Id).ToDictionary(g => g.Key, g => g.First());
        using var socket = new ClientWebSocket();
        await socket.ConnectAsync(server, cancellation);
        await OnlineSocket.SendAsync(socket, OnlineIdentity.Hello(cards), cancellation);
        await OnlineSocket.SendAsync(socket, lobby switch
        {
            OnlineLobbyEntry.Host => new HostMessage(name, deck, persona),
            OnlineLobbyEntry.Guest => game is null ? new BrowseMessage() : new JoinGameMessage(game, name, deck, persona),
            _ => new JoinMessage(name, deck, room, persona),
        }, cancellation);

        MatchClient? client = null;
        string? requestedGame = null;
        CpuParticipant? cpu = null;
        int moves = 0;
        async Task<Outcome> Finish(string? failure, ErrorMessage? error = null)
        {
            if (socket.State == WebSocketState.Open)
                try { await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, "", CancellationToken.None); }
                catch (WebSocketException) { }
            return new(client, moves, failure, error);
        }

        while (true)
        {
            OnlineMessage? message;
            try { message = await OnlineSocket.ReceiveAsync(socket, cancellation); }
            catch (WebSocketException ex) { return await Finish("Connection lost: " + ex.Message); }
            switch (message)
            {
                case null:
                    return await Finish(client?.State == MatchClientState.Ended ? null : "The server closed the connection.");
                case ErrorMessage error:
                    return await Finish("Server error: " + error.Reason, error);
                case WaitingMessage waiting:
                    log?.Invoke($"{name}: waiting for an opponent" + (waiting.Room is { } id ? $" ({id})" : ""));
                    continue;
                case GamesMessage games when client is null:
                    if (requestedGame is null && games.Games.Count > 0)
                    {
                        requestedGame = games.Games[0].Id;
                        log?.Invoke($"{name}: joining {games.Games[0].HostName}'s game {requestedGame}");
                        await OnlineSocket.SendAsync(socket, new JoinGameMessage(requestedGame, name, deck, persona), cancellation);
                    }
                    continue;
                case JoinRefusedMessage refused:
                    log?.Invoke($"{name}: {refused.Game}: {refused.Reason}");
                    requestedGame = null;
                    await OnlineSocket.SendAsync(socket, new BrowseMessage(), cancellation);
                    continue;
                case MatchStartedMessage start:
                    client = new MatchClient(start, id => byId[id]);
                    cpu = new CpuParticipant(client);
                    log?.Invoke($"{name}: match {start.MatchId}, side {start.YourSide}, seed {start.Seed}");
                    break;
                default:
                    if (client is null) return await Finish($"Unexpected {message.GetType().Name} before the match.");
                    client.Receive(message);
                    break;
            }

            client!.Pump();
            if (client.State == MatchClientState.Desynced) return await Finish("Desynced: " + client.DesyncReason);
            if (client.State == MatchClientState.Ended) return await Finish(null);
            if (client.CanAct)
            {
                if (moveDelay is { } delay) await Task.Delay(delay, cancellation);
                if (!cpu!.TryAct(out string reason)) return await Finish("The CPU found no move: " + reason);
                foreach (var outgoing in client.TakeOutgoing())
                    await OnlineSocket.SendAsync(socket, outgoing, cancellation);
                moves++;
            }
        }
    }

    /// <summary>
    /// A headless spectator (O08): hello, watch, then follow the match on a spectator <see cref="MatchClient"/>
    /// from its start (the server replays everything so far) to its end, checking every settled hash.
    /// </summary>
    public static async Task<Outcome> WatchAsync(Uri server, IEnumerable<Card> catalog, string? matchId = null,
        string? room = null, CancellationToken cancellation = default, Action<string>? log = null)
    {
        var cards = catalog.ToArray();
        var byId = cards.GroupBy(c => c.Id).ToDictionary(g => g.Key, g => g.First());
        using var socket = new ClientWebSocket();
        await socket.ConnectAsync(server, cancellation);
        await OnlineSocket.SendAsync(socket, OnlineIdentity.Hello(cards), cancellation);
        await OnlineSocket.SendAsync(socket, new WatchMessage(matchId, room), cancellation);
        MatchClient? client = null;
        async Task<Outcome> Finish(string? failure, ErrorMessage? error = null)
        {
            if (socket.State == WebSocketState.Open)
                try { await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, "", CancellationToken.None); }
                catch (WebSocketException) { }
            return new(client, 0, failure, error);
        }
        while (true)
        {
            OnlineMessage? message;
            try { message = await OnlineSocket.ReceiveAsync(socket, cancellation); }
            catch (WebSocketException ex) { return await Finish("Connection lost: " + ex.Message); }
            switch (message)
            {
                case null:
                    return await Finish(client?.State == MatchClientState.Ended ? null : "The server closed the connection.");
                case ErrorMessage error:
                    return await Finish("Server error: " + error.Reason, error);
                case MatchStartedMessage start:
                    client = new MatchClient(start, id => byId[id]);
                    log?.Invoke($"watching {start.MatchId}: {string.Join(" vs ", start.Seats.Select(s => s.Name))}");
                    break;
                default:
                    if (client is null) return await Finish($"Unexpected {message.GetType().Name} before the match.");
                    client.Receive(message);
                    break;
            }
            client!.Pump();
            if (client.State == MatchClientState.Desynced) return await Finish("Desynced: " + client.DesyncReason);
            if (client.State == MatchClientState.Ended) return await Finish(null);
        }
    }
}
