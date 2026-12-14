namespace Joey.Cards;

// "Select 1 Type of monster. Any monster of the selected Type cannot attack. To keep this card in effect, you must offer
// 1 monster from the field as a Tribute at each of your Standby Phases. If you cannot, this card is destroyed."
// Native: availability 00583F30, Type pick 00595CE0 → request handler 005A9870 (human: dlg 0xF1 and the type-4
// window; CPU: the Type of the opponent's monster 005B0090 picks). 0056BCE0 blocks an attacker whose current Type
// matches the stored one, on either side. Inferred: the Standby Tribute is one of the owner's monsters, paid whenever
// one exists (as Messenger of Peace pays when it can); the CPU offers its weakest.
[CardId(1146)]
public sealed class RegulationOfTribe : TrapCard
{
    public override bool CpuWantsToActivate(EffectContext ctx) =>
        ctx.Board.MonstersOf(ctx.Opponent).Any(monster => !monster.FaceDown);

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx) =>
        [new ChooseFieldMonsterType(ctx.Owner) { CpuOpponentsStrongest = true }];

    public override bool PreventsAttack(EffectContext ctx, FieldMonster attacker) =>
        ctx.ChosenMonsterType > 0 && attacker.Card.MonsterType == ctx.ChosenMonsterType;

    public override IEnumerable<EffectStep> OnStandbyPhase(EffectContext ctx)
    {
        if (ctx.Board.ActivePlayer != ctx.Owner || ctx.SelfSpellTrap is not { } self) yield break;
        if (!ctx.CanTribute || !ctx.Board.MonstersOf(ctx.Owner).Any())
        {
            yield return ctx.Destroy(self);
            yield break;
        }
        var cost = ctx.ChooseMonster(monster => monster.Side == ctx.Owner, monster => -(monster.FaceDown ? 1500 : monster.Attack))
            with { IgnoresShield = true, Prompt = TributePrompt.Text };
        yield return cost;
        if (cost.Chosen is { } monster) yield return ctx.Tribute(monster);
    }
}
