using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Text;
using YAMI.Core;
using YAMI.Online;

/// <summary>O09: a player hosts, another finds the game on the network and plays it, with no server besides them.</summary>
static class LanGameChecks
{
    public static void Run(Action<bool, string> check) => RunAsync(check).GetAwaiter().GetResult();

    private static async Task RunAsync(Action<bool, string> check)
    {
        check(ServerAddress.Parse("192.168.0.10") == new Uri("ws://192.168.0.10:6666/ws") && ServerAddress.Parse(" duels.example.org:7000 ") == new Uri("ws://duels.example.org:7000/ws") &&
            ServerAddress.Parse("wss://duels.example.org/ws") == new Uri("wss://duels.example.org/ws") && ServerAddress.Parse("ws://10.0.0.2:5180") == new Uri("ws://10.0.0.2:5180/ws") &&
            ServerAddress.Parse("http://example.org") is null && ServerAddress.Parse("not an address") is null, "O09 the address of a server as people write it");
        check(ServerAddress.Parse("2001:db8:80::10") == new Uri("ws://[2001:db8:80::10]:6666/ws") && ServerAddress.Parse("[2001:db8::80]") == new Uri("ws://[2001:db8::80]:6666/ws") &&
            ServerAddress.Parse("[2001:db8::10]:7000") == new Uri("ws://[2001:db8::10]:7000/ws") && ServerAddress.Parse("example.org:80") == new Uri("ws://example.org:80/ws") &&
            ServerAddress.Parse("::1") == new Uri("ws://[::1]:6666/ws"), "O09 an IPv6 address, with brackets or not, and the port when none is written");

        var deck = OnlineSnapshotChecks.SyntheticDeck();
        var catalog = deck.GroupBy(card => card.Id).Select(group => group.First()).ToArray();
        var onlineDeck = new OnlineDeck([.. deck.Select(card => card.Id)], []);
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(2));
        int searchPort = FreeUdpPort();
        async Task<IReadOnlyList<LanGame>> Look(LanBrowser browser, Func<IReadOnlyList<LanGame>, bool> until, int seconds = 10)
        {
            var end = DateTime.UtcNow.AddSeconds(seconds);
            while (!until(browser.Games) && DateTime.UtcNow < end) await Task.Delay(20, timeout.Token);
            return browser.Games;
        }

        using var browser = new LanBrowser(catalog, searchPort);
        using var stranger = new LanBrowser(catalog.Take(3), searchPort);
        var host = new LanHost(catalog, port: 0, searchPort: searchPort, matchSeed: () => 7);
        check(host.CanBeFound && host.Port > 0, "O09 a host listens and can be found");
        if (Socket.OSSupportsIPv6)
            using (var six = await OnlineConnection.OpenAsync(new($"ws://[::1]:{host.Port}/ws"), catalog, new BrowseMessage()))
            {
                OnlineMessage? listed = null;
                for (int i = 0; i < 500 && !six.TryTake(out listed!); i++) await Task.Delay(10, timeout.Token);
                check(listed is GamesMessage, "O09 a host answers over IPv6 as well");
            }
        await Task.Delay(1500, timeout.Token);
        check(browser.Games.Count == 0, "O09 a host with no open game is not listed");

        var hosting = OnlineBot.RunAsync(host.Local, "Host", onlineDeck, catalog, cancellation: timeout.Token, lobby: OnlineLobbyEntry.Host);
        var games = await Look(browser, found => found.Count > 0);
        check(games is [{ HostName: "Host", SameVersion: true } only] && only.Host.Port == host.Port, "O09 the guest sees the host's game, once, by its name");
        check(await Look(stranger, found => found.Count > 0) is [{ HostName: "Host", SameVersion: false }], "O09 a game with other cards is marked");
        if (games.Count == 0) return;
        check(await LanHost.NameInUseAsync(catalog, " host ", searchPort, timeout.Token) && !await LanHost.NameInUseAsync(catalog, "Hosts", searchPort, timeout.Token),
            "O09 a name with a game open on the network is in use");
        var sameName = await OnlineBot.RunAsync(host.Local, "HOST", onlineDeck, catalog, cancellation: timeout.Token, lobby: OnlineLobbyEntry.Host);
        check(sameName.Failure?.Contains("already hosting", StringComparison.Ordinal) == true && host.Server.OpenGames().Count == 1, "O05 a server lists one game under a name");

