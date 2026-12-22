using System.Numerics;
using Joey.Core;
using Joey.LookAndFeel;
using Raylib_cs;

static partial class Game
{
    // Bait Doll's look at a Set card: 0x80 (0040CD70, card_open.wav and the 8-update turn of the card object, as for a
    // monster), 0x75 + 0xF1 15, then, when the card stays Set, a second 0x80 turning it face-down again. The Core does not
    // change the card's face; this draws the card turning in its Spell & Trap zone.
    sealed class SetCardRevealVisual(int player, int slot, Card card, bool turnBack)
    {
        public int Player { get; } = player;
        public int Slot { get; } = slot;
        public Card Card { get; } = card;
        public bool TurnBack { get; } = turnBack;
        public int Updates { get; set; }
        public NativeFieldPoseTransition Motion { get; set; } = null!;
    }

    /// <summary>Updates from the first 0x80 to the second: 0x80 (12) + 1 + 0xF1 15 + 1.</summary>
    const int SetCardTurnBackAt = NativePositionCommandUpdates + 1 + NativeShowWaitUpdates + 1;

    static SetCardRevealVisual? setCardReveal;
    static readonly PresentationTickClock setCardRevealClock = new();

    static void BeginSetCardTurn(RevealSetCardCommand reveal, Card card)
    {
        setCardReveal = null;
        if (reveal.Target.Zone != DuelZone.SpellTrap) return;
        for (int slot = 0; slot < 5; slot++)
            if (duel.TryCaptureCardTarget(reveal.Target.Side, DuelZone.SpellTrap, slot, out var at) && at == reveal.Target)
            {
                bool near = reveal.Target.Side == ViewPlayer;
                setCardReveal = new(reveal.Target.Side, slot, card, reveal.TurnBack)
                    { Motion = new(near, false, true, false, false) };
                setCardRevealClock.Reset();
                return;
            }
    }

    static void AdvanceSetCardReveal(TimeSpan elapsed)
    {
        if (setCardReveal is not { } reveal) return;
        if (!presentation.Style.PlayAnimations || !ReferenceEquals(duel.Spells[reveal.Player, reveal.Slot], reveal.Card))
        {
            setCardReveal = null;
            return;
        }
        int updates = setCardRevealClock.Advance(elapsed, presentation.Style);
        for (int i = 0; i < updates; i++)
        {
            reveal.Updates++;
            if (reveal.TurnBack && reveal.Updates == SetCardTurnBackAt)
            {
                reveal.Motion = new(reveal.Player == ViewPlayer, false, false, false, true);
                PlayDuelSound(DuelSoundCue.CardOpen);
            }
            else if (reveal.Motion.Active) reveal.Motion.Advance();
        }
        // A Trap stays face-up until it is destroyed; a card turned back again is at rest.
        if (reveal.TurnBack && reveal.Updates > SetCardTurnBackAt && !reveal.Motion.Active) setCardReveal = null;
    }

    static void ResetSetCardReveal()
    {
        setCardReveal = null;
        setCardRevealClock.Reset();
    }

    /// <summary>Draws the Set card turning or held face-up; false when it is not being looked at.</summary>
    static bool TryDrawSetCardReveal(int player, int slot, Card card)
    {
        if (setCardReveal is not { } reveal || reveal.Player != player || reveal.Slot != slot ||
            !ReferenceEquals(reveal.Card, card)) return false;
        var motion = reveal.Motion.Ahead(UpdateFraction(setCardRevealClock));
        string? resource = motion.ShowsBack ? DatGraphics.MiniCardBack : graphics.Artwork.MiniFor(card);
        if (resource is null) return false;
        var center = DuelCardLayout.Center(DuelCardZone.Spell, player == ViewPlayer, slot);
        if (motion.TurnsOver && TryDrawTurningCard(card, new(center.X, center.Y), DuelCardLayout.MiniWidth, DuelCardLayout.MiniHeight,
                1 - motion.Face / 256f, motion.EndDegrees.FaceUp, motion.EndDegrees.FaceDown)) return true;
        var texture = graphics.Texture(resource);
        float width = DuelCardLayout.MiniWidth * motion.WidthScale, height = DuelCardLayout.MiniHeight;
        Raylib.DrawTexturePro(texture, new Rectangle(0, 0, texture.Width, texture.Height),
            new Rectangle(center.X, center.Y, width, height), new Vector2(width / 2f, height / 2f),
            motion.Degrees, Color.White);
        return true;
    }
}
