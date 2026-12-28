using YAMI.LookAndFeel;
using YAMI.LookAndFeel.Enhanced.Text;
using YAMI.LookAndFeel.Enhanced;
using YAMI.LookAndFeel.Enhanced.CardFaces;
using YAMI.Core;
using Raylib_cs;
using System.Numerics;

return Game.Run(args);

static partial class Game
{
    static readonly Color Background = new(16, 23, 35, 255), Panel = new(29, 42, 57, 255), Gold = new(230, 185, 93, 255);
    static List<Card> cards = [], orderedCards = [], joeyCards = [], playableCards = [];
    static bool joeyOnly;
    static readonly List<int> tributeZones = [];
    // The opponent's monster picked as a Tribute when Soul Exchange lent it (its zone on the opponent's side).
    static int? lentTribute;
    // Hand cards picked as named Tributes (Valkyrion the Magna Warrior), by hand index.
    static readonly List<int> handTributes = [];
    static int PickedTributes => tributeZones.Count + handTributes.Count + (lentTribute is null ? 0 : 1);
    static string screen = "menu", error = "", message = "Select a hand card, then a monster zone.";
    static int page, selected, hand = -1, attacker = -1;
    static Duel duel = null!;
    static DatGraphics graphics = null!;
    static DuelTheme duelTheme = null!;
    static bool includeUnused;
    static readonly DuelPresentationClock presentation = new(new DuelLookAndFeel());
    static string previousDuelMessage = "";
    // Fast (60 updates/s, the original under -speedy) is the App default since 14/12/2026: comparisons run the
    // original with -speedy and step update by update. --classic (30 updates/s) and --instant are explicit opt-ins.
    // --enhanced is a resource profile and wins over the timing profiles: it is already Fast and
    // honours --mute-joey; --instant is reported as ignored instead of silently dropping the HD faces.
    static DuelLookAndFeel SelectPresentationStyle(string[] args, PlayerOptions? options = null)
    {
        bool mute = args.Contains("--mute-joey") || options?.Joey == JoeyBehavior.NoVoice;
        double savedSpeed = args.Contains("--fast") ? 2 : 2 * (
            double.TryParse(Option(args, "--speed="), System.Globalization.CultureInfo.InvariantCulture, out double speed) &&
                duelSpeeds.Contains(speed) ? speed : options?.DuelSpeed ?? 1); // the look and feel counts from Classic = 1
        if (args.Contains("--enhanced"))
        {
            if (args.Contains("--instant"))
                Console.Error.WriteLine("[enhanced] --instant is ignored: --enhanced plays at the Fast speed.");
            return new EnhancedLookAndFeel
            {
                Packs = PacksInUse(args),
                MuteJoey = mute,
                SpeedOverride = savedSpeed,
            };
        }
        return args.Contains("--instant") ? new InstantLookAndFeel()
            : args.Contains("--classic") || savedSpeed == 1
                ? mute ? new SilentLookAndFeel() : new DuelLookAndFeel()
            : mute ? new SilentLookAndFeel { SpeedOverride = savedSpeed }
            : new FastLookAndFeel { SpeedOverride = savedSpeed };
    }

    // --enhanced (not the native presentation): the logical 800x600 scene is drawn into a canvas
    // up to EnhancedLookAndFeel.MaxCanvasScale times larger, through a Camera2D, so that its
    // HD card faces reach the window. Classic keeps the native 800x600 canvas untouched.
    static EnhancedLookAndFeel? enhanced;
    static CardFaceRenderer? cardFaces;
    static ResourceOverlay? spriteOverlay;
    /// <summary>
    /// F4 under --enhanced: false shows the classic resources (DAT sprites, DAT card images, native 800x600 canvas)
    /// without touching the presentation clock. Enhanced already runs at the Fast speed of the default profile,
    /// so the toggle never changes durations, cues or the command sequence.
    /// </summary>
    static bool enhancedView = true;
    static CardFaceRenderer? ActiveCardFaces => enhancedView ? cardFaces : null;
    /// <summary>Canvas pixels per logical pixel; 1 outside --enhanced.</summary>
    static float canvasZoom = 1;

    /// <summary>The logical screen is 600 high and 800 wide; Deck Construction and the Card List are as wide as the window,
    /// up to 16:9 (U3). It changes only between frames.</summary>
    static int logicalWidth = 800;
    const int WidestLogicalWidth = 1068;

    static int LogicalWidth() => screen is "duel" ? DuelWidth() : screen is "deck" or "cards"
        ? Math.Clamp((int)MathF.Round(600f * Raylib.GetScreenWidth() / Math.Max(1, Raylib.GetScreenHeight())), 800 + ListShift, WidestLogicalWidth) : 800;

    /// <summary>BeginScissorMode in logical 800x600 coordinates (the camera does not scale scissors).</summary>
    static void BeginLogicalScissor(int x, int y, int width, int height) =>
        Raylib.BeginScissorMode((int)MathF.Floor((x + canvasShift) * canvasZoom), (int)MathF.Floor(y * canvasZoom),
            (int)MathF.Ceiling(width * canvasZoom), (int)MathF.Ceiling(height * canvasZoom));

