using YAMI.Core;
using YAMI.LookAndFeel;
using Raylib_cs;

static partial class Game
{
    // V60: Ground Collapse on the board (NativeZoneCollapse): the collapse marks of the blocked Monster Zones and the
    // pointer at each zone as it is blocked (0x08 with 0x10000, whose 15 updates per zone are held by
    // NativeBlockedZoneUpdates).
    static readonly int[,] zoneCollapseCounters = new int[2, 5];
    static (int Side, int Slot)[]? zoneCollapsePointer;
    static int zoneCollapsePointerUpdates;
    static readonly PresentationTickClock zoneCollapsePointerClock = new();

    static void BeginZoneCollapsePointer(BlockZonesCommand blocked)
    {
        zoneCollapsePointer = presentation.Style.PlayAnimations ? blocked.Zones : null;
        zoneCollapsePointerUpdates = 0;
        zoneCollapsePointerClock.Reset();
    }

    static void AdvanceZoneCollapsePointer(TimeSpan elapsed)
    {
        if (zoneCollapsePointer is not { } zones) return;
        zoneCollapsePointerUpdates += zoneCollapsePointerClock.Advance(elapsed, presentation.Style);
        if (!presentation.Style.PlayAnimations || zoneCollapsePointerUpdates >= zones.Length * NativeZoneCollapse.PointerUpdates)
            zoneCollapsePointer = null;
    }

    static void ResetZoneCollapse()
    {
        Array.Clear(zoneCollapseCounters);
        zoneCollapsePointer = null;
        zoneCollapsePointerClock.Reset();
    }

    /// <summary>Drawn with the board, under the cards: the marks, then the pointer.</summary>
    static void DrawZoneCollapse(int updates)
    {
        var blocked = duel.BlockedMonsterZones;
        // The zone Dimensionhole holds keeps its mark through the notice, until the monster starts back.
        (int, int)? awaited = cardEffects.Current?.Kind is ReturnTravel { Return: var back } && !CanPlayCardEffects ? (back.Side, back.Slot) : null;
        for (int side = 0; side < 2; side++)
            for (int slot = 0; slot < 5; slot++)
            {
                // The card holds a zone from its 0x86, after the pointer went through all of them (chainlink-replay 446-449).
                if (!blocked.Contains((side, slot)) && awaited != (side, slot) || zoneCollapsePointer?.Contains((side, slot)) == true) { zoneCollapseCounters[side, slot] = 0; continue; }
                int counter = zoneCollapseCounters[side, slot];
                if (counter == 0) counter = NativeZoneCollapse.MarkCounterStart;
                // Without animations the mark is shown settled.
                if (!presentation.Style.PlayAnimations) counter = NativeZoneCollapse.MarkCounterEnd;
                var center = DuelCardLayout.Center(DuelCardZone.Monster, side == ViewPlayer, slot);
                DrawEffectStamp(NativeZoneCollapse.Frames[NativeZoneCollapse.Frame(counter)], center, 0, 0x10000, 0xFF);
                zoneCollapseCounters[side, slot] = NativeZoneCollapse.Advance(counter, updates);
            }
        if (zoneCollapsePointer is not { } zones) return;
        int index = zoneCollapsePointerUpdates / NativeZoneCollapse.PointerUpdates;
        int step = zoneCollapsePointerUpdates % NativeZoneCollapse.PointerUpdates + 1;
        if (index >= zones.Length || !NativeZoneCollapse.PointerShown(step)) return;
        var (pointedSide, pointedSlot) = zones[index];
        var at = DuelCardLayout.Center(DuelCardZone.Monster, pointedSide == ViewPlayer, pointedSlot);
        DrawEffectStamp(NativeZoneCollapse.OuterMark, at, NativeZoneCollapse.OuterMarkAngle(liveReactionScene), 0x10000, 0xFF);
        DrawEffectStamp(NativeZoneCollapse.InnerMark, at, NativeZoneCollapse.InnerMarkAngle(liveReactionScene), 0x10000, 0xFF);
    }
}
