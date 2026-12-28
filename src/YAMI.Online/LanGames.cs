using System.Collections.Concurrent;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using YAMI.Core;

namespace YAMI.Online;

/// <summary>A game a player hosts on the local network.</summary>
/// <param name="SameVersion">False when that game is another version, or has another data.dat: it cannot be joined.</param>
public sealed record LanGame(IPEndPoint Host, string Id, string HostName, bool SameVersion)
{
    public Uri Server => new($"ws://{Host}/ws");
}

/// <summary>
/// How players of the same network find one another without a server (O09): whoever looks for a game asks everybody on the network, by UDP,
/// and each host answers with its open games. Asking first, and not announcing, only the host's firewall has to let anything in.
/// </summary>
internal static class LanSearch
{
    internal sealed record Question(int Yami);
    internal sealed record Answer(int Yami, int Port, string Identity, IReadOnlyList<OpenGame> Games);

    internal const int Version = 1, MostGames = 20, MostBytes = 8 * 1024;

    /// <summary>What both players must share: the protocol, the rules' build and the cards.</summary>
    internal static string Identity(IEnumerable<Card> catalog)
    {
        var hello = OnlineIdentity.Hello(catalog);
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes($"{hello.Protocol}|{hello.Build}|{hello.CatalogHash}")))[..16];
    }

    internal static byte[] Write<T>(T message) => JsonSerializer.SerializeToUtf8Bytes(message, OnlineProtocol.Json);

    /// <summary>Null for anything that is not ours: other programs may use the port.</summary>
    internal static T? Read<T>(byte[] datagram) where T : class
    {
        if (datagram.Length > MostBytes) return null;
        try { return JsonSerializer.Deserialize<T>(datagram, OnlineProtocol.Json); }
        catch (JsonException) { return null; }
    }

    /// <summary>Every network this computer is on, virtual ones (VPNs for games) included, and the computer itself.</summary>
    internal static IReadOnlyList<IPAddress> Everybody()
    {
        var addresses = new HashSet<IPAddress> { IPAddress.Broadcast, IPAddress.Loopback };
        try
        {
            foreach (var network in NetworkInterface.GetAllNetworkInterfaces().Where(network => network.OperationalStatus == OperationalStatus.Up))
                foreach (var own in network.GetIPProperties().UnicastAddresses.Where(own => own.Address.AddressFamily == AddressFamily.InterNetwork))
                {
                    byte[] address = own.Address.GetAddressBytes(), mask = own.IPv4Mask.GetAddressBytes();
                    addresses.Add(new([.. address.Select((part, i) => (byte)(part | ~mask[i]))]));
                }
        }
        catch (NetworkInformationException) { }
        return [.. addresses];
    }
}

/// <summary>
/// A player's own server (O09): the same <see cref="OnlineServer"/> as YAMI.Server's, inside the game. It takes WebSockets on a plain TCP port,
/// so that the game needs no web server, and answers whoever looks for games on the network.
/// </summary>
public sealed class LanHost : IDisposable
{
    public const int DefaultPort = 7777, DefaultSearchPort = 5181;
    private const int MostConnections = 16;

    private readonly TcpListener listener;
    private readonly UdpClient? search;
    private readonly CancellationTokenSource stop = new(), closing = new();
    private readonly string identity;
    private readonly Action<string> log;
    private int connections;

    public OnlineServer Server { get; }
    public int Port => ((IPEndPoint)listener.LocalEndpoint).Port;
    public Uri Local => new($"ws://127.0.0.1:{Port}/ws");
    /// <summary>False when the search port is taken by something else: the game can only be joined by address.</summary>
    public bool CanBeFound => search is not null;

    /// <param name="port">Another one is used when it is taken.</param>
    public LanHost(IReadOnlyList<Card> catalog, int port = DefaultPort, int searchPort = DefaultSearchPort, Action<string>? log = null, string? matchLogDirectory = null, Func<int>? matchSeed = null)
    {
        this.log = log ?? (_ => { });
        Server = new(catalog, log, matchLogDirectory: matchLogDirectory, matchSeed: matchSeed);
        identity = LanSearch.Identity(catalog);
        listener = Listen(port);
        try
        {
            search = new() { ExclusiveAddressUse = false };
            // Two games on one computer both hear a broadcast.
            search.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            search.Client.Bind(new IPEndPoint(IPAddress.Any, searchPort));
            _ = Task.Run(AnswerAsync);
        }
        catch (SocketException ex)
        {
            this.log($"cannot be found on the network: {ex.Message}");
            search?.Dispose();
            search = null;
        }
        _ = Task.Run(AcceptAsync);
    }

