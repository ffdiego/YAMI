using YAMI.Cards;

namespace YAMI.Core;

/// <summary>Put a Graveyard card on the top or at the bottom of its owner's Deck (no shuffle).</summary>
internal sealed record PutInDeckCommand(int Side, CardTarget Source, bool OnTop) : DuelCommand(Side);

/// <summary>A hand card of <paramref name="Side"/> and one of the other hand change hands (Exchange, native 0xC7).</summary>
internal sealed record ExchangeHandCardsCommand(int Side, CardTarget First, CardTarget Second) : DuelCommand(Side);

/// <summary>Cards of <paramref name="Side"/>'s Deck go on top of it in this order, the first on top (no shuffle).</summary>
internal sealed record ArrangeDeckTopCommand(int Side, IReadOnlyList<CardTarget> Order) : DuelCommand(Side);

public sealed partial class Duel
{
    // The turn each occurrence was last destroyed in battle and sent to the Graveyard.
    private readonly Dictionary<Card, int> battleDestroyedTurn = new(ReferenceEqualityComparer.Instance);

    /// <summary>The Graveyard card was destroyed in battle during this turn.</summary>
    internal bool DestroyedInBattleThisTurn(Card card) =>
        battleDestroyedTurn.TryGetValue(card, out int turn) && turn == Turn;

    // The turn each occurrence was last sent to its owner's Graveyard by a card effect of the opponent.
    private readonly Dictionary<Card, int> sentByOpponentEffectTurn = new(ReferenceEqualityComparer.Instance);

    internal bool SentByOpponentEffectThisTurn(Card card) =>
        sentByOpponentEffectTurn.TryGetValue(card, out int turn) && turn == Turn;

    private int SpellsSentByOpponentEffectThisTurnCount(int side) =>
        graves[side].Count(card => card.ClassCode is 21 or 22 && SentByOpponentEffectThisTurn(card));

    // Native Graveyard record flag 0x100000 (bits 0x180000, read by Supply in 00599E30): the card arrived as a Fusion Material.
    private readonly HashSet<Card> sentAsFusionMaterial = new(ReferenceEqualityComparer.Instance);

    public bool SentAsFusionMaterial(Card card) => sentAsFusionMaterial.Contains(card);

    internal void MarkSentAsFusionMaterial(int side, Card card)
    {
        if (graves[side].Any(held => ReferenceEquals(held, card))) sentAsFusionMaterial.Add(card);
    }

    // The same kind of flag of a removed card (0x100 of 0040CB50): Fusion Gate took it as a material.
    private readonly HashSet<Card> banishedByFusionGate = new(ReferenceEqualityComparer.Instance);

    public bool BanishedByFusionGate(Card card) => banishedByFusionGate.Contains(card);

    private int FusionMaterialsInGraveyardCount(int side) => graves[side].Count(SentAsFusionMaterial);

    private int DestroyedInBattleThisTurnCount(int side) => graves[side].Count(DestroyedInBattleThisTurn);

    private IReadOnlyList<DuelCommand> PlanPutInDeck(PutInDeck step) =>
        step.Card.Zone == CardZone.Graveyard &&
        TryCaptureCardTarget(step.Card.Side, DuelZone.Graveyard, step.Card.Index, out var source)
            ? [new PutInDeckCommand(step.Card.Side, source, step.OnTop)] : [];

    private IReadOnlyList<DuelCommand> PlanArrangeTopOfDeck(ArrangeTopOfDeck step)
    {
        var order = new List<CardTarget>();
        foreach (var card in step.Order)
            if (card.Zone == CardZone.Deck && card.Side == step.Order[0].Side && CaptureZoneCard(card, out var target)) order.Add(target);
        return order.Count > 0 ? [new ArrangeDeckTopCommand(order[0].Side, order)] : [];
    }

    internal CommandResult ExchangeHandCards(ExchangeHandCardsCommand command)
    {
        if (!TryResolveCardTarget(command.First, out int firstIndex, out var first) ||
            !TryResolveCardTarget(command.Second, out int secondIndex, out var second))
            return new(CommandOutcome.Skipped, "A card is no longer in its hand.");
        int firstSide = command.First.Side, secondSide = command.Second.Side;
        hands[firstSide].RemoveAt(firstIndex);
        hands[secondSide].RemoveAt(secondIndex);
        hands[secondSide].Add(first);
        hands[firstSide].Add(second);
        HandTransferred?.Invoke(new(firstSide, firstIndex, first, DuelZone.Hand, DuelZone.Hand) { ToSide = secondSide });
        HandTransferred?.Invoke(new(secondSide, secondIndex, second, DuelZone.Hand, DuelZone.Hand) { ToSide = firstSide });
        return new(CommandOutcome.Applied);
    }

    internal CommandResult ArrangeDeckTop(ArrangeDeckTopCommand command)
    {
        var deck = decks[command.Side].ToList();
        var top = new List<Card>();
        bool Listed(List<Card> cards, Card card) => cards.Any(other => ReferenceEquals(other, card));
        foreach (var target in command.Order)
            if (TryResolveCardTarget(target, out _, out var card) && Listed(deck, card) && !Listed(top, card)) top.Add(card);
        if (top.Count == 0) return new(CommandOutcome.Skipped, "The cards are no longer in the Deck.");
        decks[command.Side].Clear();
        foreach (var card in top.Concat(deck.Where(card => !Listed(top, card)))) decks[command.Side].Enqueue(card);
        return new(CommandOutcome.Applied);
    }

    private CommandResult PutInDeck(PutInDeckCommand command)
    {
        if (!TryResolveCardTarget(command.Source, out int index, out var card))
            return new(CommandOutcome.Skipped, "The card is no longer in the Graveyard.");
        graves[command.Source.Side].RemoveAt(index);
        int owner = OwnerOr(card, command.Source.Side);
        if (command.OnTop)
        {
            var rest = decks[owner].ToArray();
            decks[owner].Clear();
            decks[owner].Enqueue(card);
            foreach (var other in rest) decks[owner].Enqueue(other);
        }
        else decks[owner].Enqueue(card);
        return new(CommandOutcome.Applied);
    }
}
