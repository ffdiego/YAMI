namespace YAMI.Cards;

// "Select 1 Type of monster. As long as this card remains on the field, all face-up Monster Cards will be treated as the Type
// you selected."
// Native: offered at the prompt after the opponent's Draw Phase draw, then a Type menu (jam replay 23-27: 0x88 with the Type).
// Type menu: dlg 0xF1 and the native type-4 window (005A9870); the CPU picks Insect with Insect Barrier, Warrior with
// Kinetic Soldier, otherwise none.
[CardId(1145)]
public sealed class DnaSurgery : EventResponseTrap
{
    public override bool RespondsTo(EffectContext ctx, DuelEventView e) =>
        e is { Kind: DuelEventKind.CardsDrawn, DuringDrawPhase: true } && e.Side == ctx.Opponent;

    public override IEnumerable<EffectStep> OnEvent(EffectContext ctx, DuelEventView e) => 
        [new ChooseFieldMonsterType(ctx.Owner) { CpuOwnedPicks = [(InsectBarrier, Insect), (KineticSoldier, Warrior)] }];

    private const int InsectBarrier = 0x548, KineticSoldier = 0x4E5, Insect = 10, Warrior = 15;

    public override IReadOnlyList<FieldRuleEffect> FieldRules => [new(FieldRule.TreatMonstersAsType)];
}
