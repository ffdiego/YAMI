using YAMI.Core;
using YAMI.LookAndFeel;
using Raylib_cs;

static partial class Game
{
    // V59: the picked field card blinks (0x08, mode 1 of its card object; NativeFieldPointer). The 17 updates are held
    // by NativeFieldPickUpdates; this only draws the blink.
    sealed class FieldPointerVisual(int player, DuelZone zone, int slot)
    {
        public int Player { get; } = player;
        public DuelZone Zone { get; } = zone;
        public int Slot { get; } = slot;
        public int Updates { get; set; }
    }

    static FieldPointerVisual? fieldPointer;
    static readonly PresentationTickClock fieldPointerClock = new();

    static void BeginFieldPointer(CardTarget target)
    {
        fieldPointer = null;
        if (!presentation.Style.PlayAnimations) return;
        int slots = target.Zone == DuelZone.FieldSpell ? 1 : 5;
        for (int slot = 0; slot < slots; slot++)
            if (duel.TryCaptureCardTarget(target.Side, target.Zone, slot, out var at) && at == target)
            {
                fieldPointer = new(target.Side, target.Zone, slot);
                fieldPointerClock.Reset();
                return;
            }
    }

    static void AdvanceFieldPointer(TimeSpan elapsed)
    {
        if (fieldPointer is not { } pointer) return;
        if (!presentation.Style.PlayAnimations) { fieldPointer = null; return; }
        pointer.Updates += fieldPointerClock.Advance(elapsed, presentation.Style);
        if (!NativeFieldPointer.Active(pointer.Updates)) fieldPointer = null;
    }

    static void ResetFieldPointer()
    {
        fieldPointer = null;
        fieldPointerClock.Reset();
    }

    /// <summary>The lit half of the blink: the card added over itself at 0x40, then the selection frame.</summary>
    static void DrawFieldPointer()
    {
        if (fieldPointer is not { } pointer || !NativeFieldPointer.Lit(pointer.Updates)) return;
        int player = pointer.Player, slot = pointer.Slot;
        bool own = player == ViewPlayer;
        (Card? card, CardRenderGeometry geometry) = pointer.Zone switch
        {
            DuelZone.Monster => (duel.Monsters[player, slot], DuelCardLayout.OnBoard(DuelCardZone.Monster, own, slot,
                duel.DefensePosition[player, slot], duel.MonsterFaceDown[player, slot])),
            DuelZone.SpellTrap => (duel.Spells[player, slot], DuelCardLayout.OnBoard(DuelCardZone.Spell, own, slot,
                false, duel.SpellFaceDown[player, slot])),
            _ => (duel.FieldSpells[player], DuelCardLayout.OnBoard(DuelCardZone.Field, own, 0, false,
                duel.FieldSpellFaceDown[player])),
        };
        if (card is null) return;
        Raylib.BeginBlendMode(BlendMode.Additive);
        DrawDuelCard(card, geometry, new Color(255, 255, 255, NativeFieldPointer.Intensity));
        Raylib.EndBlendMode();
        DrawFieldSelectionFrame(geometry, own);
    }
}
