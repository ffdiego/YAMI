using Joey.Cards;

namespace Joey.Core;

/// <summary>The chooser's picks for a card-effect selection from a Deck or Graveyard.</summary>
public sealed record ResolveZoneChoiceCommand(int Side, IReadOnlyList<CardTarget> Targets, bool FaceDownDefense = false)
    : DuelCommand(Side)
{
    /// <summary>Picks from the game's card list (<see cref="CardZone.Catalog"/>), by list index; no occurrence.</summary>
    public IReadOnlyList<int> CatalogIndices { get; init; } = [];
}

public sealed partial class Duel
{
    // Where the paused effect resumes once the Deck/Graveyard selection is answered.
    private (Card Source, ChooseFromZone Step, IEnumerator<EffectStep> Steps, Func<ActionContinuationStep>? After)? zoneChoiceResume;

    private static DuelZone ToDuelZone(CardZone zone) => zone switch
    {
        CardZone.Graveyard => DuelZone.Graveyard,
        CardZone.Deck => DuelZone.Deck,
        CardZone.Hand => DuelZone.Hand,
        CardZone.Banished => DuelZone.Banished,
        CardZone.FusionDeck => DuelZone.FusionDeck,
        _ => throw new NotSupportedException($"Choosing from {zone} is not supported yet."),
    };

    private IReadOnlyList<Card> ZoneCards(int side, CardZone zone) =>
        zone switch { CardZone.Graveyard => graves[side], CardZone.Hand => hands[side], CardZone.Banished => banished[side], CardZone.FusionDeck => fusionDecks[side], CardZone.Catalog => Catalog.Listed, _ => decks[side].ToArray() };

    /// <summary>A selection opened by a card class; its answer resumes that card's effect.</summary>
    public bool UsesZoneChoice(PendingCardSelection request) =>
        ReferenceEquals(PendingCardSelection, request) && request.Destination == CardSelectionDestination.Effect;

    /// <summary>Monsters that only a Special Summon brings out and that came out once. 00568BD0 reads bit 14 of the card's record, set by
    /// 00573C30 on such a summon; that it stays with the card when it leaves the Graveyard is inferred.</summary>
    private readonly HashSet<Card> properlySummoned = new(ReferenceEqualityComparer.Instance);

    /// <summary>What an effect sees of the card where it is: in a Graveyard, a monster that must be Special Summoned its own way first
    /// cannot be revived before that (00599E00).</summary>
    private CardInfo InfoInPlace(Card card)
    {
        var info = CardEffects.Info(card);
        return info.RequiresSpecialSummon && !properlySummoned.Contains(card) && graves.Any(pile => pile.Any(held => ReferenceEquals(held, card)))
            ? info with { CanBeSpecialSummoned = false } : info;
    }

    // Opens the shared selection window, or returns null when the step resolves without asking.
    private bool ZoneChoiceAllows(ChooseFromZone choose, Card source, Card card) =>
        !(choose.ExcludeSource && ReferenceEquals(card, source)) &&
        !(choose.OnlyDestroyedInBattleThisTurn && !DestroyedInBattleThisTurn(card)) &&
        !(choose.OnlySentByOpponentEffectThisTurn && !SentByOpponentEffectThisTurn(card)) &&
        !(choose.OnlySentAsFusionMaterial && !SentAsFusionMaterial(card)) && choose.Filter(InfoInPlace(card));

