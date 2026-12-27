using System.Text.Json;
using YAMI.Core;
using YAMI.LookAndFeel;
using YAMI.Online;
using Raylib_cs;

/// <summary>
/// Duel menu (menu_?_d_ani*, the strip that replaces the main one after DUEL) and the 2-Player Duel screen
/// (<see cref="NativeTwoPlayerScene"/>). With a master server (<see cref="AppSettings"/>), HOST opens a listed game on it and GUEST lists those
/// games and joins one. Without one, as in the original, the host's own game is the server (<see cref="LanHost"/>, O09) and the guest looks
/// for games on the local network. The duel itself is the usual online client (<see cref="OnlineDuelScreen"/> / O04).
/// </summary>
static partial class Game
{
    const int TwoPlayerFallbackUpdatesPerSecond = 30;

    static NativeTwoPlayerScene? twoPlayer;
    static NativeTwoPlayerScene.Layout? twoPlayerLayout;
    static Task<OnlineConnection>? twoPlayerOpening;
    static OnlineConnection? twoPlayerConnection;
    static IReadOnlyList<OpenGame> twoPlayerGames = [];
    /// <summary>On the local network: this player's own server, while hosting; and the search, while looking for a game.</summary>
    static LanHost? twoPlayerHost;
    /// <summary>Before hosting on the local network: whether somebody there already does under this name.</summary>
    static (HostMessage Request, Task<bool> InUse)? twoPlayerNameCheck;
    static LanBrowser? twoPlayerBrowser;
    static IReadOnlyList<LanGame> twoPlayerLanGames = [];
    static string twoPlayerNotice = "";
    static string? twoPlayerServerArg;
    static double twoPlayerRemainder;
    static string duelUserDir = "user";
    static TwoPlayerInput twoPlayerLatched;
    static string lentName = "";

    sealed record TwoPlayerSettings(string? PlayerName);

    static string TwoPlayerSettingsPath => Path.Combine(duelUserDir, "online.json");

    static TwoPlayerSettings LoadTwoPlayerSettings()
    {
        try
        {
            if (File.Exists(TwoPlayerSettingsPath))
                return JsonSerializer.Deserialize<TwoPlayerSettings>(File.ReadAllText(TwoPlayerSettingsPath),
                    OnlineProtocol.Json) ?? new((string?)null);
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine("[2p] cannot read " + TwoPlayerSettingsPath + ": " + ex.Message);
        }
        return new((string?)null);
    }

    static void SaveTwoPlayerSettings(TwoPlayerSettings settings)
    {
        try
        {
            Directory.CreateDirectory(duelUserDir);
            File.WriteAllText(TwoPlayerSettingsPath, JsonSerializer.Serialize(settings, OnlineProtocol.Json));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine("[2p] cannot save " + TwoPlayerSettingsPath + ": " + ex.Message);
        }
    }

    /// <summary>The master server (<c>--server=</c>, else appsettings.json), or null to play on the local network.
    /// The original kept HostName/PortNo in the registry, with no field on screen (0041FF50).</summary>
    static Uri? MasterServer => WrittenServer is { } written ? ServerAddress.Parse(written) : null;
    static string? WrittenServer => (twoPlayerServerArg ?? AppSettings.Current.Online.MasterServer) is { } written && !string.IsNullOrWhiteSpace(written) ? written : null;

    static void DrawDuelMenu()
    {
        if (graphics.Menu is not { } menu) { screen = "menu"; return; }
        int chosen = DrawTitleMenu(menu, duelStrip: true);
        if (duelStartError.Length > 0) UiMessage(duelStartError, 400, 264);
        if (titleMenu.Now == NativeTitleMenu.Stage.Open && chosen < 0 &&
            (Raylib.IsKeyPressed(KeyboardKey.Escape) || ButtonPressed(MouseButton.Right)))
        {
            PlayDuelSound(DuelSoundCue.Return);
            titleMenu.Switch(duel: false);
            screen = "menu";
            return;
        }
        if (chosen is 0 or 1) { duelFromMenu = true; StartCpuDuel(match: chosen == 1); duelFromMenu = false; }
        else if (chosen == 3) OpenReplayList();
        else if (chosen == 4) OpenTwoPlayer();
    }

