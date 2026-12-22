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
            // An optional choice is declined when no option is worth it (preference <= 0).
            var best = cardChoice.Options.MaxBy(cardChoice.CpuPreference)!;
            // Cannon Soldier shoots the monster it costs nothing to lose first (005AE9C0).
            if (cardChoice.Source.Id == 511 && new NativeCpuSummons(duel, Player).FreeTribute(null) is { Lent: false } free)
                best = cardChoice.Options.FirstOrDefault(option => option.Target.Side == Player && option.Monster?.Slot == free.Slot) ?? best;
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
            var picks = zoneSelection.EligibleCards
                .OrderByDescending(option => ReferenceEquals(option.Card, robbed)).ThenByDescending(option => zoneSelection.CpuPreference?.Invoke(option.Card) ?? 0)
                .ThenBy(option => option.SourceIndex)
                .Take(zoneSelection.CpuSelections ?? zoneSelection.MaxSelections).Select(option => option.SourceIndex).ToArray();
            bool setDefense = zoneSelection.MaySelectFaceDownDefense && picks.Length == 1 &&
                zoneSelection.EligibleCards.First(option => option.SourceIndex == picks[0]).Card is { } pickCard &&
                pickCard.Defense > pickCard.Attack;
            return CpuDecision.Single(new(CpuAction.Selection, new ZoneChoiceIntent(picks, setDefense)));
        }
        if (duel.PendingCardSelection is { } selection)
        {
            var candidate = selection.EligibleCards
                .Where(c => !duel.SelectedBatchIndices.Contains(c.SourceIndex))
                .OrderByDescending(c => selection.Source == CardSelectionSource.Hand && selection.SourceSide == Player
                    ? -CardValue(c.Card) : CardValue(c.Card)).ThenBy(c => c.SourceIndex).FirstOrDefault();
            if (duel.UsesQueuedHandSelection(selection))
            {
                if (candidate is not null || selection.MinSelections == 0)
                    return CpuDecision.Single(new(CpuAction.Selection, new HandSelectionIntent(candidate?.SourceIndex), candidate?.Card));
                return CpuDecision.Wait(CpuStepStatus.Blocked, "Mandatory queued hand selection has no candidate.");
            }
            return CpuDecision.Wait(CpuStepStatus.Blocked, "Unsupported card selection.");
        }
        return null;
    }

    private CpuChoice DecideEndDiscard(Duel duel)
    {
        int discard = Enumerable.Range(0, duel.Hand.Count).OrderBy(i => CardValue(duel.Hand[i])).ThenBy(i => i).First();
        return new(CpuAction.Discard, new EndTurnDiscardIntent(discard));
    }
}