    private ActionContinuationStep? OpenZoneChoice(Card source, ChooseFromZone choose, IEnumerator<EffectStep> steps,
        Func<ActionContinuationStep>? after)
    {
        CardSelectionCandidate[] options;
        if (choose.BothSides)
        {
            // One list: the chooser's side first, then the other; SourceIndex counts through both.
            var own = ZoneCards(choose.Side, choose.Zone);
            var other = ZoneCards(1 - choose.Side, choose.Zone);
            options = own.Select((card, index) => new CardSelectionCandidate(index, card) { Side = choose.Side, ZoneIndex = index })
                .Concat(other.Select((card, index) => new CardSelectionCandidate(own.Count + index, card)
                    { Side = 1 - choose.Side, ZoneIndex = index }))
                .Where(option => ZoneChoiceAllows(choose, source, option.Card)).ToArray();
        }
        else if (choose.AlsoFromDeck && choose.Zone == CardZone.Hand)
        {
            var hand = ZoneCards(choose.Side, CardZone.Hand);
            var deck = ZoneCards(choose.Side, CardZone.Deck);
            options = hand.Select((card, index) => new CardSelectionCandidate(index, card)
                    { Side = choose.Side, ZoneIndex = index, Zone = DuelZone.Hand })
                .Concat(deck.Select((card, index) => new CardSelectionCandidate(hand.Count + index, card)
                    { Side = choose.Side, ZoneIndex = index, Zone = DuelZone.Deck }))
                .Where(option => ZoneChoiceAllows(choose, source, option.Card)).ToArray();
        }
        else
            options = ZoneCards(choose.Side, choose.Zone).Select((card, index) => new CardSelectionCandidate(index, card))
                .Where(option => ZoneChoiceAllows(choose, source, option.Card)).ToArray();
        if (choose.FromTopOfDeck is int top && choose.Zone == CardZone.Deck)
            options = options.Where(option => option.SourceIndex < top).ToArray();
        if (choose.Among is { } among)
        {
            // Earlier picks, by occurrence: copies of the same card elsewhere in the zone are not offered.
            var picked = among.Select(card => CaptureZoneCard(card, out var at) && TryResolveCardTarget(at, out _, out var found) ? found : null)
                .OfType<Card>().ToHashSet(ReferenceEqualityComparer.Instance);
            options = options.Where(option => picked.Contains(option.Card)).ToArray();
        }
        if (options.Length < Math.Max(1, choose.Min))
        {
            choose.Chosen = [];
            return null;
        }
        PendingCardSelection = new(choose.Chooser,
            choose.AlsoFromDeck && choose.Zone == CardZone.Hand ? CardSelectionSource.Deck : choose.Zone switch
            {
                CardZone.Graveyard => CardSelectionSource.Graveyard,
                CardZone.Hand => CardSelectionSource.Hand,
                CardZone.Banished => CardSelectionSource.Banished,
                CardZone.FusionDeck => CardSelectionSource.FusionDeck,
                _ => CardSelectionSource.Deck,
            },
            CardSelectionDestination.Effect, CardSelectionFilter.CardEffect, options,
            choose.Min, Math.Min(choose.Max, options.Length), source.Id,
            HandSourceSide: choose.Side, MaySelectFaceDownDefense: choose.OffersFaceDownDefense,
            Predicate: card => ZoneChoiceAllows(choose, source, card),
            CpuPreference: card => choose.CpuPreference(InfoInPlace(card)))
            {
                Discards = choose.Discards && choose.Zone == CardZone.Hand, Prompt = choose.Prompt,
                HandAndDeck = choose.AlsoFromDeck && choose.Zone == CardZone.Hand,
                CpuSelections = choose.CpuCount
            };
        zoneChoiceResume = (source, choose, steps, after);
        return new([]);
    }

