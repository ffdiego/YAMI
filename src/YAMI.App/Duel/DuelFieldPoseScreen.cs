using System.Numerics;
using YAMI.Core;
using YAMI.LookAndFeel;
using Raylib_cs;

static partial class Game
{
    // Seated monster turning over or rotating in place (native opcode 0x80 -> 0040CD70 mode 2
    // -> 0040CFA0: card_open.wav, then 004189D0 retargets the field object).
    sealed record FieldPoseTransition(Card Card, NativeFieldPoseTransition Motion);

    static readonly FieldPoseTransition?[,] fieldPoseTransitions = new FieldPoseTransition?[2, 5];
    static readonly PresentationTickClock fieldPoseClock = new();
    const int NativeShowWaitUpdates = 0xF; // 005B9170(0xF1, 0xF) -> 0040BA20
    // Native 0x7F (Flip Summon and manual position change, 00407C70) and 0x80 (an effect turning a monster face-up): the 8-update turn plus the handler passes; every
    // sample without a voice 12 (jam BMbYGj and chainlink oWe014). Set while such a command runs.
    const int NativePositionCommandUpdates = 12;
    static bool positionCommandRunning;
    // The attacked monster turned up between the sword and the result: 0x80, then 0x75 (1 update, the card in the detail panel).
    static bool battleRevealRunning;
    static int fieldShowHold;

    static bool FieldPoseBusy
    {
        get
        {
            if (fieldShowHold > 0) return true;
            foreach (var transition in fieldPoseTransitions)
                if (transition is { Motion.Active: true }) return true;
            return false;
        }
    }

    static void ResetFieldPoses()
    {
        Array.Clear(fieldPoseTransitions);
        fieldShowHold = 0;
        fieldPoseClock.Reset();
    }

    static void BeginFieldPoseTransition(DuelMonsterPositionChange change)
    {
        if (!presentation.Style.PlayAnimations || change.Player is < 0 or > 1 || change.Zone is < 0 or >= 5) return;
        // The battle scene turns this one over.
        if (sceneHiddenTarget is { } hidden && (hidden.Player, hidden.Zone) == (change.Player, change.Zone)) return;
        if (!FieldPoseBusy) fieldPoseClock.Reset();
        fieldPoseTransitions[change.Player, change.Zone] = new(change.Card, new(change.Player == ViewPlayer,
            change.WasInDefense, change.WasFaceDown, change.IsInDefense, change.IsFaceDown));
        PlayDuelSound(DuelSoundCue.CardOpen);
        if (positionCommandRunning) fieldShowHold = Math.Max(fieldShowHold, NativePositionCommandUpdates + (battleRevealRunning ? 1 : 0));
        if (battleRevealRunning) ShowPlayedCardDetail(change.Card);
    }

    /// <summary>The attacked monster turns up on the table after all: there will be no scene, or not yet.</summary>
    static void TurnUpHiddenDefender()
    {
        if (sceneHiddenTarget is not { } hidden) return;
        sceneHiddenTarget = null;
        BeginFieldPoseTransition(new(hidden.Player, hidden.Zone, hidden.Card, WasFaceDown: true, WasInDefense: hidden.Defense, IsFaceDown: false, IsInDefense: hidden.Defense));
    }

    static void BeginFieldShowHold()
    {
        if (!presentation.Style.PlayAnimations) return;
        if (!FieldPoseBusy) fieldPoseClock.Reset();
        fieldShowHold = NativeShowWaitUpdates;
    }

    static void AdvanceFieldPoses(TimeSpan elapsed)
    {
        if (!FieldPoseBusy) return;
        if (!presentation.Style.PlayAnimations)
        {
            ResetFieldPoses();
            return;
        }
        // The Flip Summon voice (0xE6) comes before the flip (0x7F): the monster stays face-down until it ends.
        if (flipSummonReactionPending && liveReaction is not null) { fieldPoseClock.Reset(); return; }
        int updates = fieldPoseClock.Advance(elapsed, presentation.Style);
        fieldShowHold = Math.Max(0, fieldShowHold - updates);
        foreach (var transition in fieldPoseTransitions)
            for (int i = 0; i < updates && transition is { Motion.Active: true }; i++)
                transition.Motion.Advance();
    }

    /// <summary>Draws the seated monster mid-transition; false when it is at rest.</summary>
    static bool TryDrawFieldPoseTransition(int player, int zone, Card monster)
    {
        if (fieldPoseTransitions[player, zone] is not { Motion.Active: true } transition ||
            !ReferenceEquals(transition.Card, monster)) return false;
        // Held by the Flip Summon voice (AdvanceFieldPoses): nothing to interpolate then.
        var motion = transition.Motion.Ahead(UpdateFraction(
            flipSummonReactionPending && liveReaction is not null ? null : fieldPoseClock));
        var center = DuelCardLayout.Center(DuelCardZone.Monster, player == ViewPlayer, zone);
        if (motion.TurnsOver && TryDrawTurningCard(monster, new(center.X, center.Y), DuelCardLayout.MiniWidth, DuelCardLayout.MiniHeight,
                1 - motion.Face / 256f, motion.EndDegrees.FaceUp, motion.EndDegrees.FaceDown)) return true;
        float width = DuelCardLayout.MiniWidth * motion.WidthScale, height = DuelCardLayout.MiniHeight;
        DrawTableCard(motion.ShowsBack ? null : monster, new(center.X, center.Y, width, height), new(width / 2f, height / 2f), motion.Degrees, Color.White);
        return true;
    }
}