    static void OpenTwoPlayer()
    {
        try
        {
            twoPlayerLayout ??= NativeTwoPlayerScene.Layout.Parse(graphics.ReadBytes(@"j\lan_duel\connect.txt"));
        }
        catch (Exception ex) when (ex is InvalidDataException or KeyNotFoundException or FileNotFoundException or InvalidOperationException)
        {
            duelStartError = "2-Player Duel unavailable: " + ex.Message;
            return;
        }
        var layout = twoPlayerLayout;
        (int, int) Size(int entry)
        {
            var texture = graphics.Texture(layout[entry].Name);
            return (texture.Width, texture.Height);
        }
        // 0041FF50 has the saved PlayerName, else the Windows user name. Here, until the player writes one, a monster lends its own (maintainer, 27/12/2026).
        string? saved = LoadTwoPlayerSettings().PlayerName;
        lentName = CardNames.Lend(cards, Random.Shared, NativeTwoPlayerScene.MaxNameLength) ?? "Nameless";
        twoPlayer = new(layout, string.IsNullOrWhiteSpace(saved) ? lentName : saved, lentName, Size(NativeTwoPlayerScene.Layout.HostOn), Size(NativeTwoPlayerScene.Layout.Switch),
            Size(NativeTwoPlayerScene.Layout.Cursor));
        twoPlayerNotice = "";
        twoPlayerRemainder = 0;
        twoPlayerLatched = default;
        duelStartError = "";
        screen = "two-player";
    }

    static void CloseTwoPlayerConnection()
    {
        twoPlayerConnection?.Dispose();
        twoPlayerConnection = null;
        if (twoPlayerOpening is { } opening)
            _ = opening.ContinueWith(t => { if (t.IsCompletedSuccessfully) t.Result.Dispose(); }, TaskScheduler.Default);
        twoPlayerOpening = null;
        twoPlayerNameCheck = null;
        twoPlayerGames = [];
        twoPlayerHost?.Dispose();
        twoPlayerHost = null;
        StopBrowsing();
    }

    static void StopBrowsing()
    {
        twoPlayerBrowser?.Dispose();
        twoPlayerBrowser = null;
        twoPlayerLanGames = [];
    }

    /// <summary>Opens a game of one's own: the server runs here, and this player enters it as the guest will.</summary>
    static Task<OnlineConnection> HostOnLocalNetwork(HostMessage request)
    {
        var settings = AppSettings.Current.Online;
        var host = new LanHost(onlineCatalog, settings.HostPort, settings.SearchPort, line => Console.WriteLine("[host] " + line), Path.Combine(duelUserDir, "match-logs"));
        twoPlayerHost = host;
        Console.WriteLine($"[2p] hosting on port {host.Port}{(host.CanBeFound ? "" : ", but it cannot be found by a search")}");
        return OnlineConnection.OpenAsync(host.Local, onlineCatalog, request);
    }

    static void DrawTwoPlayer()
    {
        if (twoPlayer is not { } scene || twoPlayerLayout is null) { screen = "duel-menu"; return; }
        // Inputs are latched until an Update reads them: the scene ticks at the native rate, slower than the frame.
        var latched = twoPlayerLatched;
        string typed = latched.Typed ?? "";
        for (int c = Raylib.GetCharPressed(); c > 0; c = Raylib.GetCharPressed()) typed += (char)c;
        int backspaces = latched.Backspaces + (Raylib.IsKeyPressed(KeyboardKey.Backspace) || Raylib.IsKeyPressedRepeat(KeyboardKey.Backspace) ? 1 : 0);
        bool naming = scene.State == NativeTwoPlayerScene.Phase.Name;
        twoPlayerLatched = latched with
        {
            Click = latched.Click || Raylib.IsMouseButtonPressed(MouseButton.Left),
            Cancel = latched.Cancel || Raylib.IsKeyPressed(KeyboardKey.Escape) || ButtonPressed(MouseButton.Right) || !naming && Raylib.IsKeyPressed(KeyboardKey.Backspace),
            Up = latched.Up || ArrowPressed(PointerDirection.Up),
            Down = latched.Down || ArrowPressed(PointerDirection.Down),
            Left = latched.Left || !naming && ArrowPressed(PointerDirection.Left),
            Right = latched.Right || !naming && ArrowPressed(PointerDirection.Right),
            Confirm = latched.Confirm || ConfirmPressed,
            Typed = typed,
            Backspaces = backspaces,
        };

        PumpTwoPlayerNetwork(scene);
        if (screen != "two-player") return;

        double rate = presentation.Style.PlayAnimations ? presentation.Style.UpdatesPerSecond : TwoPlayerFallbackUpdatesPerSecond;
        double units = twoPlayerRemainder + Raylib.GetFrameTime() * rate;
        int updates = (int)Math.Min(8, Math.Floor(units));
        twoPlayerRemainder = units - Math.Floor(units);
        for (int update = 0; update < updates && screen == "two-player"; update++)
        {
            var input = twoPlayerLatched with { MouseX = (int)mouse.X, MouseY = (int)mouse.Y };
            twoPlayerLatched = default;
            bool keyboard = input.Up || input.Down || input.Left || input.Right;
            foreach (var cue in scene.Update(input)) HandleTwoPlayerCue(scene, cue);
            if (scene.Warp is { } warp && (keyboard || PointerByKeys || scene.State == NativeTwoPlayerScene.Phase.Select)) WarpLogicalMouse(warp.X, warp.Y);
        }
        if (screen == "two-player") DrawTwoPlayerScene(scene);
    }