    /// <summary>Answer a card-effect selection with source indices from its eligible cards.</summary>
    public bool TrySubmitZoneChoice(PendingCardSelection request, IReadOnlyList<int> sourceIndices, out string message,
        ActionOrigin origin = ActionOrigin.Player, bool faceDownDefense = false)
    {
        message = "Choose the required number of distinct listed cards.";
        if (!UsesZoneChoice(request) || primitiveActionQueue is not { IsBusy: false } queue ||
            sourceIndices.Count < request.MinSelections || sourceIndices.Count > request.MaxSelections ||
            sourceIndices.Distinct().Count() != sourceIndices.Count ||
            zoneChoiceResume is not { } resume)
            return false;
        var targets = new List<CardTarget>();
        if (resume.Step.Zone == CardZone.Catalog)
        {
            if (sourceIndices.Any(index => request.EligibleCards.All(option => option.SourceIndex != index))) return false;
            admittingCardChoice = true;
            try { queue.Enqueue(new ResolveZoneChoiceCommand(request.Owner, []) { CatalogIndices = [.. sourceIndices] }, origin); }
            finally { admittingCardChoice = false; }
            message = "Selection admitted.";
            return true;
        }
        foreach (int index in sourceIndices)
        {
            if (request.EligibleCards.FirstOrDefault(option => option.SourceIndex == index) is not { } option ||
                !TryCaptureCardTarget(option.Side ?? resume.Step.Side, option.Zone ?? ToDuelZone(resume.Step.Zone),
                    option.ZoneIndex ?? index, out var target))
                return false;
            targets.Add(target);
        }
        admittingCardChoice = true;
        try { queue.Enqueue(new ResolveZoneChoiceCommand(request.Owner, targets,
            faceDownDefense && request.MaySelectFaceDownDefense), origin); }
        finally { admittingCardChoice = false; }
        message = "Selection admitted.";
        return true;
    }

    private CommandResult ResolveZoneChoice(ResolveZoneChoiceCommand command, IActionCommandSink followups)
    {
        if (PendingCardSelection is not { Destination: CardSelectionDestination.Effect } || zoneChoiceResume is not { } resume)
            return new(CommandOutcome.Rejected, "No matching card-effect selection.");
        var chosen = new List<ZoneCard>();
        var listed = Catalog.Listed;
        foreach (int index in command.CatalogIndices)
            if (resume.Step.Zone == CardZone.Catalog && index >= 0 && index < listed.Count)
                chosen.Add(new ZoneCard(resume.Step.Side, CardZone.Catalog, index, CardEffects.Info(listed[index])));
        foreach (var target in command.Targets)
            if (TryResolveCardTarget(target, out int index, out var card))
            {
                var zone = target.Zone switch
                {
                    DuelZone.Hand => CardZone.Hand,
                    DuelZone.Deck => CardZone.Deck,
                    _ => resume.Step.Zone,
                };
                var pick = new ZoneCard(target.Side, zone, index, CardEffects.Info(card));
                zoneCardOccurrences.AddOrUpdate(pick, new(target));
                chosen.Add(pick);
            }
        PendingCardSelection = null;
        zoneChoiceResume = null;
        resume.Step.Chosen = chosen;
        resume.Step.FaceDownDefense = command.FaceDownDefense;
        followups.ScheduleContinuation(answer => RunSteps(resume.Source, resume.Steps, resume.After));
        return new(CommandOutcome.Applied);
    }

    // A pick keeps its occurrence: an earlier summon or move of another pick shifts the indices.
    private readonly System.Runtime.CompilerServices.ConditionalWeakTable<ZoneCard, System.Runtime.CompilerServices.StrongBox<CardTarget>> zoneCardOccurrences = new();

    private bool CaptureZoneCard(ZoneCard card, out CardTarget target)
    {
        if (zoneCardOccurrences.TryGetValue(card, out var occurrence))
        {
            target = occurrence.Value;
            return TryResolveCardTarget(occurrence.Value, out _, out _);
        }
        return TryCaptureCardTarget(card.Side, ToDuelZone(card.Zone), card.Index, out target);
    }

    private IReadOnlyList<DuelCommand> PlanDiscard(ZoneCard card) =>
        card.Zone == CardZone.Hand && CaptureZoneCard(card, out var target)
            ? [new DiscardCommand(card.Side, target)] : [];

    private IReadOnlyList<DuelCommand> PlanZoneCardStep(ZoneCard card, bool banish, bool shufflesHand = true) =>
        CaptureZoneCard(card, out var target)
            ? [banish ? new BanishCommand(card.Side, target) : new MoveToHandCommand(card.Side, target) { ShufflesHand = shufflesHand }]
            : [];
}
