namespace YAMI.Cards;

// "FLIP : As long as this card remains on the field, 1 designated monster cannot attack."
[CardId(729)]
public sealed class DarkEyesIllusionist : FlipMonster
{
    public override bool FlipActivates(EffectContext ctx) => ctx.Board.MonstersOf(ctx.Opponent).Any();

    public override IEnumerable<EffectStep> OnFlip(EffectContext ctx)
    {
        var pick = ctx.ChooseMonster(monster => monster.Side == ctx.Opponent, monster => 1 + monster.Attack); // 00579C40
        yield return pick;
        if (pick.Chosen is { } target) yield return ctx.PreventAttack(target);
    }
}
