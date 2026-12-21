namespace Joey.Core;

public sealed partial class Duel
{
    /// <summary>The cost of the inherent summon is taken from the summoner's own field this turn (Spirit Elimination:
    /// 005AB640 and 0059DF40 case 0x32/0x37 read 005709D0(side, 0x60F)): no free zone is needed, the costs are own
    /// monsters of the same type/attribute test, clicked and removed from play one by one.</summary>
    public bool GraveyardBanishSummonFromField(int side) => side is 0 or 1 && BanishesFieldInsteadOfGraveyard(side);

    public IReadOnlyList<QueuedGraveyardCandidate> QueuedGraveyardBanishSummonCandidates(CardTarget source)
    {
        bool field = GraveyardBanishSummonFromField(source.Side);
        if (ActionsBlocked || Phase != DuelPhase.Main || source.Side != ActivePlayer ||
            source.Zone != DuelZone.Hand || !TryResolveCardTarget(source,out _,out var card) ||
            GraveyardBanishSummonRules.QueuedRequiredCount(card) == 0 || !field && FirstFreeMonsterZone() < 0)
            return [];
        var options = new List<QueuedGraveyardCandidate>();
        if (field)
        {
            for (int slot = 0; slot < 5; slot++)
                if (Monsters[source.Side, slot] is Card monster &&
                    GraveyardBanishSummonRules.QueuedIsEligible(card, monster) &&
                    TryCaptureCardTarget(source.Side, DuelZone.Monster, slot, out var target))
                    options.Add(new(target, slot, monster));
        }
        else
            for (int i = 0; i < graves[source.Side].Count; i++)
            {
                Card candidate = graves[source.Side][i];
                if (GraveyardBanishSummonRules.QueuedIsEligible(card,candidate) &&
                    TryCaptureCardTarget(source.Side,DuelZone.Graveyard,i,out var target))
                    options.Add(new(target,i,candidate));
            }
        return options.Count >= GraveyardBanishSummonRules.QueuedRequiredCount(card)
            ? options.AsReadOnly() : [];
    }

    /// <summary>The zone the inherent summon takes once <paramref name="cost"/> is paid: the first zone free then
    /// (a zone a field cost leaves counts), or -1.</summary>
    public int GraveyardBanishSummonSlot(int side, IReadOnlyList<CardTarget> cost)
    {
        for (int slot = 0; slot < 5; slot++)
            if (!ZoneBlocked(side, slot) && (Monsters[side, slot] is null || cost.Any(target =>
                    target.Zone == DuelZone.Monster && TryResolveCardTarget(target, out int at, out _) && at == slot)))
                return slot;
        return -1;
    }

    public bool TryQueueGraveyardBanishSummon(CardTarget source, int slot, IReadOnlyList<CardTarget> cost,
        bool defense, out string message, ActionOrigin origin = ActionOrigin.Player)
    {
        message = "Choose a supported inherent summon, exact eligible cost and free monster slot.";
        if (primitiveActionQueue is not { IsBusy:false } queue || ActionsBlocked || cost is null ||
            !TryPlanGraveyardBanishSummon(source,slot,cost)) return false;
        queue.Enqueue(new PrepareGraveyardBanishSummonCommand(source.Side,source,slot,defense,
            cost[0],cost.Count>1?cost[1]:null,cost.Count>2?cost[2]:null),origin);
        message = "Inherent Special Summon admitted.";
        return true;
    }

    private bool TryPlanGraveyardBanishSummon(CardTarget source,int slot,IReadOnlyList<CardTarget> cost)
    {
        if (LegacyActionsBlocked || PendingEndDiscards != 0 || Phase != DuelPhase.Main ||
            source.Side != ActivePlayer || source.Zone != DuelZone.Hand ||
            slot is < 0 or >= 5 || ZoneBlocked(source.Side,slot) ||
            !TryResolveCardTarget(source,out _,out var card)) return false;
        bool field = GraveyardBanishSummonFromField(source.Side);
        var costZone = field ? DuelZone.Monster : DuelZone.Graveyard;
        int required = GraveyardBanishSummonRules.QueuedRequiredCount(card);
        if (required == 0 || cost.Count != required || cost.Distinct().Count() != required ||
            !cost.All(t => t.Side == source.Side && t.Zone == costZone &&
                TryResolveCardTarget(t,out _,out var candidate) &&
                GraveyardBanishSummonRules.QueuedIsEligible(card,candidate))) return false;
        return Monsters[source.Side,slot] is null || field && cost.Any(t =>
            TryResolveCardTarget(t, out int at, out _) && at == slot);
    }
}