    static void HandleTwoPlayerCue(NativeTwoPlayerScene scene, TwoPlayerCue cue)
    {
        switch (cue.Kind)
        {
            case TwoPlayerCueKind.Cursor: PlayDuelSound(DuelSoundCue.Cursor); break;
            case TwoPlayerCueKind.Decide: PlayDuelSound(DuelSoundCue.Decide); break;
            case TwoPlayerCueKind.Return: PlayDuelSound(DuelSoundCue.Return); break;
            case TwoPlayerCueKind.SaveName:
                if (scene.PlayerName != lentName) SaveTwoPlayerSettings(LoadTwoPlayerSettings() with { PlayerName = scene.PlayerName });
                break;
            case TwoPlayerCueKind.Host:
            case TwoPlayerCueKind.Browse:
            {
                CloseTwoPlayerConnection();
                twoPlayerNotice = "";
                OnlineDeck? deck = null;
                if (cue.Kind == TwoPlayerCueKind.Host && !TryTwoPlayerDeck(out deck)) { scene.ConnectionLost(); return; }
                try
                {
                    if (MasterServer is not { } server)
                    {
                        if (WrittenServer is { } wrong) throw new InvalidDataException($"\"{wrong}\" is not the address of a server (appsettings.json).");
                        if (deck is not null) twoPlayerNameCheck = (new(scene.PlayerName, deck), LanHost.NameInUseAsync(onlineCatalog, scene.PlayerName, AppSettings.Current.Online.SearchPort));
                        else
                        {
                            twoPlayerBrowser = new(onlineCatalog, AppSettings.Current.Online.SearchPort);
                            Console.WriteLine("[2p] looking for games on the local network");
                            scene.Opened();
                        }
                        break;
                    }
                    twoPlayerOpening = OnlineConnection.OpenAsync(server, onlineCatalog, deck is null ? new BrowseMessage() : new HostMessage(scene.PlayerName, deck)).WaitAsync(TimeSpan.FromSeconds(10));
                    Console.WriteLine($"[2p] {(deck is null ? "browsing" : "hosting")} on {server} as {scene.PlayerName}");
                }
                catch (Exception ex) when (ex is System.Net.Sockets.SocketException or InvalidOperationException or InvalidDataException)
                {
                    twoPlayerNotice = ex.Message;
                    Console.Error.WriteLine("[2p] " + ex.Message);
                    CloseTwoPlayerConnection();
                    scene.ConnectionLost();
                }
                break;
            }
            case TwoPlayerCueKind.Join when twoPlayerBrowser is not null:
            {
                if (cue.Game < 0 || cue.Game >= twoPlayerLanGames.Count) { scene.JoinRefused(); return; }
                var game = twoPlayerLanGames[cue.Game];
                if (!game.SameVersion)
                {
                    twoPlayerNotice = $"{game.HostName} has another version of the game, or of data.dat.";
                    scene.JoinRefused();
                    return;
                }
                if (!TryTwoPlayerDeck(out var lanDeck)) { CloseTwoPlayerConnection(); scene.ConnectionLost(); return; }
                twoPlayerNotice = "";
                twoPlayerOpening = OnlineConnection.OpenAsync(game.Server, onlineCatalog, new JoinGameMessage(game.Id, scene.PlayerName, lanDeck)).WaitAsync(TimeSpan.FromSeconds(10));
                Console.WriteLine($"[2p] joining {game.HostName} at {game.Host}");
                break;
            }
            case TwoPlayerCueKind.Join:
                if (twoPlayerConnection is not { } connection || cue.Game < 0 || cue.Game >= twoPlayerGames.Count) { scene.JoinRefused(); return; }
                if (!TryTwoPlayerDeck(out var guestDeck)) { scene.ConnectionLost(); CloseTwoPlayerConnection(); return; }
                connection.Send(new JoinGameMessage(twoPlayerGames[cue.Game].Id, scene.PlayerName, guestDeck));
                break;
            case TwoPlayerCueKind.Disconnect:
                CloseTwoPlayerConnection();
                break;
            case TwoPlayerCueKind.Exit:
                CloseTwoPlayerConnection();
                twoPlayer = null;
                screen = "duel-menu";
                break;
        }
    }

