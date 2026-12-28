namespace YAMI.Cards;

// "Select 1 Type of monster. As long as this card remains on the field, all face-up Monster Cards will be treated as the Type
// you selected."
// Native: no condition of its own (null availability and candidates in the table 005ED0A8), so it is offered wherever any Trap is
// (005976F0): the opponent's draw, an attack, the end of the turn, or in its owner's Main Phase. Joey uses it at the draw (jam replay 23-27).
// Type menu: dlg 0xF1 and the native type-4 window (005A9870); the CPU picks Insect with Insect Barrier, Warrior with
// Kinetic Soldier, otherwise none.
[CardId(1145)]
public sealed class DnaSurgery : TrapCard
{
    public override bool CanActivate(EffectContext ctx) => true;

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx) =>
        [new ChooseFieldMonsterType(ctx.Owner) { CpuOwnedPicks = [(InsectBarrier, Insect), (KineticSoldier, Warrior)] }];

    private const int InsectBarrier = 0x548, KineticSoldier = 0x4E5, Insect = 10, Warrior = 15;

    public override IReadOnlyList<FieldRuleEffect> FieldRules => [new(FieldRule.TreatMonstersAsType)];
}
