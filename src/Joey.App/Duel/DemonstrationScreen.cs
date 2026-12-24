using Joey.AI;
using Joey.Core;
using Joey.LookAndFeel;
using Raylib_cs;

// The demonstration (scene mode 7): left alone on the title screen, the game plays a duel by itself, the CPU on both sides, with
// "DEMONSTRATION" pulsing in the corner (layerfont A, 00455FF0). Any key or button goes back to the title.
static partial class Game
{
    /// <summary>0048A513: 450 updates on the main menu (its counter goes four by four to 0x708), all of them without a touch.</summary>
    const int DemonstrationCount = 0x708, DemonstrationIdleCount = 0x1C2 * NativeTitleMenu.CountsPerUpdate;

    /// <summary>The CPU on the near side, only in a demonstration; <see cref="cpuOpponent"/> plays the other one.</summary>
    static CpuDuelController? demoPlayer;
    static NativeLayerFontA demonstrationWords = new();
    static int titleTouched;
    static System.Numerics.Vector2 titleMouse;

    /// <summary>The CPU that plays this side, if one does.</summary>
    static CpuDuelController? CpuPlaying(int side) => cpuOpponent?.Player == side ? cpuOpponent : demoPlayer?.Player == side ? demoPlayer : null;

    static bool Touched() => Raylib.GetKeyPressed() != 0 || Raylib.IsMouseButtonPressed(MouseButton.Left) || Raylib.IsMouseButtonPressed(MouseButton.Right);

    static bool DemonstrationDue()
    {
        if (titleMenu.Count < titleTouched || Touched() || mouse != titleMouse) (titleTouched, titleMouse) = (titleMenu.Count, mouse);
        return titleMenu.Now == NativeTitleMenu.Stage.Open && presentation.Style.PlayAnimations && !ConsoleCapturesInput && !Raylib.IsWindowMinimized() &&
            titleMenu.Count >= DemonstrationCount && titleMenu.Count - titleTouched >= DemonstrationIdleCount && duelDeckChooser is not null;
    }

    static void StartDemonstration()
    {
        DuelDeckChooser.Choice near, far;
        var opponent = SeatOpponent(); // the player's choice; the original has Joey only
        try { (near, far) = (duelDeckChooser!.ChooseCpu(Random.Shared, joeyProgress.Stars), duelDeckChooser.ChooseCpu(Random.Shared, joeyProgress.Stars, opponent.Id)); }
        catch (InvalidDataException ex)
        {
            Console.Error.WriteLine("[demonstration] " + ex.Message);
            titleMenu.Open(duel: false);
            return;
        }
        Console.WriteLine($"[demonstration] {near.Source} | {far.Source}");
        (joeyDuelCounts, liveMatch, duelRecorder) = (false, null, null);
        duel = Duel.FromDecks(near.Deck, far.Deck, Random.Shared.Next(), near.FusionDeck, far.FusionDeck);
        duel.ChooseFirstPlayer(Random.Shared.Next(2));
        duel.UseCpuPlayer(0);
        duel.UseCpuPlayer(1);
        cpuOpponent = new(1);
        cpuBlocked = false;
        cpuDelay = TimeSpan.Zero;
        StartDuelPresentation(against: opponent);
        demoPlayer = new(0);
        demonstrationWords = new();
        QueueDuelOpening();
        QueueOpeningDeal();
        message = "";
    }

    static void DrawDemonstration(int updates)
    {
        if (demoPlayer is null) return;
        for (int update = 0; update < updates; update++) demonstrationWords.AdvanceNativeDraw();
        var words = graphics.CornerKeyedBitmapTexture(NativeLayerFontResources.Prefix + "demo_font_e.bmp");
        var at = NativeLayerFontA.Bounds(words.Width, words.Height);
        Raylib.DrawTexture(words, at.X, at.Y, new Color(255, 255, 255, Math.Clamp(demonstrationWords.Intensity(effectCosine), 0, 255)));
        if (Touched() || cpuBlocked) LeaveDuel("menu");
    }
}