    /// <summary>The deck of a Single Duel (DuelDeckChooser: a deck of user/decks, or a CPU deck).</summary>
    static bool TryTwoPlayerDeck(out OnlineDeck deck)
    {
        deck = new([], []);
        try
        {
            var chooser = duelDeckChooser ?? throw new InvalidDataException("Deck chooser unavailable.");
            var player = chooser.ChoosePlayer(Random.Shared, playerOptions.Deck);
            Console.WriteLine($"[2p] deck: {player.Source}");
            deck = new([.. player.Deck.Select(c => c.Id)], [.. player.FusionDeck.Select(c => c.Id)]);
            return true;
        }
        catch (InvalidDataException ex)
        {
            twoPlayerNotice = ex.Message;
            return false;
        }
    }

    /// <summary>The connection's progress and the server's messages, until the match starts.</summary>
    static void PumpTwoPlayerNetwork(NativeTwoPlayerScene scene)
    {
        if (twoPlayerNameCheck is { InUse.IsCompleted: true } name)
        {
            twoPlayerNameCheck = null;
            try
            {
                // A search that could not be made does not keep anybody from hosting.
                if (name.InUse is { IsCompletedSuccessfully: true, Result: true }) throw new InvalidOperationException(OnlineServer.NameTaken(name.Request.Name));
                twoPlayerOpening = HostOnLocalNetwork(name.Request).WaitAsync(TimeSpan.FromSeconds(10));
            }
            catch (Exception ex) when (ex is System.Net.Sockets.SocketException or InvalidOperationException)
            {
                twoPlayerNotice = ex.Message;
                Console.Error.WriteLine("[2p] " + ex.Message);
                CloseTwoPlayerConnection();
                scene.ConnectionLost();
            }
        }
        if (twoPlayerOpening is { IsCompleted: true } opening)
        {
            twoPlayerOpening = null;
            if (opening.IsCompletedSuccessfully)
            {
                twoPlayerConnection = opening.Result;
                scene.Opened();
            }
            else
            {
                var error = opening.Exception?.GetBaseException();
                twoPlayerNotice = $"Could not reach {(twoPlayerBrowser is not null ? "that game" : MasterServer?.ToString() ?? "this computer's own game")}: {error?.Message ?? "cancelled"}";
                Console.Error.WriteLine("[2p] " + twoPlayerNotice);
                if (twoPlayerBrowser is not null) scene.JoinRefused(); // the others may still be there
                else { CloseTwoPlayerConnection(); scene.ConnectionLost(); }
            }
        }
        if (twoPlayerBrowser is { } browser && scene.State == NativeTwoPlayerScene.Phase.Browse)
        {
            var games = browser.Games;
            if (!games.SequenceEqual(twoPlayerLanGames))
            {
                twoPlayerLanGames = games;
                scene.SetGames(games.Select(game => game.SameVersion ? game.HostName : game.HostName + " (other version)"));
            }
        }
        if (twoPlayerConnection is not { } connection) return;
        while (connection.TryTake(out var received))
        {
            switch (received)
            {
                case GamesMessage games:
                    twoPlayerGames = games.Games;
                    scene.SetGames(games.Games.Select(g => g.HostName));
                    break;
                case JoinRefusedMessage refused:
                    twoPlayerNotice = refused.Reason;
                    scene.JoinRefused();
                    if (twoPlayerBrowser is null) break;
                    twoPlayerConnection = null;
                    connection.Dispose();
                    return;
                case WaitingMessage:
                    break;
                case ErrorMessage error:
                    twoPlayerNotice = "Server: " + error.Reason;
                    Console.Error.WriteLine("[2p] " + twoPlayerNotice);
                    CloseTwoPlayerConnection();
                    scene.ConnectionLost();
                    return;
                case MatchStartedMessage start:
                {
                    // The connection now belongs to the online duel, which reads the rest of the inbox. So does the server of who hosts.
                    var host = twoPlayerHost;
                    twoPlayerConnection = null;
                    twoPlayerHost = null;
                    twoPlayerGames = [];
                    StopBrowsing();
                    twoPlayer = null;
                    LeaveOnline();
                    online = new(connection, new(scene.PlayerName, null, null, false, false, null)) { Status = "Playing.", Host = host };
                    BeginOnlineMatch(online, start);
                    if (screen == "two-player") screen = "duel";
                    return;
                }
            }
        }
        if (connection.Failure is { } failure || connection.Closed)
        {
            twoPlayerNotice = connection.Failure ?? (MasterServer is null ? "The other player closed the game." : "The server closed the connection.");
            CloseTwoPlayerConnection();
            scene.ConnectionLost();
        }
    }

