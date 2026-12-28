namespace YAMI.Cards;

// "If a monster of yours is sent from the field to the Graveyard during the turn that you've played this
// card, you can select a monster with an ATK of 1500 points or less from your Deck and play it as a
// Special Summon. Shuffle the Deck after playing the card. This card is active for 1 turn only."
// Native 00589610: resolving, it goes to the Graveyard and leaves a mark on its owner (OK 0xA2). For the rest of the turn the owner's
// Deck can be activated (00581050) once a monster of theirs has gone from their field to the Graveyard in this turn, before or after
// this card was played; in the End Phase it is offered once more.
[CardId(1054)]
public sealed class LastWill : SpellCard
{
    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        yield return new WaitInPile(CardZone.Deck);
        yield return ctx.Announce("If the conditions are met, you may activate it from the Deck.");
    }

    public override bool CanUseFromPile(EffectContext ctx) => ctx.CanSpecialSummon && ctx.FreeMonsterZones > 0 &&
        ctx.Board.LostMonsterThisTurn[ctx.Owner] && ctx.Board.DeckHas(ctx.Owner, Matches);

    public override IEnumerable<EffectStep> OnUsedFromPile(EffectContext ctx)
    {
        var pick = ctx.ChooseFromDeck(Matches, min: 1, max: 1, card => card.Attack);
        yield return pick;
        foreach (var card in pick.Chosen) yield return ctx.SpecialSummonAskingPosition(card);
        yield return ctx.ShuffleDeck(ctx.Owner);
    }

    private static bool Matches(CardInfo card) => card.IsMonster && card.Attack <= 1500 && card.CanBeSpecialSummoned;
}