    public static int Run(string[] args)
    {
        if (args.Contains("--legacy-actions"))
        {
            Console.Error.WriteLine("Legacy action mode has been removed. The typed action queue is required.");
            return 1;
        }
        if (args is ["--check-console-startup"]) return CheckConsoleStartup();
        if (args.Contains("--inspect-voice-dat") || Option(args,"--review-voice=") is not null)
            return VoiceAudioReview.Run(Option(args,"--voice-dat="),
                args.Contains("--inspect-voice-dat"), Option(args,"--review-voice="),
                args.Contains("--mute-joey"));
        using var resources = new DatGraphics();
        graphics = resources;
        includeUnused = args.Contains("--include-unused");
        useLegacySelection = args.Contains("--legacy-selection");
        aiReactionsDisabled = args.Contains("--disable-ai-reactions");
        devKeys = args.Any(arg => arg is "--dev" or "--duel-console" || arg.StartsWith("--duel-script="));
        duelUserDir = Option(args, "--user-dir=") ?? UserDirectory.Default();
        if (!IgnoresPlayerOptions(args))
        {
            startupArgs = args;
            AppLog.Start(duelUserDir);
            PreparePlayerFolders();
        }
        // The Options may ask for the Enhanced resources, which are loaded with the rest of the game.
        if (!IgnoresPlayerOptions(args) && (ReadPlayerOptions(args) ?? new()).Enhanced && !args.Any(arg => arg is "--enhanced" or "--classic" or "--instant")) args = [.. args, "--enhanced"];
        presentation.SetStyle(SelectPresentationStyle(args));
        if (Option(args, "--native-cosine=") is string cosinePath)
        {
            try
            {
                effectCosine = NativeCosineCapture.Read(cosinePath);
                effectCosineSource = "native-runtime-capture";
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
            {
                Console.Error.WriteLine("[visual] " + ex.Message);
                return 1;
            }
        }
        Console.WriteLine($"[visual] cosine source: {effectCosineSource}");
        string? dataArchivePath = null;
        try
        {
            string? path = args.FirstOrDefault(a => !a.StartsWith("--"));
            // A released copy has the original's files beside it; a developer's, in ../passion.
            path ??= GameFiles.Plain(AppContext.BaseDirectory) ?? GameFiles.Plain(Environment.CurrentDirectory);
            if (path == null)
            {
                for (var d = new DirectoryInfo(Environment.CurrentDirectory); d != null; d = d.Parent)
                {
                    string folder = Path.Combine(d.FullName, "passion");
                    if (GameFiles.Plain(folder) is { } found) { path = found; break; }
                }
            }
            if (path == null) throw new FileNotFoundException("data.dat not found. Put data.dat and Voice.dat of Joey the Passion beside YAMI.");
            if (args.Contains("--inspect-visual-dat"))
            {
                using var inspected = new Archive(path);
                return VisualManifestProbe.Export(inspected);
            }
            var overlay = (presentation.Style as EnhancedLookAndFeel)?.CreateResourceOverlay();
            spriteOverlay = overlay;
            var archive = graphics.Open(path, overlay);
            if (overlay is not null) ReportResourceOverlay(archive, overlay);
            if (Option(args, "--export-upscale-input=") is string upscaleInput)
                return ExportUpscaleInput(archive, upscaleInput, Option(args, "--sprite-prefix=") ?? "j/");
            ConfigureDisabledChainReview(args, archive);
            ConfigureChainReview(args, archive);
            ConfigureTurnNotice(archive);
            ValidatePlacementBank(archive);
            // Online identity is the whole catalogue, as the server loads it; the App plays without placeholders.
            onlineCatalog = Catalog.Load(archive);
            cards = CardArtwork.WithoutPlaceholders(archive, onlineCatalog);
            graphics.LoadArtwork(cards);
            ConfigureCardStatusReview(args, archive);
            ConfigureFusionReview(args, archive);
            ConfigureGeneralFusionReview(args, archive);
            ConfigureLiveGeneralFusion(archive);
            ConfigureLiveBreak(archive);
            ConfigureLiveRandomBanks(archive);
            ConfigureLiveAffect(archive);
            ConfigureLiveExclusion(archive);
            ConfigureLiveDisabledChain(archive);
            ConfigureLiveChain(archive);
            ConfigureLiveHelp(archive); InitializeSpiritMessages(archive);
            ConfigureLayerFontReview(args, archive);
            ConfigureDiceReview(args, archive);
            ConfigureCoinReview(args, archive);
            ConfigureAlternativeExclusionReview(args, archive);
            ConfigureReactionReview(args, archive);
            ConfigureLiveActivationReaction(archive);
            ConfigureSummonCutIn(archive);
            ConfigureLiveOpeningBust(archive);
            ConfigureLiveJanken(archive);
            ConfigureMatchDuel(archive);
            ConfigureLiveResultBust(archive);
            ConfigureBreakFieldReview(args, archive);
            if (new[] { chainReview is not null, statusReviewCard is not null, disabledChainReviewTarget is not null, fusionReviewCard is not null, generalFusionReview is not null, layerFontReviewMode is not null, diceReview is not null, coinReview is not null, altExReviewMode is not null, ReactionReviewActive, breakReviewCardPath is not null }.Count(active => active) > 1)
                throw new InvalidDataException("Choose one isolated review mode.");
            orderedCards = CardListResources.Sort(cards, archive.Read(@"bin#\card_sorteng.bin"));
            byte[] packs = archive.Read(@"bin#\card_pack.bin");
            playableCards = CardListResources.ForPacks(orderedCards, packs);
            DuelArtworkPolicy.ValidateMappings(playableCards, graphics.Artwork.For, graphics.Artwork.MiniFor);
            if (!includeUnused) orderedCards = playableCards;
            joeyCards = CardListResources.ForPacks(playableCards, packs, 4);
            Console.WriteLine($"Read {archive.Entries.Count} archive entries and {cards.Count} card records from {path}");
            Console.WriteLine($"Card List: {orderedCards.Count} entries (include unused: {includeUnused})");
            InitializeDeck(args, path);
            LoadPlayerOptions(args);
            duelDeckChooser = DuelDeckChooser.FromArgs(archive, cards, duelUserDir, args);
            if (Option(args, "--replay-timing=") is null) ConfigureOpponents(args, path);
            if (!IgnoresPlayerOptions(args))
            {
                duelDeckChooser.WritePresets(archive);
                LoadJoeyProgress();
            }
            dataArchivePath = path;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or KeyNotFoundException or OverflowException)
        { error = ex.Message; Console.Error.WriteLine(error); }
        if (args.Contains("--inspect-visual-dat")) return 1;
        if ((Option(args, "--review-chain=") is not null || Option(args, "--review-disabled-chain=") is not null || Option(args, "--review-card-status=") is not null || Option(args, "--review-attached-fusion=") is not null || args.Contains("--review-general-fusion") || Option(args, "--review-general-fusion-cards=") is not null || Option(args, "--review-layerfont=") is not null || Option(args, "--review-dice=") is not null || Option(args, "--review-coin=") is not null || Option(args, "--review-alternative=") is not null || Option(args, "--review-exclusion=") is not null || Option(args, "--review-reaction=") is not null || Option(args, "--review-break=") is not null) && error.Length > 0) return 1;
        if (args.Contains("--duel-headless"))
        {
            if (error.Length > 0) return 1;
            try { return RunCpuDuelHeadless(); }
            catch (InvalidDataException ex) { Console.Error.WriteLine(ex.Message); return 1; }
        }
        if (args.Contains("--check-deck")) return CheckDeck();
        if (args.Contains("--check-data")) return error.Length == 0 ? 0 : 1;
        if (args.Contains("--check-graphics"))
        {
            if (error.Length > 0) return 1;
            try { graphics.Validate(); return 0; }
            catch (Exception ex) when (ex is InvalidDataException or IOException or KeyNotFoundException)
            { Console.Error.WriteLine(ex.Message); return 1; }
        }
        if (OperatingSystem.IsLinux() && string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DISPLAY")) && string.IsNullOrEmpty(Environment.GetEnvironmentVariable("WAYLAND_DISPLAY")))
        { Console.Error.WriteLine("No graphical session available. Run from a desktop terminal; use --check-data or --check-graphics for validation."); return 2; }
        duel = new(cards);
        onlineOptions = ParseOnlineOptions(args);
        twoPlayerServerArg = Option(args, "--server=");
        if (onlineOptions is not null && error.Length > 0) return 1;
        string? labScriptPath = Option(args, "--duel-script=");
        if (args.Contains("--duel-console") || labScriptPath is not null)
        {
            if (error.Length > 0) { Console.Error.WriteLine(error); return 1; }
            try { StartConsoleLab(labScriptPath is null ? null : File.ReadAllLines(labScriptPath)); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
            { Console.Error.WriteLine(ex.Message); return 1; }
        }
        else if (args.Contains("--hotseat") || args.Contains("--test-fixture"))
        {
            // Development only: a local duel with both sides played by hand, out of the menus since U1.
            if (error.Length > 0) { Console.Error.WriteLine(error); return 1; }
            useTestFixture = args.Contains("--test-fixture");
            if (useTestFixture) useImportedDeck = false;
            StartDebugDuel();
            if (duelStartError.Length > 0) { Console.Error.WriteLine(duelStartError); return 1; }
        }
        else if (onlineOptions is null && error.Length == 0 && chainReview is null && disabledChainReviewTarget is null && statusReviewCard is null && fusionReviewCard is null && generalFusionReview is null && layerFontReviewMode is null && diceReview is null && coinReview is null && altExReviewMode is null && !ReactionReviewActive && breakReviewCardPath is null && args.Contains("--duel")) StartCpuDuel();
        // Suppress routine INFO texture/cache messages, not warnings/errors.
        // Do not initialize raylib solely to configure logging in headless modes.
        Raylib.SetTraceLogLevel(args.Contains("--raylib-verbose") ? TraceLogLevel.Info : TraceLogLevel.Warning);
        Raylib.SetConfigFlags(ConfigFlags.ResizableWindow);
        Raylib.InitWindow(800, 600, "YAMI");
        SetWindowIcon();
        duelTheme = new();
        if (Option(args, "--window-scale=") is string windowScale &&
            float.TryParse(windowScale, System.Globalization.CultureInfo.InvariantCulture, out float factor) && factor > 0)
            Raylib.SetWindowSize((int)(800 * factor), (int)(600 * factor));
        enhanced = presentation.Style as EnhancedLookAndFeel;
        graphics.RoundCards = enhanced is not null;
        graphics.CardBack = enhanced is null ? null : new CardTemplate(enhanced.Packs).Image(CardTemplate.Back);
        LoadFineFonts();
        cardTexts = enhanced is null || packsInUse is null ? CardTexts.None : CardTexts.From(packsInUse.InUse);
        cardFaces = enhanced?.CreateCardFaces();
        if (cardFaces is not null) cardFaces.Texts = cardTexts;
        largeCardFaces = enhanced?.CreateLargeCardFaces(); // used by some layouts, but its fonts take as long to read
        if (largeCardFaces is not null) largeCardFaces.Texts = cardTexts;
        if (Option(args, "--hd-card-review=") is string hdReview)
        {
            int code = RunHdCardFaceReview(hdReview, Option(args, "--hd-card-ids="));
            cardFaces?.Dispose();
            duelTheme.Dispose();
            Raylib.CloseWindow();
            return code;
        }
        try
        {
            if (Option(args, "--duel-theme=") is string directory) duelTheme.Load(directory);
            string? board = Option(args, "--duel-board-dat=");
            string? back = Option(args, "--duel-back-dat=");
            if (error.Length > 0 && (board is not null || back is not null))
                throw new InvalidDataException(error);
            if (error.Length == 0)
            {
                duelTheme.LoadDatArt(graphics,
                    board ?? (duelTheme.Board is null ? DatGraphics.DuelBoard : null),
                    back ?? (duelTheme.CardBack is null ? DatGraphics.DuelBack : null));
                if (duelTheme.UsesNativeCardBack)
                    _ = graphics.Texture(DatGraphics.MiniCardBack);
                // Native detail uses an English GDI face, not the default
                // raylib bitmap font; keep this confined to the sidebar.
                duelTheme.LoadNativeDetailFonts();
                if (breakReviewCardPath is not null)
                {
                    InitializeBreakFieldReview();
                    screen = "break-review";
                    Console.WriteLine("[V22 review] F7 native Update, F8 reset, F12 capture; field-only diagnostic compositor");
                }
                if (ReactionReviewActive)
                {
                    InitializeReactionReview();
                    screen = "reaction-review";
                    Console.WriteLine("[V31 review] F5 play/pause 30 FPS, F6 speedy 60 FPS, F7 step, F8 reset, F9 optional audio release, F12 capture");
                }
                if (chainReview is not null)
                {
                    foreach (string resource in chainReviewResources) _ = graphics.Texture(resource);
                    screen = "active-chain-review";
                    Console.WriteLine("[V23 review] F5 release, F7 step, F8 reset, F12 capture; diagnostic compositor");
                }
                if (disabledChainReviewTarget is not null)
                {
                    foreach (string resource in disabledChainReviewResources) _ = graphics.Texture(resource);
                    screen = "chain-review";
                    Console.WriteLine("[V12 review] F7 step, F8 reset, F12 capture, Escape exit; blend not verified");
                }
                if (statusReviewCard is not null)
                {
                    ValidateCardStatusReview();
                    screen = "status-review";
                    Console.WriteLine("[V08 review] F7 step, F8 reset, F12 capture, Escape exit; synthetic state, blend not verified");
                }
                if (altExReviewMode is not null)
                {
                    InitializeAlternativeExclusionReview();
                    screen = "alt-ex-review";
                    Console.WriteLine("[V25/V26 review] F7 native step, F9 Draw only, F5 play/pause exclusion, F8 reset, F12 capture");
                }
                if (coinReview is not null)
                {
                    InitializeCoinReview();
                    screen = "coin-review";
                    Console.WriteLine("[V20 review] F7 step, F8 reset, F12 capture; sparkles included; reflection plan only; diagnostic compositor");
                }
                if (diceReview is not null)
                {
                    InitializeDiceReview();
                    screen = "dice-review";
                    Console.WriteLine("[V21 review] F7 update+draw, F9 Draw only, F8 reset, F12 capture; diagnostic compositor");
                }
                if (layerFontReviewMode is not null)
                {
                    foreach (string resource in layerFontReviewResources) _ = graphics.Texture(resource);
                    screen = "layerfont-review";
                    Console.WriteLine("[V27/V28 review] F5 display gate, F7 one Draw, F8 reset, F12 capture; provisional compositor");
                }
                if (generalFusionReview is not null)
                {
                    InitializeGeneralFusionReview();
                    screen = "general-fusion-review";
                    Console.WriteLine("[V11 review] General fusion review: F7 update+draw, F9 draw only, F8 reset, F12 capture; cards opt-in, scratch/result overlay omitted");
                }
                if (fusionReviewCard is not null)
                {
                    _ = graphics.Texture(fusionReviewResources[0]);
                    screen = "fusion-review";
                    Console.WriteLine("[V11 review] F5 release, F6 associated card, F7 update+draw, F8 reset, F9 draw only, F12 capture, Escape exit");
                }
            }
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or KeyNotFoundException)
        {
            Console.Error.WriteLine(ex.Message);
            duelTheme.Dispose();
            graphics.Dispose();
            Raylib.CloseWindow();
            return 1;
        }
        Raylib.SetExitKey(KeyboardKey.Null); ApplyFrameRate();
        // For the entire lifetime of an initialized DAT application, the
        // window uses ONE original YGA cursor. Hide the operating-system
        // pointer once at the window level, not inside the duel renderer.
        bool useNativeCursor = error.Length == 0;
        if (useNativeCursor)
        {
            _ = graphics.Texture(NativeDuelCursor.DefaultPointer);
            Raylib.HideCursor();
        }
        var canvas = Raylib.LoadRenderTexture(800, 600);
        // Keep the 800x600 original DAT pixels discrete when scaling the window.
        Raylib.SetTextureFilter(canvas.Texture, TextureFilter.Point);
        using var audio = error.Length == 0 ? DuelAudioPlayer.Open(Option(args,"--voice-dat="),dataArchivePath,args.Contains("--no-audio")) : null;
        duelAudio = audio;
        if (audio is not null) audio.Replacement = path => enhanced is not null && enhancedView ? packsInUse?.Sound(path) : null;
        foreach (var other in otherOpponents.Values)
            if (other.VoiceFile is { } voices) audio?.Add(other.Character, voices);
        if (error.Length == 0)
        {
            ConfigureJoeyVoiceLengths(Option(args, "--voice-dat="), dataArchivePath);
            QueueDuelResources();
            if (Option(args, "--replay-timing=") is null) WarmUpRules();
        }
        bool quit = false;
        measuringEffects = args.Contains("--measure-effects");
        ReplayDriver? replayDriver = null;
        if (error.Length == 0 && Option(args, "--replay-timing=") is { } timingReplay)
        {
            if (int.TryParse(Option(args, "--timing-draws="), out int draws) && draws > 0) replayDrawsPerStep = draws;
            replayDriver = StartReplayTiming(args, timingReplay, Option(args, "--timing-out=") ?? "scratch/replay-timing.json");
            screen = "duel";
            pendingJanken = false;
        }
        // Online: connect once the window exists, so that the lobby can show the connection's progress.
        if (onlineOptions is not null) StartOnline(onlineOptions);
        float onlineExitDelay = 3;
        ApplyFullscreen();
        while (!Raylib.WindowShouldClose() && !quit)
        {
            if (onlineExitCode is not null && (onlineExitDelay -= Raylib.GetFrameTime()) <= 0) quit = true;
            if (replayDriver is not null && replayDraw == 0 && !replayDriver.BeginFrame()) break;
            // Native order: Joey's opening, then rock-paper-scissors (0045E670), then the duel.
            if (screen == "duel" && pendingJanken) BeginLiveJanken();
            if (Raylib.IsKeyPressed(KeyboardKey.F11)) ToggleFullscreen();
            if (!measuringEffects) ApplyFrameRate(); // the window may have moved to another monitor
            else if (AdvanceEffectMeasure()) break;
            duelAudio?.UpdateMusic(args.Contains("--no-music") ? null : screen is "duel" or "result-bust" && resultMusic is not null ? resultMusic : screen == "duel" && duel is not null
                ? cutInMusic ?? DuelSoundAssets.DuelMusic(musicLife[0], musicLife[1], nativeMode: liveMatch is null ? 0 : 1) : DuelSoundAssets.Music(screen));
            graphics.BeginFrame();
            if (reactionLog) LogSlowFrame();
            CaptureJankenExit();
            CaptureSceneTransition(canvas);
            PumpResources();
            logicalWidth = LogicalWidth();
            int width = logicalWidth;
            const int height = 600;
            float scale = Math.Min(Raylib.GetScreenWidth() / (float)width, Raylib.GetScreenHeight() / (float)height);
            Vector2 origin = new((Raylib.GetScreenWidth() - width * scale) / 2, (Raylib.GetScreenHeight() - height * scale) / 2);
            mouse = (Raylib.GetMousePosition() - origin) / scale;
            AdvancePointerGlide();
            ReadControls();
            AdvanceClickFeedback();
            debugOverlay.ResetFrame();
            if (enhanced is not null && Raylib.IsKeyPressed(KeyboardKey.F4) && !ConsoleCapturesInput)
                ToggleEnhancedView();
            ResizeCanvas(ref canvas, scale);
            fineFonts?.Trim();
            ComposeSidePanel();
            ActiveCardFaces?.ComposePending(TimeSpan.FromMilliseconds(8));
            if (enhancedView) largeCardFaces?.ComposePending(TimeSpan.FromMilliseconds(8));
            Raylib.BeginTextureMode(canvas); Raylib.ClearBackground(Background);
            if (canvasZoom != 1) Raylib.BeginMode2D(new Camera2D { Zoom = canvasZoom });
            NoteTitleScreen();
            if (screen == "break-review")
            {
                if (Raylib.IsKeyPressed(KeyboardKey.Escape)) quit = true;
                DrawBreakFieldReview();
            }
            else if (screen == "opening-bust")
            {
                if (SkipsJoey())
                {
                    SkipLiveOpeningBust();
                }
                else DrawLiveOpeningBust();
            }
            else if (screen == "janken")
            {
                DrawLiveJanken();
            }
            else if (screen == "result-bust")
            {
                if (SkipsJoey()) EndLiveResultBust();
                else DrawLiveResultBust();
            }
            else if (screen == "reaction-review")
            {
                if (Raylib.IsKeyPressed(KeyboardKey.Escape)) quit = true;
                DrawReactionReview();
            }
            else if (screen == "alt-ex-review")
            {
                if (Raylib.IsKeyPressed(KeyboardKey.Escape)) quit = true;
                DrawAlternativeExclusionReview();
            }
            else if (screen == "coin-review")
            {
                if (Raylib.IsKeyPressed(KeyboardKey.Escape)) quit = true;
                DrawCoinReview();
            }
            else if (screen == "dice-review")
            {
                if (Raylib.IsKeyPressed(KeyboardKey.Escape)) quit = true;
                DrawDiceReview();
            }
            else if (screen == "layerfont-review")
            {
                if (Raylib.IsKeyPressed(KeyboardKey.Escape)) quit = true;
                DrawLayerFontReview();
            }
            else if (screen == "general-fusion-review")
            {
                if (Raylib.IsKeyPressed(KeyboardKey.Escape)) quit = true;
                DrawGeneralFusionReview();
            }
            else if (screen == "fusion-review")
            {
                if (Raylib.IsKeyPressed(KeyboardKey.Escape)) quit = true;
                DrawFusionReview();
            }
            else if (screen == "status-review")
            {
                if (Raylib.IsKeyPressed(KeyboardKey.Escape)) quit = true;
                DrawCardStatusReview();
            }
            else if (screen == "active-chain-review")
            {
                if (Raylib.IsKeyPressed(KeyboardKey.Escape)) quit = true;
                DrawChainReview();
            }
            else if (screen == "chain-review")
            {
                if (Raylib.IsKeyPressed(KeyboardKey.Escape)) quit = true;
                DrawDisabledChainReview();
            }
            else if (screen == "menu")
            {
                if (graphics.Menu is { } menu && error.Length == 0)
                {
                    int chosen = DrawTitleMenu(menu, duelStrip: false);
                    if (ConsoleTogglePressed()) StartConsoleLab(null);
                    if (duelStartError.Length > 0) UiMessage(duelStartError, 400, 264);
                    if (screen == "menu" && chosen >= 0)
                    {
                        // DUEL swaps the strip for the duel menu (menu_?_d_ani*, same position in title.txt).
                        if (chosen == 0) { duelStartError = ""; titleMenu.Switch(duel: true); screen = "duel-menu"; }
                        if (chosen == 1) OpenDeckConstruction();
                        if (chosen == 2) screen = "cards";
                        if (chosen == 3) screen = "options";
                        if (chosen == 4) quit = true;
                    }
                }
                else
                {
                    Wrap(error, 30, 80, 740, 20);
                    if (Button("Quit", 30, 500, 150, 50)) quit = true;
                }
            }
            else if (screen == "duel-menu") DrawDuelMenu();
            else if (screen == "two-player") DrawTwoPlayer();
            else if (screen == "replays") DrawReplayList();
            else
            {
                // Online the console stays closed: it would change the mirror behind the server's back.
                if (screen == "duel" && online is null && !WatchingReplay && deckDialog is null) ReadDuelConsoleToggle();
                if (Raylib.IsKeyPressed(KeyboardKey.Escape) && !ConsoleCapturesInput)
                {
                    if (screen == "deck") LeaveDeckConstruction(); // may ask about unsaved changes
                    else if (CardSwapOpen) LeaveCardSwap();
                    else if (screen != "duel") { LeaveOnline(); screen = "menu"; }
                    else if (WatchingReplay) LeaveReplay();
                    else if (EscapeLeavesDuel) LeaveDuel("menu");
                }
                if (screen == "cards") DrawCards();
                else if (screen == "duel")
                {
                    using var table = new CanvasShift(DuelTableShift);
                    debugOverlay.BeginDuelFrame(DevKeyPressed(KeyboardKey.F3),
                        !ConsoleCapturesInput && ButtonPressed(MouseButton.Left), !ConsoleCapturesInput && ButtonPressed(MouseButton.Right),
                        mouse.X, mouse.Y, HotSeat);
                    if (DevKeyPressed(KeyboardKey.F6))
                    {
                        visualReviewPaused = !visualReviewPaused;
                        Console.WriteLine(visualReviewPaused ? "[visual-review] paused" : "[visual-review] resumed");
                    }
                    visualReviewStep = visualReviewPaused && DevKeyPressed(KeyboardKey.F7);
                    DrawDuel();
                }
                else if (screen == "deck") DrawDeckConstruction();
                else if (CardSwapOpen) DrawCardSwap();
                else if (screen == "options") DrawOptions();
                else if (screen == "online") DrawOnlineLobby();
            }

            DrawSceneTransition();
            DrawViewNotice();
            if (canvasZoom != 1) Raylib.EndMode2D();
            Raylib.EndTextureMode();
            if (replayDriver is not null) CaptureReplayTimingShot(canvas);
            if ((screen is "duel" && devKeys || screen is "active-chain-review" or "chain-review" or "status-review" or "fusion-review" or "general-fusion-review" or "layerfont-review" or "dice-review" or "coin-review" or "alt-ex-review" or "reaction-review" or "break-review") && Raylib.IsKeyPressed(KeyboardKey.F12))
            {
                try
                {
                    if (screen == "break-review") CaptureBreakFieldReview(canvas);
                    else if (screen == "reaction-review") CaptureReactionReview(canvas);
                    else if (screen == "active-chain-review") CaptureChainReview(canvas);
                    else if (screen == "chain-review") CaptureDisabledChainReview(canvas);
                    else if (screen == "status-review") CaptureCardStatusReview(canvas);
                    else if (screen == "fusion-review") CaptureFusionReview(canvas);
                    else if (screen == "general-fusion-review") CaptureGeneralFusionReview(canvas);
                    else if (screen == "layerfont-review") CaptureLayerFontReview(canvas);
                    else if (screen == "dice-review") CaptureDiceReview(canvas);
                    else if (screen == "coin-review") CaptureCoinReview(canvas);
                    else if (screen == "alt-ex-review") CaptureAlternativeExclusionReview(canvas);
                    else CaptureVisualReview(canvas);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
                { Console.Error.WriteLine("[visual-review] screenshot failed: " + ex.Message); }
            }
            Raylib.BeginDrawing(); Raylib.ClearBackground(Color.Black);
            // Copied, not blended: a translucent draw also lowers the canvas's own alpha, and blending it again over the
            // black window darkened every fade, glow and shadow (measured 21/12/2026).
            Rlgl.DrawRenderBatchActive();
            Rlgl.DisableColorBlend();
            Raylib.DrawTexturePro(canvas.Texture, new Rectangle(0, 0, canvas.Texture.Width, -canvas.Texture.Height),
                new Rectangle(origin.X, origin.Y, width * scale, height * scale),
                Vector2.Zero, 0, Color.White);
            Rlgl.DrawRenderBatchActive();
            Rlgl.EnableColorBlend();
            DrawClickFeedback(origin, scale);
            if (useNativeCursor) DrawWindowCursor(scale);
            Raylib.EndDrawing();
            if (replayDriver is not null && (replayDraw = (replayDraw + 1) % replayDrawsPerStep) == 0) replayDriver.EndFrame();
        }
        duelAudio = null;
        duelSoundsQueued.Clear();
        audio?.Dispose();
        if (useNativeCursor) Raylib.ShowCursor();
        Raylib.UnloadRenderTexture(canvas);
        cardFaces?.Dispose();
        largeCardFaces?.Dispose();
        fineFonts?.Dispose();
        UnloadVectorCursors();
        UnloadSidePanel();
        duelTheme.Dispose();
        graphics.Dispose(); Raylib.CloseWindow();
        packsInUse?.Dispose();
        LeaveOnline();
        return replayDriver?.ExitCode ?? onlineExitCode ?? 0;
    }
    /// <summary>
    /// --enhanced: lists the sprites that replace DAT entries. A replacement BMP of another size is
    /// drawn at its own size (the draws use the texture's dimensions), so it is reported.
    /// </summary>
    static void ReportResourceOverlay(Archive archive, ResourceOverlay overlay)
    {
        var replaced = overlay.Replaced(archive).ToList();
        int upscaled = archive.Entries.Count(e => overlay.FindHighResolution(e.Name) is not null);
        Console.WriteLine($"[enhanced] {replaced.Count} sprite(s) of the packs replace data.dat entries; " +
            $"{upscaled} have an upscaled PNG.");
        overlay.Paused = true;
        try
        {
            foreach (string name in replaced.Where(n => n.EndsWith(".bmp", StringComparison.OrdinalIgnoreCase)))
            {
                try
                {
                    var original = BitmapInfo.Read(archive.Read(name));
                    var loose = BitmapInfo.Read(overlay.Find(name, ignorePause: true)!.Read());
                    if (original.Width != loose.Width || original.Height != loose.Height)
                        Console.WriteLine($"[enhanced]   {name}: {loose.Width}x{loose.Height} replaces " +
                            $"{original.Width}x{original.Height} and is drawn at its own size.");
                }
                catch (InvalidDataException ex) { Console.Error.WriteLine($"[enhanced]   {name}: {ex.Message}"); }
            }
        }
        finally { overlay.Paused = false; }
    }

    /// <summary>
    /// tools/upscale: writes every BMP sprite under <paramref name="prefix"/> as an opaque PNG, prepared by the
    /// game's own rules and bled into its transparent pixels, at OUT/&lt;DAT path&gt;.png. No window is opened.
    /// </summary>
    static int ExportUpscaleInput(Archive archive, string output, string prefix)
    {
        string normalized = prefix.Replace('/', '\\');
        var names = archive.Entries.Select(e => e.Name)
            .Where(n => n.StartsWith(normalized, StringComparison.OrdinalIgnoreCase) &&
                        n.EndsWith(".bmp", StringComparison.OrdinalIgnoreCase))
            .Order(StringComparer.OrdinalIgnoreCase).ToList();
        int written = 0, failed = 0;
        foreach (string name in names)
        {
            string path = Path.Combine(output, Path.ChangeExtension(name, ".png").Replace('\\', Path.DirectorySeparatorChar));
            try { graphics.ExportUpscaleInput(name, path); written++; }
            catch (Exception ex) when (ex is InvalidDataException or IOException)
            {
                Console.Error.WriteLine($"[upscale] {name}: {ex.Message}");
                failed++;
            }
        }
        Console.WriteLine($"[upscale] {written} sprite(s) under {prefix} -> {Path.GetFullPath(output)}; {failed} failed.");
        return failed == 0 ? 0 : 1;
    }

    static double viewNoticeUntil;

    /// <summary>F4: switches between the Enhanced resources and the classic ones (see <see cref="enhancedView"/>).</summary>
    static void ToggleEnhancedView()
    {
        enhancedView = !enhancedView;
        if (spriteOverlay is not null) spriteOverlay.Paused = !enhancedView;
        graphics.RoundCards = enhancedView;
        viewNoticeUntil = Raylib.GetTime() + 2.5;
        Console.WriteLine($"[enhanced] F4: {(enhancedView ? "enhanced" : "classic")} view");
    }

    static void DrawViewNotice()
    {
        if (Raylib.GetTime() < viewNoticeUntil)
            UiMessage(enhancedView ? "High definition" : "Original look  (F4: back to high definition)", logicalWidth / 2, 20);
    }

    /// <summary>The canvas is the logical screen, one pixel each. Under --enhanced it is as large as the window shows it, at
    /// most MaxCanvasScale times.</summary>
    static void ResizeCanvas(ref RenderTexture2D canvas, float windowScale)
    {
        bool fine = enhanced is not null && enhancedView;
        float zoom = fine ? Math.Clamp(windowScale, 1, Math.Max(1, enhanced!.MaxCanvasScale)) : 1;
        int width = (int)MathF.Round(logicalWidth * zoom), height = (int)MathF.Round(600 * zoom);
        if (canvas.Texture.Width != width || canvas.Texture.Height != height)
        {
            Raylib.UnloadRenderTexture(canvas);
            canvas = Raylib.LoadRenderTexture(width, height);
        }
        // The classic pixels stay discrete when the window is larger.
        Raylib.SetTextureFilter(canvas.Texture, fine ? TextureFilter.Bilinear : TextureFilter.Point);
        canvasZoom = width / (float)logicalWidth;
    }
    static string? Option(string[] args, string prefix) =>
        args.FirstOrDefault(arg => arg.StartsWith(prefix, StringComparison.Ordinal))?[prefix.Length..];
    static Vector2 mouse;
    static readonly DebugOverlayState debugOverlay = new();
    static bool duelDebug => debugOverlay.Enabled;

    /// <summary>The keys that are for who works on the game: F3, F6, F7, F12 and the console's. Only with --dev, or in the console's own runs: a player
    /// who pressed one would be left with a paused duel, or out of it (maintainer, 27/12/2026).</summary>
    static bool devKeys;
    static bool DevKeyPressed(KeyboardKey key) => devKeys && Raylib.IsKeyPressed(key);
    /// <summary>Escape or the right button cuts what Joey says before and after a duel.</summary>
    static bool SkipsJoey() => Raylib.IsKeyPressed(KeyboardKey.Escape) || ButtonPressed(MouseButton.Right);
    static bool PointerPressed(MouseButton button) =>
        !ConsoleCapturesInput && !debugOverlay.CapturesPointerPress && ButtonPressed(button);
    static bool Button(string text, int x, int y, int w, int h, bool enabled = true)
    {
        bool hover = Raylib.CheckCollisionPointRec(mouse, new Rectangle(x, y, w, h));
        Raylib.DrawRectangle(x, y, w, h, enabled && hover ? new Color(65, 86, 103, 255) : Panel);
        Raylib.DrawRectangleLines(x, y, w, h, enabled ? Gold : Color.Gray);
        if (enabled) Focusable(new(x, y, w, h));
        int font = w < 150 ? 14 : 18;
        string caption = text;
        while (caption.Length > 0 && MeasureLabel(caption, font) > w - 16) caption = caption[..^1];
        if (caption.Length < text.Length && caption.Length > 3) caption = caption[..^3] + "...";
        Label(caption, x + 8, y + (h - font) / 2, font, enabled ? Color.White : Color.Gray);
        return enabled && hover && PointerPressed(MouseButton.Left);
    }
    static Font? LabelFont => screen == "duel" && duelTheme.Text is Font own ? own : duelTheme.Fine?.Invoke(TextFace.Label, 18);
    static int MeasureLabel(string text, int size) => LabelFont is Font font
        ? (int)MathF.Ceiling(TextWidth(font, text, size, 1))
        : Raylib.MeasureText(text, size);
    static void Label(string text, int x, int y, int size = 20, Color? color = null)
    {
        if (LabelFont is Font font)
            DrawTextAt(font, text, new(x, y), size, 1, color ?? Color.White);
        else
            Raylib.DrawText(text, x, y, size, color ?? Color.White);
    }
    static void Wrap(string text, int x, int y, int width, int size)
    {
        string line = "";
        foreach (var word in text.Replace('\r', ' ').Replace('\n', ' ').Split(' '))
        {
            if (MeasureLabel(line + word, size) > width && line.Length > 0) { Label(line, x, y, size); y += size + 5; line = ""; }
            line += word + " ";
        }
        Label(line, x, y, size);
    }
    static readonly HashSet<(int Index, bool Miniature)> reportedMissingInspectionArtwork = [];
    static void ValidatePlacementBank(Archive archive)
    {
        NativePlacementAssets.Validate(System.Text.Encoding.Latin1.GetString(
            archive.Read(NativePlacementAssets.Prefix+"set.txt")),NativePlacementAssets.SetBank());
        NativePlacementAssets.Validate(System.Text.Encoding.Latin1.GetString(
            archive.Read(NativePlacementAssets.Prefix+"summon.txt")),
            [NativePlacementAssets.Rainbow,NativePlacementAssets.Star(false,0),NativePlacementAssets.Star(false,1)]);
        NativePlacementAssets.Validate(System.Text.Encoding.Latin1.GetString(
            archive.Read(NativePlacementAssets.Prefix+"sacrifice.txt")),
            [NativePlacementAssets.TributeGlow,NativePlacementAssets.Aura(false),
             NativePlacementAssets.TributeStar(0),NativePlacementAssets.TributeStar(1)]);
    }

    static void DrawArtwork(Card card, int x, int y, int w, int h, int degrees = 0, Color? tint = null)
    {
        // Native 0041A800 loads independent card/ and mini/ catalogs. Do
        // not downscale a 200x290 texture to 50x72 for the field: the
        // original game ships precomputed 50x72 card miniatures.
        if (TryDrawCardFace(card, x, y, w, h, degrees, tint ?? Color.White)) return;
        bool miniature = NativeCardRaster.IsNativeMiniDestination(w, h);
        string? name = miniature ? graphics.Artwork.MiniFor(card) : graphics.Artwork.For(card);
        if (name is null && DuelArtworkPolicy.AllowInspectionFallback(includeUnused, screen == "duel",
            playableCards.Any(c => c.Index == card.Index)))
        {
            if (reportedMissingInspectionArtwork.Add((card.Index, miniature)))
                Console.Error.WriteLine($"[artwork inspection] Missing original image for ID {card.Id}, index {card.Index}, mini={miniature}");
            Wrap("Missing art: " + card.Name, x + 3, y + 3, w - 6, 14);
            return;
        }
        var texture = graphics.Texture(DuelArtworkPolicy.Require(card, name, miniature));
        // Integer-sized destination avoids a fractional 49.655-pixel wide
        // field card fitted into a 50x72 viewport.
        var (width, height) = NativeCardRaster.Project(
            texture.Width, texture.Height, w, h, degrees);
        Raylib.DrawTexturePro(texture, new Rectangle(0, 0, texture.Width, texture.Height),
            new Rectangle(x + w / 2f, y + h / 2f, width, height),
            new Vector2(width / 2f, height / 2f), degrees, tint ?? Color.White);
    }
    /// <summary>--enhanced: the HD face of the card centred in (x, y, w, h); false keeps the DAT image.</summary>
    static bool TryDrawCardFace(Card card, int x, int y, int w, int h, int degrees, Color tint)
    {
        if (ActiveCardFaces is not { } cardFaces) return false;
        // Same aspect fit as the DAT artwork, for the HD face's 59x86 proportions.
        var (width, height) = NativeCardRaster.Project(CardFaceRenderer.Width, CardFaceRenderer.Height, w, h, degrees);
        return cardFaces.TryDraw(card, new Rectangle(x + w / 2f, y + h / 2f, width, height),
            new Vector2(width / 2f, height / 2f), degrees, tint);
    }
    /// <summary>The right button goes back to the previous menu, as in the original.</summary>
    static void ReturnToMenu()
    {
        PlayDuelSound(DuelSoundCue.Return);
        screen = "menu";
    }
    /// <summary>A button whose sprite carries its own piece of the background, so it is never tinted.</summary>
    static bool SpriteButton(string name, SceneSprite sprite, bool enabled)
    {
        var texture = graphics.Texture(name);
        Raylib.DrawTexture(texture, sprite.X, sprite.Y, Color.White);
        if (enabled) Focusable(new(sprite.X, sprite.Y, texture.Width, texture.Height));
        return enabled && Hit(new Rectangle(sprite.X, sprite.Y, texture.Width, texture.Height)) && PointerPressed(MouseButton.Left);
    }
    /// <summary>A page arrow of list_bg.bmp: the background has both in green, and the sprite is the lit one.</summary>
    static bool PageArrow(string name, SceneSprite sprite, bool enabled)
    {
        var texture = graphics.Texture(name);
        if (enabled) Focusable(new(sprite.X, sprite.Y, texture.Width, texture.Height));
        if (!enabled || !Hit(new Rectangle(sprite.X, sprite.Y, texture.Width, texture.Height))) return false;
        Raylib.DrawTexture(texture, sprite.X, sprite.Y, Color.White);
        return PointerPressed(MouseButton.Left);
    }
    static void SpriteNumber(int value, SceneSprite sprite)
    {
        var texture = graphics.CornerKeyedBitmapTexture(CardListResources.Digits); // its key is red
        int width = texture.Width / 10;
        string digits = value.ToString(System.Globalization.CultureInfo.InvariantCulture);
        // Native 0x00480690 centers the number on its scene position.
        for (int i = 0; i < digits.Length; i++)
            Raylib.DrawTextureRec(texture, new Rectangle((digits[i] - '0') * width, 0, width, texture.Height),
                new Vector2(sprite.X - digits.Length * width / 2 + i * width, sprite.Y - texture.Height / 2), Color.White);
    }
    static int detailScroll;
    static List<string> TextLines(string text, int width, int size)
    {
        List<string> lines = [];
        foreach (var paragraph in text.Replace("\r", "").Split('\n'))
        {
            string line = "";
            foreach (var word in paragraph.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                if (line.Length > 0 && MeasureLabel(line + " " + word, size) > width) { lines.Add(line); line = ""; }
                line = line.Length == 0 ? word : line + " " + word;
            }
            lines.Add(line);
        }
        return lines;
    }
}
