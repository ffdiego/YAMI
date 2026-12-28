namespace YAMI.Cards;

// "If your opponent has 2 or more monsters than you have on the field, you can summon this card without offering any Tributes."
// The original makes it a Special Summon: 005AB106 offers actions 0xC00 with a free zone and more than one monster of difference,
// even after the turn's Normal Summon, and logs E6 card,0,5 + 070 + 092, no CE (jam/relinquished replays).
[CardId(1350)]
public sealed class TheFiendMegacyber : EffectMonster
{
    public override bool SpecialSummonsItselfFromHand(EffectContext ctx) =>
        ctx.Board.MonstersOf(ctx.Opponent).Count() - ctx.Board.MonstersOf(ctx.Owner).Count() >= 2;
}
