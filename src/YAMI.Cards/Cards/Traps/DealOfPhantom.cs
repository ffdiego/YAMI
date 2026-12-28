namespace YAMI.Cards;

// "Select 1 monster face-up on the field. Increase the selected monster's ATK by 100 points for each
// monster in your Graveyard during the turn this card is activated. The number of monster is applied
// when this card is activated."
[CardId(1534)]
public sealed class DealOfPhantom : TrapCard
{
    public override bool OpensBattleStep => true;

    public override bool TargetsOneMonster => true;

    // 00583340: at least one monster in its owner's Graveyard.
    public override bool CanActivate(EffectContext ctx) => MonstersInGraveyard(ctx) > 0 && ctx.Board.Monsters.Any(monster => !monster.FaceDown);

    public override bool CpuWantsToActivate(EffectContext ctx) =>
        MonstersInGraveyard(ctx) >= 2 && ctx.Board.MonstersOf(ctx.Owner).Any(monster => !monster.FaceDown);

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        int bonus = 100 * MonstersInGraveyard(ctx);
        var target = ctx.ChooseMonster(monster => !monster.FaceDown,
            monster => BattleStats.CpuPreference(ctx, monster, ctx.Owner, defense: false)).OnActivation();
        yield return target;
        if (target.Chosen is { } chosen && bonus > 0) yield return ctx.ChangeStats(chosen, bonus);
    }

    private static int MonstersInGraveyard(EffectContext ctx) =>
        ctx.Board.GraveyardOf(ctx.Owner).Count(card => card.IsMonster);
}
