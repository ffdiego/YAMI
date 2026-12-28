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

    // The free zone under the pointer while a human picks the zones to close (00596D70 → 00449780, every frame).
    static (int Side, int Slot)? pointedFreeZone;
    // The decision whose text (type-0 window, OK) the human closed.
    static long acknowledgedZonePrompt = -1;

    /// <summary>00596D70 states 1 and 3: a click on a free Monster Zone of either side takes it.</summary>
    static void ReadMonsterZoneChoice(PendingEffectDecision request)
    {
        long id = request.Id;
        if (request.Text is { } text && acknowledgedZonePrompt != id && LoadDialogResources())
        {
            ShowPromptDialog(("zone-prompt", id), text, () => queuedDuel?.PendingDecision?.Id == id, () => acknowledgedZonePrompt = id);
            return;
        }
        if (yesNoDialog is not null || ConsoleCapturesInput) return;
        for (int side = 0; side < 2; side++)
            for (int slot = 0; slot < 5; slot++)
            {
                if ((request.AttributeMask >> side * 5 + slot & 1) == 0 || !Hit(ZoneBounds(side, slot, spell: false))) continue;
                pointedFreeZone = (side, slot);
                if (PointerPressed(MouseButton.Left)) duel.Submit(new DecisionIntent(id, EffectDecisionAnswer.Accept, Option: side * 5 + slot), out message);
                return;
            }
    }

    static void DrawZonePointer((int Side, int Slot) zone)
    {
        var at = DuelCardLayout.Center(DuelCardZone.Monster, zone.Side == ViewPlayer, zone.Slot);
        DrawEffectStamp(NativeZoneCollapse.OuterMark, at, NativeZoneCollapse.OuterMarkAngle(liveReactionScene), 0x10000, 0xFF);
        DrawEffectStamp(NativeZoneCollapse.InnerMark, at, NativeZoneCollapse.InnerMarkAngle(liveReactionScene), 0x10000, 0xFF);
    }

    static void ResetZoneCollapse()
    {
        pointedFreeZone = null;
        acknowledgedZonePrompt = -1;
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
        if (pointedFreeZone is { } pointed)
        {
            pointedFreeZone = null; // read again each frame
            DrawZonePointer(pointed);
        }
        if (zoneCollapsePointer is not { } zones) return;
        int index = zoneCollapsePointerUpdates / NativeZoneCollapse.PointerUpdates;
        int step = zoneCollapsePointerUpdates % NativeZoneCollapse.PointerUpdates + 1;
        if (index >= zones.Length || !NativeZoneCollapse.PointerShown(step)) return;
        DrawZonePointer(zones[index]);
    }
}