    /// <summary>Whether somebody on the network hosts a game under that name. It asks once, and waits a moment for an answer.</summary>
    public static async Task<bool> NameInUseAsync(IReadOnlyList<Card> catalog, string name, int searchPort = DefaultSearchPort, CancellationToken cancellation = default)
    {
        name = OnlineIdentity.CleanName(name);
        using var browser = new LanBrowser(catalog, searchPort);
        for (int waited = 0; waited < 800; waited += 40)
        {
            if (browser.Games.Any(game => game.HostName.Equals(name, StringComparison.OrdinalIgnoreCase))) return true;
            await Task.Delay(40, cancellation);
        }
        return false;
    }

    private static TcpListener Listen(int port)
    {
        foreach (int wanted in new[] { port, 0 })
            foreach (var address in Socket.OSSupportsIPv6 ? new[] { IPAddress.IPv6Any, IPAddress.Any } : [IPAddress.Any])
            {
                var listener = new TcpListener(address, wanted);
                try
                {
                    if (address == IPAddress.IPv6Any) listener.Server.DualMode = true; // IPv4 comes in there too
                    listener.Start();
                    return listener;
                }
                catch (SocketException) { listener.Dispose(); }
            }
        throw new InvalidOperationException("No port to listen on.");
    }

    private async Task AnswerAsync()
    {
        while (!stop.IsCancellationRequested)
        {
            try
            {
                var asked = await search!.ReceiveAsync(stop.Token);
                if (LanSearch.Read<LanSearch.Question>(asked.Buffer) is not { Yami: LanSearch.Version }) continue;
                var games = Server.OpenGames();
                if (games.Count == 0) continue;
                await search.SendAsync(LanSearch.Write(new LanSearch.Answer(LanSearch.Version, Port, identity, [.. games.Take(LanSearch.MostGames)])), asked.RemoteEndPoint, stop.Token);
            }
            catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException) { return; }
            catch (SocketException) { } // who asked went away
        }
    }

    private async Task AcceptAsync()
    {
        while (!stop.IsCancellationRequested)
        {
            try
            {
                var client = await listener.AcceptTcpClientAsync(stop.Token);
                _ = Task.Run(() => ServeAsync(client));
            }
            catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException) { return; }
            catch (SocketException ex) { log("connection refused: " + ex.Message); }
        }
    }

    private async Task ServeAsync(TcpClient client)
    {
        using (client)
        {
            if (Interlocked.Increment(ref connections) > MostConnections) { Interlocked.Decrement(ref connections); return; }
            try
            {
                client.NoDelay = true; // a move is a small message, and waits for nothing
                using var socket = await WebSocketUpgrade.AcceptAsync(client.GetStream(), closing.Token);
                if (socket is not null) await Server.HandleAsync(socket, closing.Token);
            }
            catch (Exception ex) when (ex is IOException or OperationCanceledException or WebSocketException or ObjectDisposedException) { log("connection: " + ex.Message); }
            finally { Interlocked.Decrement(ref connections); }
        }
    }

    /// <summary>Nobody else gets in at once; those who are in have a moment to hear how the match ended.</summary>
    public void Dispose()
    {
        if (stop.IsCancellationRequested) return;
        stop.Cancel();
        listener.Stop();
        search?.Dispose();
        closing.CancelAfter(TimeSpan.FromSeconds(3));
    }
}

/// <summary>The server's side of the opening of a WebSocket (RFC 6455, section 4.2) on a connection of ours.</summary>
internal static class WebSocketUpgrade
{
    private const int MostHeaderBytes = 8 * 1024;
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(5);

