namespace YAMI.Cards;

// "When a monster is Special Summoned to the field from your Graveyard, you can draw 1 card from your Deck."
// 005ABA3E looks for it on the side of the monster's owner, wherever the monster goes: a card of the opponent's Graveyard
// gives nothing (demo duel 1797961569 #184, Monster Reborn).
[CardId(1429)]
public sealed class CardOfSafeReturn : SpellCard
{
    public override bool CanActivate(EffectContext ctx) => true;

    public override IEnumerable<EffectStep> OnDuelEvent(EffectContext ctx, DuelEventView e)
    {
        if (e is not { Kind: DuelEventKind.MonsterSummoned, SpecialSummon: true, SummonedFrom: CardZone.Graveyard } ||
            e.CardOwner != ctx.Owner || ctx.Board.DeckCount(ctx.Owner) == 0) yield break;
        var draw = ctx.Confirm().OnActivation(); // asked when it joins the chain (replay 30/11)
        yield return draw;
        if (draw.Accepted) yield return ctx.Draw(ctx.Owner);
    }
}
