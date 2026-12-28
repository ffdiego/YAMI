using System.Numerics;
using YAMI.Core;
using YAMI.LookAndFeel;
using Raylib_cs;

static partial class Game
{
    // The top card of a pile in motion (Update 0043C870, Draw 0043C980; filmed in the original on 28/12/2026, Cyber Jar of the chainlink
    // replay). 0x20 turns the Deck's top card over where it lies (mode 8) and it stays face-up until it leaves (Cyber Jar, Morphing Jar #2,
    // Drill Bug, which turns it back). 0xDF brings a card of the Graveyard to its top (mode 5) and 0x08 makes it blink, once for each card
    // picked there (Soul Release, Monster Reborn).
    sealed class DeckTopTurn(int player, Card card, bool turnBack)
    {
        public int Player { get; } = player;
        public Card Card { get; } = card;
        public bool TurnBack { get; } = turnBack;
        public int Updates { get; set; }
        public NativeFieldPoseTransition Motion { get; set; } = new(player == ViewPlayer, false, true, false, false);
    }

    static DeckTopTurn? deckTopTurn;
    static readonly PresentationTickClock deckTopClock = new();

    // The Graveyard's cards picked one after the other: the last one still there lies on top, until another card arrives.
    static readonly List<Card>[] pickedGraveCards = [[], []];
    static readonly HashSet<Card>[] graveAtPick = [new(ReferenceEqualityComparer.Instance), new(ReferenceEqualityComparer.Instance)];

    /// <summary>The 0x75 before the first turn, and the 0xF1 15 between Drill Bug's two.</summary>
    const int DeckTopTurnDelay = 1, DeckTopTurnBackAt = 9 + 16;
    /// <summary>0x70 takes the card from its pile only when it appears in its zone: 14 or 15 updates in both films.</summary>
    const int PileCardHeldUpdates = 15;

    static void BeginDeckTopTurn(int side, Card card, bool turnBack)
    {
        deckTopTurn = new(side, card, turnBack);
        deckTopClock.Reset();
    }

    static void AdvanceDeckTopTurn(TimeSpan elapsed)
    {
        if (deckTopTurn is not { } turn) return;
        if (!presentation.Style.PlayAnimations) { deckTopTurn = null; return; }
        for (int updates = deckTopClock.Advance(elapsed, presentation.Style); updates > 0; updates--)
        {
            turn.Updates++;
            if (turn.TurnBack && turn.Updates == DeckTopTurnBackAt)
            {
                turn.Motion = new(turn.Player == ViewPlayer, false, false, false, true);
                PlayDuelSound(DuelSoundCue.CardOpen);
            }
            else if (turn.Motion.Active && (turn.TurnBack || turn.Updates > DeckTopTurnDelay)) turn.Motion.Advance();
        }
        if (turn.TurnBack && turn.Updates > DeckTopTurnBackAt && !turn.Motion.Active) deckTopTurn = null;
    }

    static void ResetPileTops()
    {
        deckTopTurn = null;
        deckTopClock.Reset();
        foreach (var picked in pickedGraveCards) picked.Clear();
    }

    /// <summary>The card is being summoned and its zone does not show it yet: it is still on its pile.</summary>
    static bool HeldOnPile(Card card) => cardEffects.Pending.FirstOrDefault(step => step.Kind is SpecialSummonPlacement) is { Kind: SpecialSummonPlacement summon } step &&
        ReferenceEquals(summon.Summon.Card, card) && !(ReferenceEquals(cardEffects.Current?.Kind, step.Kind) && cardEffects.ElapsedUpdates >= PileCardHeldUpdates);

    static bool IsTurnedDeckCard(Card card) => ReferenceEquals(deckTopTurn?.Card, card);

    static DeckTopTurn? TurnedDeckTop(int player, out bool held)
    {
        held = false;
        if (deckTopTurn is not { } turn || turn.Player != player) return null;
        held = HeldOnPile(turn.Card);
        return held || duel.DeckCount(player) > 0 && ReferenceEquals(duel.DeckSnapshot(player)[0], turn.Card) ? turn : null;
    }

