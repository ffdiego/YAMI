using Joey.Cards;
using Joey.Core;
namespace Joey.AI;

// Pending selections the CPU owns (card choice, Fusion, zone and hand selections) and the end-of-turn discard.
public sealed partial class CpuDuelController
{
    private CpuDecision? DecidePendingChoice(Duel duel)
    {
        if (duel.PendingCardChoice is { } cardChoice)
        {
            if (new NativeCpuPicks(duel, Player).OnField(cardChoice) is { } wanted) return CpuDecision.Single(new(CpuAction.Selection, new CardChoiceIntent(cardChoice.Id, wanted)));
            // An optional choice is declined when no option is worth it (preference <= 0).
            var best = cardChoice.Options.MaxBy(cardChoice.CpuPreference)!;
            CardTarget? pick = cardChoice.MayDecline && cardChoice.CpuPreference(best) <= 0 ? null : best.Target;
            return CpuDecision.Single(new(CpuAction.Selection, new CardChoiceIntent(cardChoice.Id, pick)));
        }
        if (duel.PendingFusionSummon is { } fusion)
        {
            var option = fusion.Options.MaxBy(option => option.Result.Attack)!;
            // Of two copies, the one on the field goes first (demo duel 1797925949 #616).
            var onField = option.Materials.Where(material => material.Zone == FusionMaterialZone.Field && !option.SuggestedMaterials.Contains(material)).ToList();
            FusionMaterial Offered(FusionMaterial material)
            {
                int copy = material.Zone == FusionMaterialZone.Field ? -1 : onField.FindIndex(held => held.Card.Id == material.Card.Id);
                if (copy < 0) return material;
                var taken = onField[copy];
                onField.RemoveAt(copy);
                return taken;
            }
            return CpuDecision.Single(new(CpuAction.Spell, new FusionSummonIntent(option.DeckIndex,
                [.. option.SuggestedMaterials.Select(Offered).Select(material => new FusionMaterialRef(material.Zone, material.Index))],
                PrefersDefense(duel, Player, option.Result))));
        }
        if (duel.PendingCardSelection is { } zoneSelection && duel.UsesZoneChoice(zoneSelection))
        {
            var robbed = zoneSelection.EffectResourceId == NativeCpuWishes.Graverobber ? NativeCpuWishes.GraverobberPick(duel, Player) : null;
            int count = zoneSelection.CpuSelections ?? zoneSelection.MaxSelections;
            var picks = robbed is null && new NativeCpuPicks(duel, Player).FromList(zoneSelection, count) is { } native ? native
                : [.. zoneSelection.EligibleCards.OrderByDescending(option => ReferenceEquals(option.Card, robbed)).ThenByDescending(option => zoneSelection.CpuPreference(option.Card))
                    .ThenBy(option => option.SourceIndex).Take(count).Select(option => option.SourceIndex)];
            bool setDefense = zoneSelection.MaySelectFaceDownDefense && picks.Count == 1 &&
                zoneSelection.EligibleCards.First(option => option.SourceIndex == picks[0]).Card is { } pickCard &&
                pickCard.Defense > pickCard.Attack;
            return CpuDecision.Single(new(CpuAction.Selection, new ZoneChoiceIntent(picks, setDefense)));
        }
        return null;
    }

    private CpuChoice DecideEndDiscard(Duel duel)
    {
        int discard = Math.Max(0, new NativeCpuPicks(duel, Player).EndDiscard()); // the original draws one when he would keep them all
        return new(CpuAction.Discard, new EndTurnDiscardIntent(discard));
    }
}
