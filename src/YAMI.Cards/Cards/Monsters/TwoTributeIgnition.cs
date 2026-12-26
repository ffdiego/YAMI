namespace YAMI.Cards;

// "Offer 2 monsters on your side of the field as a Tribute to <effect>."
// The two monsters (this one may be one of them) are the cost, paid on activation.
public abstract class TwoTributeIgnition : EffectMonster
{
    protected abstract IEnumerable<EffectStep> Effect(EffectContext ctx);

    public override bool CanActivate(EffectContext ctx) => ctx.CanTribute && ctx.Board.MonstersOf(ctx.Owner).Count() >= 2;

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        // The CPU offers its weakest monsters. The texts are the game's own for two Tributes (dlg 0x03 and 0x04); that this effect uses them is inferred.
        var first = (ctx.ChooseMonster(monster => monster.Side == ctx.Owner, monster => -monster.Attack) with
            { IgnoresShield = true, Prompt = "Please select 1st monster as @3Tribute@0." }).OnActivation();
        yield return first;
        if (first.Chosen is not { } one) yield break;
        var second = (ctx.ChooseMonster(monster => monster.Side == ctx.Owner && monster.Slot != one.Slot,
            monster => -monster.Attack) with { IgnoresShield = true, Prompt = "Please select 2nd monster as @3Tribute@0." }).OnActivation();
        yield return second;
        if (second.Chosen is not { } two) yield break;
        yield return ctx.Tribute(one).OnActivation();
        yield return ctx.Tribute(two).OnActivation();
        foreach (var step in Effect(ctx)) yield return step;
    }
}

// "...to increase your Life Points by 1000 points."
[CardId(1442)]
public sealed class HystericFairy : TwoTributeIgnition
{
    protected override IEnumerable<EffectStep> Effect(EffectContext ctx) => [ctx.GainLifePoints(ctx.Owner, 1000)];

    public override bool CpuWantsToActivate(EffectContext ctx) =>
        ctx.Board.LifePoints[ctx.Owner] <= 1000 && ctx.Board.LifePoints[ctx.Opponent] > 1000;
}

// "...to inflict 1200 points of Direct Damage to your opponent's Life Points."
[CardId(1432)]
public sealed class AmazonArcher : TwoTributeIgnition
{
    protected override IEnumerable<EffectStep> Effect(EffectContext ctx) => [ctx.Damage(ctx.Opponent, 1200)];

    public override bool CpuWantsToActivate(EffectContext ctx) => ctx.Board.LifePoints[ctx.Opponent] <= 1200;
}
