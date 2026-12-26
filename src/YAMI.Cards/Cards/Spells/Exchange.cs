namespace YAMI.Cards;

// "Both players show their hands to each other. You both select 1 card from each other's hand and add it your own. When the
// cards are sent to the Graveyard, they are placed in the Graveyard of the original owner."
// Native availability 00581EE0: the opponent holds a card and the activator holds one besides this card. Primary 0058CB70:
// state 0x80 lets the activator pick from the opponent's hand (005BCEC0: request kind 5, the opponent's hand shown face-up),
// 0x7F keeps that pick and lets the opponent pick from the activator's hand, 0x7E swaps both with command 0xC7.
// Occurrences keep their original owner, so each card later goes to its owner's Graveyard.
[CardId(1205)]
public sealed class Exchange : SpellCard
{
    public override bool CanActivate(EffectContext ctx) =>
        ctx.Board.HandCount(ctx.Opponent) > 0 && ctx.Board.HandCount(ctx.Owner) - (ctx.SelfInHand is null ? 0 : 1) > 0;

    // Choice, not native: the CPU does not play it (its hand is not in card code).
    public override bool CpuWantsToActivate(EffectContext ctx) => false;

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        var taken = new ChooseFromZone(ctx.Owner, ctx.Opponent, CardZone.Hand, _ => true, 1, 1,
            card => card.IsMonster ? card.Attack : 2500);
        yield return taken;
        var given = new ChooseFromZone(ctx.Opponent, ctx.Owner, CardZone.Hand, _ => true, 1, 1,
            card => card.IsMonster ? card.Attack : 2500);
        yield return given;
        if (taken.Chosen is [var fromOpponent] && given.Chosen is [var fromOwner])
            yield return ctx.ExchangeHandCards(fromOpponent, fromOwner);
    }
}