    static void DrawTurnedDeckTop(DeckTopTurn turn, CardBounds top, bool near)
    {
        var motion = turn.Motion.Ahead(UpdateFraction(deckTopClock));
        var center = new Vector2(top.X + top.Width / 2f, top.Y + top.Height / 2f);
        if (motion.TurnsOver && TryDrawTurningCard(turn.Card, center, top.Width, top.Height, 1 - motion.Face / 256f, motion.EndDegrees.FaceUp, motion.EndDegrees.FaceDown)) return;
        float width = top.Width * motion.WidthScale;
        DrawTableCard(motion.ShowsBack ? null : turn.Card, new(center.X, center.Y, width, top.Height), new(width / 2f, top.Height / 2f), near ? 0 : 180, Color.White);
    }

    /// <summary>The card on top of a Graveyard as it is shown: the last one picked there, or the last that arrived.</summary>
    static Card? ShownGraveTop(int player, int count)
    {
        var graveyard = duel.Graveyard(player);
        var picked = pickedGraveCards[player];
        if (picked.Count > 0 && graveyard.Count > 0 && !graveAtPick[player].Contains(graveyard[^1])) picked.Clear();
        for (int i = picked.Count - 1; i >= 0; i--)
            if (HeldOnPile(picked[i]) || graveyard.Any(card => ReferenceEquals(card, picked[i]))) return picked[i];
        return count > 0 && count <= graveyard.Count ? graveyard[count - 1] : null;
    }

    static void QueueGraveyardPick(CardTarget target)
    {
        if (!presentation.Style.PlayAnimations || duel.CardOfOccurrence(target.Occurrence) is not { } card) return;
        int side = target.Side;
        var under = ShownGraveTop(side, VisibleGraveCount(side));
        graveAtPick[side].Clear();
        graveAtPick[side].UnionWith(duel.Graveyard(side));
        pickedGraveCards[side].RemoveAll(earlier => ReferenceEquals(earlier, card));
        pickedGraveCards[side].Add(card);
        var pick = new GraveyardPick(side, card, ReferenceEquals(under, card) ? null : under);
        QueueCardEffect(pick, pick.Updates);
    }

    /// <summary>0043CD9A: the card comes out to the side of the pile, under its top card, and goes back in over it.</summary>
    static bool DrawGraveyardPick(int player, CardBounds top, bool near)
    {
        if (cardEffects.Pending.FirstOrDefault(step => step.Kind is GraveyardPick) is not { Kind: GraveyardPick pick } || pick.Side != player) return false;
        bool playing = CanPlayCardEffects && ReferenceEquals(cardEffects.Current?.Kind, pick);
        int elapsed = playing ? cardEffects.ElapsedUpdates : 0, degrees = near ? 0 : 180;
        if (pick.Under is { } under && elapsed < NativePileTop.Updates)
        {
            var (x, y) = NativePileTop.Offset(new(top.X + top.Width / 2, top.Y + top.Height / 2), elapsed + (playing ? UpdateFraction(cardEffectClock) : 0));
            if (NativePileTop.Over(elapsed)) DrawArtwork(under, top.X, top.Y, top.Width, top.Height, degrees: degrees);
            DrawTableCard(pick.Card, new(top.X + x + top.Width / 2f, top.Y + y + top.Height / 2f, top.Width, top.Height), new(top.Width / 2f, top.Height / 2f), degrees, Color.White);
            if (!NativePileTop.Over(elapsed)) DrawArtwork(under, top.X, top.Y, top.Width, top.Height, degrees: degrees);
            return true;
        }
        DrawArtwork(pick.Card, top.X, top.Y, top.Width, top.Height, degrees: degrees);
        if (!playing || !NativeFieldPointer.Lit(elapsed - pick.Updates + GraveyardPick.BlinkUpdates)) return true;
        Raylib.BeginBlendMode(BlendMode.Additive);
        DrawTableCard(pick.Card, new(top.X + top.Width / 2f, top.Y + top.Height / 2f, top.Width, top.Height), new(top.Width / 2f, top.Height / 2f), degrees,
            new Color(255, 255, 255, NativeFieldPointer.Intensity));
        Raylib.EndBlendMode();
        DrawFieldSelectionFrame(new CardRenderGeometry(top, degrees, false, null), near);
        return true;
    }
}