        // Two games on one computer: both are found, and both can be told apart.
        using (var second = new LanHost(catalog, port: host.Port, searchPort: searchPort))
        {
            check(second.Port != host.Port, "O09 a port in use gives way to another");
            using var leaves = CancellationTokenSource.CreateLinkedTokenSource(timeout.Token);
            var other = OnlineBot.RunAsync(second.Local, "Other", onlineDeck, catalog, cancellation: leaves.Token, lobby: OnlineLobbyEntry.Host);
            check((await Look(browser, found => found.Count == 2)).Select(game => game.HostName).SequenceEqual(["Host", "Other"]), "O09 two hosts are listed in the order they were found");
            leaves.Cancel();
            try { await other; } catch (Exception ex) when (ex is OperationCanceledException or WebSocketException) { }
        }
        check((await Look(browser, found => found.Count == 1)).Select(game => game.HostName).SequenceEqual(["Host"]), "O09 a host who leaves disappears from the list");

        var gone = OnlineConnection.OpenAsync(games[0].Server, catalog, new JoinGameMessage("g9-none", "Guest", onlineDeck));
        using (var asked = await gone)
        {
            OnlineMessage? answer = null;
            for (int i = 0; i < 500 && !asked.TryTake(out answer!); i++) await Task.Delay(10, timeout.Token);
            check(answer is JoinRefusedMessage, "O09 a game that is gone refuses the guest");
        }

        var guest = await OnlineBot.RunAsync(games[0].Server, "Guest", onlineDeck, catalog, cancellation: timeout.Token, lobby: OnlineLobbyEntry.Guest, game: games[0].Id);
        var hosted = await hosting;
        check(guest.Failure is null && hosted.Failure is null && guest.Client is { Side: 1 } g && hosted.Client is { Side: 0 } h && DuelStateHash.Compute(g.Mirror) == DuelStateHash.Compute(h.Mirror) &&
            g.Result?.Reason == MatchEndReason.Duel, $"O09 host and guest play a whole match between them ({guest.Failure ?? hosted.Failure ?? "ok"})");

        // The host leaves in the middle: the guest is told so, and wins.
        var delay = TimeSpan.FromMilliseconds(20);
        using (var hostLeaves = CancellationTokenSource.CreateLinkedTokenSource(timeout.Token))
        {
            var leaving = OnlineBot.RunAsync(host.Local, "Leaver", onlineDeck, catalog, cancellation: hostLeaves.Token, moveDelay: delay, lobby: OnlineLobbyEntry.Host);
            games = await Look(browser, found => found.Any(game => game.HostName == "Leaver"));
            var staying = OnlineBot.RunAsync(host.Local, "Stayer", onlineDeck, catalog, cancellation: timeout.Token, moveDelay: delay, lobby: OnlineLobbyEntry.Guest, game: games.Last().Id);
            while (host.Server.RunningMatches() is not [{ Moves: >= 3 }, ..] && !staying.IsCompleted) await Task.Delay(5, timeout.Token);
            hostLeaves.Cancel();
            host.Dispose();
            try { await leaving; } catch (Exception ex) when (ex is OperationCanceledException or WebSocketException) { }
            var stayed = await staying;
            check(stayed.Client?.Result is { Winner: 1, Reason: MatchEndReason.Disconnect }, $"O09 when the host leaves, the guest hears it and wins ({stayed.Failure ?? "ok"})");
        }
        check(await Refused(host.Port), "O09 a host who left takes nobody else");

        // Things that are not the game, on both ports.
        using (var open = new LanHost(catalog, port: 0, searchPort: searchPort))
        {
            using var noise = new UdpClient();
            foreach (byte[] bytes in new[] { Encoding.ASCII.GetBytes("hello"), Encoding.ASCII.GetBytes("{\"yami\":99}"), Encoding.ASCII.GetBytes("null"), new byte[9000] })
                await noise.SendAsync(bytes, new IPEndPoint(IPAddress.Loopback, searchPort), timeout.Token);
            using var web = new HttpClient();
            var page = await web.GetAsync($"http://127.0.0.1:{open.Port}/", timeout.Token);
            check(page.StatusCode == HttpStatusCode.BadRequest, "O09 a browser gets a refusal, not a hang");
            var after = OnlineBot.RunAsync(open.Local, "After", onlineDeck, catalog, cancellation: timeout.Token, lobby: OnlineLobbyEntry.Host);
            check((await Look(browser, found => found.Any(game => game.HostName == "After"))).Any(game => game.HostName == "After"), "O09 and the host still answers afterwards");
            open.Dispose();
            await after;
        }
    }

    private static async Task<bool> Refused(int port)
    {
        using var client = new TcpClient();
        try { await client.ConnectAsync(IPAddress.Loopback, port); return false; }
        catch (SocketException) { return true; }
    }

    private static int FreeUdpPort()
    {
        using var socket = new UdpClient(0);
        return ((IPEndPoint)socket.Client.LocalEndPoint!).Port;
    }
}
