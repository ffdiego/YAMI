using System.Text.Json;
using Joey.Core;
using Joey.LookAndFeel;
using Joey.Online;
using Raylib_cs;

/// <summary>
/// Duel menu (menu_?_d_ani*, the strip that replaces the main one after DUEL) and the 2-Player Duel screen
/// (<see cref="NativeTwoPlayerScene"/>). The original's host ran the duel over DirectPlay; here the server is the
/// authority, so HOST opens a listed game on the server and GUEST lists those games and joins one. The duel itself is
/// the usual online client (<see cref="OnlineDuelScreen"/> / O04).
/// </summary>
static partial class Game
{
    const string DuelMenuNormal = @"j\title\menu_e_d_ani0.bmp", DuelMenuHighlight = @"j\title\menu_e_d_ani6.bmp";
    // SINGLE DUEL, MATCH DUEL, DUELIST Lv. (the plaque of the stars, not a button), REPLAY MODE and 2-PLAYER DUEL.
    static readonly bool[] DuelMenuEnabled = [true, true, false, true, true];
    const string DefaultOnlineServer = "ws://127.0.0.1:5180/ws";
    const int TwoPlayerFallbackUpdatesPerSecond = 30;

    static NativeTwoPlayerScene? twoPlayer;
    static NativeTwoPlayerScene.Layout? twoPlayerLayout;
    static Task<OnlineConnection>? twoPlayerOpening;
    static OnlineConnection? twoPlayerConnection;
    static IReadOnlyList<OpenGame> twoPlayerGames = [];
    static string twoPlayerNotice = "";
    static string? twoPlayerServerArg;
    static double twoPlayerRemainder;
    static string duelUserDir = "user";
    static TwoPlayerInput twoPlayerLatched;

    sealed record TwoPlayerSettings(string? PlayerName, string? Server);

    static string TwoPlayerSettingsPath => Path.Combine(duelUserDir, "online.json");