    static void DrawTwoPlayerScene(NativeTwoPlayerScene scene)
    {
        Raylib.DrawRectangle(0, 0, 800, 600, Color.Black);
        var (red, green, blue) = NativeDetailPanel.DecodeColorRef(NativeTwoPlayerScene.TextColorRef);
        var textColor = new Color(red, green, blue, (byte)255);
        foreach (var draw in scene.Draws())
        {
            switch (draw.Kind)
            {
                case TwoPlayerDrawKind.Surface:
                    Raylib.DrawTexture(graphics.Texture(draw.Resource), draw.X, draw.Y, Color.White);
                    break;
                case TwoPlayerDrawKind.Keyed:
                case TwoPlayerDrawKind.Cursor:
                {
                    var texture = graphics.CornerKeyedBitmapTexture(draw.Resource);
                    int height = draw.SourceHeight > 0 ? draw.SourceHeight : texture.Height;
                    Raylib.DrawTextureRec(texture, new Rectangle(0, draw.SourceY, texture.Width, height),
                        new System.Numerics.Vector2(draw.X, draw.Y), Color.White);
                    break;
                }
                case TwoPlayerDrawKind.NameText:
                {
                    var (x, y, width, height) = scene.NameBox;
                    BeginLogicalScissor(x, y, width, height);
                    var font = duelTheme.DetailTextFont(bold: false);
                    if (font is Font nameFont)
                        DrawTextAt(nameFont, draw.Text, new(draw.X, draw.Y), NativeTwoPlayerScene.NameFontSize, 0, textColor);
                    else Raylib.DrawText(draw.Text, draw.X, draw.Y, NativeTwoPlayerScene.NameFontSize, textColor);
                    Raylib.EndScissorMode();
                    break;
                }
                case TwoPlayerDrawKind.ListText:
                {
                    var font = duelTheme.DialogTextFont();
                    if (font is Font listFont)
                    {
                        float width = TextWidth(listFont, draw.Text, NativeTwoPlayerScene.ListFontSize);
                        DrawTextAt(listFont, draw.Text, new(draw.X - width / 2, draw.Y - NativeTwoPlayerScene.ListFontSize / 2f),
                            NativeTwoPlayerScene.ListFontSize, 0, textColor);
                    }
                    else
                    {
                        int width = Raylib.MeasureText(draw.Text, NativeTwoPlayerScene.ListFontSize);
                        Raylib.DrawText(draw.Text, draw.X - width / 2, draw.Y - NativeTwoPlayerScene.ListFontSize / 2,
                            NativeTwoPlayerScene.ListFontSize, textColor);
                    }
                    break;
                }
            }
        }
        // Not native: why the shutter went back up (the original only has a message box for a missing DirectX 9).
        string line = twoPlayerNotice.Length > 0 && scene.State is NativeTwoPlayerScene.Phase.Select or NativeTwoPlayerScene.Phase.Browse ? twoPlayerNotice
            : scene.State is not (NativeTwoPlayerScene.Phase.Select or NativeTwoPlayerScene.Phase.Browse or NativeTwoPlayerScene.Phase.Connected) ? ""
            : MasterServer is { } server ? $"Server: {server.Authority}"
            : twoPlayerHost is { CanBeFound: false } blind ? $"Another program uses the search port: your game will not be listed."
            : twoPlayerHost is not null ? "Open to this network. Not in your friend's list? Let YAMI through your firewall."
            : "Games on this network";
        if (line.Length > 0) Wrap(line, 12, 524, 232, 14); // the empty foot of the left panel
    }
}