    /// <returns>Null when what came is not a WebSocket for <c>/ws</c>; it was told so.</returns>
    internal static async Task<WebSocket?> AcceptAsync(NetworkStream stream, CancellationToken cancellation)
    {
        using var late = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        late.CancelAfter(Patience);
        var buffer = new byte[MostHeaderBytes];
        int length = 0;
        while (length < 4 || !buffer.AsSpan(0, length).EndsWith("\r\n\r\n"u8))
        {
            // The client says nothing more until it is answered, so the header ends where the bytes do.
            int read = length < buffer.Length ? await stream.ReadAsync(buffer.AsMemory(length), late.Token) : 0;
            if (read == 0) return null;
            length += read;
        }
        string[] lines = Encoding.ASCII.GetString(buffer, 0, length).Split("\r\n");
        var headers = lines.Skip(1).Select(line => line.Split(':', 2)).Where(pair => pair.Length == 2)
            .GroupBy(pair => pair[0].Trim(), StringComparer.OrdinalIgnoreCase).ToDictionary(group => group.Key, group => group.First()[1].Trim(), StringComparer.OrdinalIgnoreCase);
        bool ours = lines[0].StartsWith("GET /ws ", StringComparison.Ordinal) && headers.GetValueOrDefault("Upgrade", "").Equals("websocket", StringComparison.OrdinalIgnoreCase) &&
            headers.GetValueOrDefault("Sec-WebSocket-Version") == "13";
        if (!ours || headers.GetValueOrDefault("Sec-WebSocket-Key") is not { Length: 24 } key)
        {
            await stream.WriteAsync("HTTP/1.1 400 Bad Request\r\nConnection: close\r\nContent-Length: 0\r\n\r\n"u8.ToArray(), late.Token);
            return null;
        }
        string accept = Convert.ToBase64String(SHA1.HashData(Encoding.ASCII.GetBytes(key + "258EAFA5-E914-47DA-95CA-C5AB0DC85B11")));
        await stream.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: {accept}\r\n\r\n"), late.Token);
        return WebSocket.CreateFromStream(stream, new WebSocketCreationOptions { IsServer = true, KeepAliveInterval = TimeSpan.FromSeconds(30) });
    }
}

/// <summary>Looks for the games hosted on the local network, until it is disposed.</summary>
public sealed class LanBrowser : IDisposable
{
    private static readonly TimeSpan Between = TimeSpan.FromSeconds(1), Forgotten = TimeSpan.FromSeconds(3.5);

    private readonly UdpClient client = new(new IPEndPoint(IPAddress.Any, 0)) { EnableBroadcast = true };
    private readonly CancellationTokenSource stop = new();
    private readonly ConcurrentDictionary<(string Id, string HostName), (LanGame Game, long First, long Seen)> found = [];
    private readonly string identity;
    private readonly int searchPort;
    private long order;

    public LanBrowser(IEnumerable<Card> catalog, int searchPort = LanHost.DefaultSearchPort)
    {
        identity = LanSearch.Identity(catalog);
        this.searchPort = searchPort;
        _ = Task.Run(AskAsync);
        _ = Task.Run(ListenAsync);
    }

    /// <summary>The games there are now, in the order they were found. A host that no longer answers is gone.</summary>
    public IReadOnlyList<LanGame> Games
    {
        get
        {
            long now = Environment.TickCount64;
            foreach (var (key, entry) in found)
                if (now - entry.Seen > Forgotten.TotalMilliseconds) found.TryRemove(key, out _);
            return [.. found.Values.OrderBy(entry => entry.First).Select(entry => entry.Game)];
        }
    }

    private async Task AskAsync()
    {
        byte[] question = LanSearch.Write(new LanSearch.Question(LanSearch.Version));
        try
        {
            while (true)
            {
                foreach (var address in LanSearch.Everybody())
                    try { await client.SendAsync(question, new IPEndPoint(address, searchPort), stop.Token); }
                    catch (SocketException) { } // a network with no way out, such as a virtual one that is off
                await Task.Delay(Between, stop.Token);
            }
        }
        catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException) { }
    }

    private async Task ListenAsync()
    {
        while (!stop.IsCancellationRequested)
        {
            try
            {
                var answer = await client.ReceiveAsync(stop.Token);
                if (LanSearch.Read<LanSearch.Answer>(answer.Buffer) is not { Yami: LanSearch.Version, Port: > 0 and <= 65535, Games: { } games, Identity: { } theirs } heard) continue;
                long now = Environment.TickCount64;
                foreach (var game in games.Take(LanSearch.MostGames))
                {
                    if (game is not { Id: { Length: > 0 and <= 64 } id }) continue;
                    var fresh = new LanGame(new(answer.RemoteEndPoint.Address, heard.Port), id, OnlineIdentity.CleanName(game.HostName), theirs == identity);
                    // The same game answers from each address of its computer: the first one heard stays.
                    found.AddOrUpdate((id, fresh.HostName), _ => (fresh, Interlocked.Increment(ref order), now), (_, known) => known with { Seen = now });
                }
            }
            catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException) { return; }
            catch (SocketException) { } // Windows says here that nobody listens at an address asked before
        }
    }

    public void Dispose()
    {
        stop.Cancel();
        client.Dispose();
    }
}