    static TwoPlayerSettings LoadTwoPlayerSettings()
    {
        try
        {
            if (File.Exists(TwoPlayerSettingsPath))
                return JsonSerializer.Deserialize<TwoPlayerSettings>(File.ReadAllText(TwoPlayerSettingsPath),
                    OnlineProtocol.Json) ?? new(null, null);
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine("[2p] cannot read " + TwoPlayerSettingsPath + ": " + ex.Message);
        }
        return new(null, null);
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

    /// <summary>The server: <c>--server=</c>, else <c>user/online.json</c>, else a local server on the default port.
    /// The original kept HostName/PortNo in the registry, with no field on screen (0041FF50).</summary>
    static Uri TwoPlayerServer() =>
        new(twoPlayerServerArg ?? LoadTwoPlayerSettings().Server ?? DefaultOnlineServer);

    static void DrawDuelMenu()
    {
        if (graphics.Menu is not { } menu) { screen = "menu"; return; }
        Raylib.DrawTexture(graphics.Texture(MenuResources.Background), 0, 0, Color.White);
        int hover = menu.Hit(mouse.X, mouse.Y);
        for (int row = 0; row < 5; row++)
        {
            bool enabled = DuelMenuEnabled[row];
            var texture = graphics.Texture(enabled && hover == row ? DuelMenuHighlight : DuelMenuNormal);
            Raylib.DrawTextureRec(texture, new Rectangle(0, row * 50, 400, 50),
                new System.Numerics.Vector2(menu.Buttons.X, menu.Buttons.Y + row * 50), enabled || row == DuelistLevelRow ? Color.White : new Color(150, 150, 150, 255));
        }
        DrawDuelistLevel();
        if (duelStartError.Length > 0) UiMessage(duelStartError, 400, 264);
        if (Raylib.IsKeyPressed(KeyboardKey.Escape) || Raylib.IsMouseButtonPressed(MouseButton.Right))
        {
            PlayDuelSound(DuelSoundCue.Return);
            screen = "menu";
            return;
        }
        if (!Raylib.IsMouseButtonPressed(MouseButton.Left) || hover < 0 || !DuelMenuEnabled[hover]) return;
        PlayDuelSound(DuelSoundCue.Decide);
        if (hover is 0 or 1) { duelFromMenu = true; StartCpuDuel(match: hover == 1); duelFromMenu = false; }
        else if (hover == 3) OpenReplayList();
        else if (hover == 4) OpenTwoPlayer();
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
        // 0041FF50: the saved PlayerName, else the Windows user name, else "Nameless".
        string name = LoadTwoPlayerSettings().PlayerName is { Length: > 0 } saved ? saved
            : Environment.UserName is { Length: > 0 } user ? user : "Nameless";
        twoPlayer = new(layout, name, Size(NativeTwoPlayerScene.Layout.HostOn), Size(NativeTwoPlayerScene.Layout.Switch),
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
        twoPlayerGames = [];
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
            Cancel = latched.Cancel || Raylib.IsKeyPressed(KeyboardKey.Escape) || Raylib.IsMouseButtonPressed(MouseButton.Right),
            Up = latched.Up || Raylib.IsKeyPressed(KeyboardKey.Up),
            Down = latched.Down || Raylib.IsKeyPressed(KeyboardKey.Down),
            Left = latched.Left || !naming && Raylib.IsKeyPressed(KeyboardKey.Left),
            Right = latched.Right || !naming && Raylib.IsKeyPressed(KeyboardKey.Right),
            Confirm = latched.Confirm || Raylib.IsKeyPressed(KeyboardKey.Enter) || Raylib.IsKeyPressed(KeyboardKey.KpEnter),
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
            if (scene.Warp is { } warp && (keyboard || scene.State == NativeTwoPlayerScene.Phase.Select)) WarpLogicalMouse(warp.X, warp.Y);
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
                SaveTwoPlayerSettings(LoadTwoPlayerSettings() with { PlayerName = scene.PlayerName });
                break;
            case TwoPlayerCueKind.Host:
            case TwoPlayerCueKind.Browse:
            {
                CloseTwoPlayerConnection();
                twoPlayerNotice = "";
                OnlineMessage request;
                if (cue.Kind == TwoPlayerCueKind.Host)
                {
                    if (!TryTwoPlayerDeck(out var deck)) { scene.ConnectionLost(); return; }
                    request = new HostMessage(scene.PlayerName, deck);
                }
                else request = new BrowseMessage();
                var server = TwoPlayerServer();
                twoPlayerOpening = OnlineConnection.OpenAsync(server, onlineCatalog, request).WaitAsync(TimeSpan.FromSeconds(10));
                Console.WriteLine($"[2p] {(cue.Kind == TwoPlayerCueKind.Host ? "hosting" : "browsing")} on {server} as {scene.PlayerName}");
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
                twoPlayerNotice = $"Could not reach {TwoPlayerServer()}: {error?.Message ?? "cancelled"}";
                Console.Error.WriteLine("[2p] " + twoPlayerNotice);
                scene.ConnectionLost();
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
                    break;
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
                    // The connection now belongs to the online duel, which reads the rest of the inbox.
                    twoPlayerConnection = null;
                    twoPlayerGames = [];
                    twoPlayer = null;
                    LeaveOnline();
                    var options = new OnlineOptions(TwoPlayerServer(), scene.PlayerName, null, null, false, false, null);
                    online = new(connection, options) { Status = "Playing." };
                    BeginOnlineMatch(online, start);
                    if (screen == "two-player") screen = "duel";
                    return;
                }
            }
        }
        if (connection.Failure is { } failure || connection.Closed)
        {
            twoPlayerNotice = connection.Failure ?? "The server closed the connection.";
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
                    Raylib.BeginScissorMode(x, y, width, height);
                    var font = duelTheme.DetailTextFont(bold: false);
                    if (font is Font nameFont)
                        Raylib.DrawTextEx(nameFont, draw.Text, new(draw.X, draw.Y), NativeTwoPlayerScene.NameFontSize, 0, textColor);
                    else Raylib.DrawText(draw.Text, draw.X, draw.Y, NativeTwoPlayerScene.NameFontSize, textColor);
                    Raylib.EndScissorMode();
                    break;
                }
                case TwoPlayerDrawKind.ListText:
                {
                    var font = duelTheme.DialogTextFont();
                    if (font is Font listFont)
                    {
                        var size = Raylib.MeasureTextEx(listFont, draw.Text, NativeTwoPlayerScene.ListFontSize, 0);
                        Raylib.DrawTextEx(listFont, draw.Text, new(draw.X - size.X / 2, draw.Y - size.Y / 2),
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
        if (twoPlayerNotice.Length > 0 && scene.State == NativeTwoPlayerScene.Phase.Select)
            Wrap(twoPlayerNotice, 270, 560, 520, 14);
    }
}
