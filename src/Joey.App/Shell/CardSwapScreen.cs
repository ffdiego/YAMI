using Joey.Core;
using Joey.LookAndFeel;
using Raylib_cs;

// U2: the CARD SWAP screen between the duels of a Match (j\deck_c\card_koukan), observed under Proton: the three Decks
// without the trunk, a door on the right that says how many cards the Deck or the Side Deck lacks, and BACK to play on.
// It works on the Match's own copy of the Decks: the player's files do not change.
static partial class Game
{
    static readonly DeckEditor swapEditor = new() { Swapping = true };
    static readonly PresentationTickClock swapDoorClock = new();
    static NativeSwapDoor swapDoor = new();
    static int swapSideCards;

    static bool CardSwapOpen => screen == "card-swap";
    /// <summary>Cards the Side Deck has beyond those it started with: the Deck lacks as many.</summary>
    static int SwapDifference => swapEditor.Side.Count - swapSideCards;

    static void OpenCardSwap(LiveMatch live)
    {
        swapEditor.Open("", live.Player.Deck, live.Player.FusionDeck, live.Player.SideDeck);
        swapSideCards = live.Player.SideDeck.Count;
        swapDoor = new(effectCosine);
        swapDoorClock.Reset();
        (deckDialog, deckGrip, deckDragging, deckNoticeUntil) = (null, null, false, 0);
        deckPreview.Jump(deckDetail = null);
        RequestSceneTransition(NativeSceneWipe.StripType);
        screen = "card-swap";
    }

    static void LeaveCardSwap()
    {
        if (deckDialog is not null) { deckDialog = null; return; }
        if (liveMatch is not { } live) { screen = "duel-menu"; return; }
        if (SwapDifference != 0) { deckDialog = new(DeckDialogKind.Uneven); return; }
        PlayDuelSound(DuelSoundCue.Decide);
        live.Player = live.Player with { Deck = [.. swapEditor.Main], FusionDeck = [.. swapEditor.Fusion], SideDeck = [.. swapEditor.Side] };
        StartNextMatchDuel(live);
    }

    static void DrawCardSwap()
    {
        bool input = deckDialog is null && !ConsoleCapturesInput && !SceneTransitionActive;
        Raylib.DrawTexture(graphics.Texture(DeckArt + "kabegami\\kabegami_c.bmp"), 217, 0, Color.White);
        Raylib.DrawTexture(graphics.Texture(DeckArt + "card_koukan\\kabegami_l_e.bmp"), 0, 0, Color.White);
        Raylib.DrawTexture(graphics.Texture(DeckArt + "card_koukan\\kabegami_r.bmp"), 681, 0, Color.White);
        DrawSwapDoor();
        if (DrawDeckZones(input) is { } hovered && !deckDragging && !ReferenceEquals(hovered, deckDetail)) (deckDetail, deckTextScroll) = (hovered, 0);
        DrawDeckCounters();
        DrawDeckDetail(input);
        if (DeckButton("back", 61, 548, input)) LeaveCardSwap();
        if (!CardSwapOpen) return;
        UpdateDeckDrag(input);
        if (Raylib.GetTime() <= deckNoticeUntil) UiMessage(deckNotice, 414, 276);
        if (deckDialog is not null) DrawDeckDialog(deckDialog);
        else if (input && Raylib.IsMouseButtonPressed(MouseButton.Right)) LeaveCardSwap();
    }

    static void DrawSwapDoor()
    {
        int difference = SwapDifference;
        swapDoor.Show(Math.Sign(difference));
        swapDoor.Advance(presentation.Style.PlayAnimations ? swapDoorClock.Advance(TimeSpan.FromSeconds(Raylib.GetFrameTime()), presentation.Style)
            : NativeSwapDoor.SettledUpdates);
        void Door(int direction, Func<int, int> x)
        {
            if (direction == 0) return;
            string name = direction > 0 ? "card_koukan\\r_up.bmp" : "card_koukan\\r_down.bmp";
            DrawKeyed(name, x(graphics.CornerKeyedBitmapTexture(DeckArt + name).Width), NativeSwapDoor.Y);
        }
        Door(swapDoor.Leaving, swapDoor.LeavingX);
        Door(swapDoor.Direction, swapDoor.EnteringX);
        foreach (var (shadow, x, y) in new[] { ("kage1", 746, 313), ("kage2", 688, 318), ("kage3", 688, 480) })
            Raylib.DrawTexture(graphics.Texture($"{DeckArt}card_koukan\\{shadow}.yga"), x, y, Color.White);
        DrawKeyed("card_koukan\\maisuu.bmp", 743, 318);
        if (difference == 0) return;
        string count = Math.Abs(difference).ToString(System.Globalization.CultureInfo.InvariantCulture);
        for (int i = 0; i < count.Length; i++) DrawStrip("font\\font_big.bmp", 10, count[i] - '0', 785 - (count.Length - i) * 9, 339);
    }

    /// <summary>"The Decks have different numbers of cards. Please swap the same number of cards."</summary>
    static void DrawUnevenSwap(bool click)
    {
        const int x = 164, y = 191;
        DrawKeyed("warning\\w_swapdeckerror_e.bmp", x, y);
        DrawKeyed("warning\\ok_l_1.bmp", x + 200, y + 163);
        if (SignButton("warning\\ok_l_1.bmp", "warning\\ok_l_2.bmp", x + 200, y + 163, click)) deckDialog = null;
    }
}
