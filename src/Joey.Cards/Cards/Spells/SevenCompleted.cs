namespace Joey.Cards;

// "A Machine-Type monster equipped with this card increases either its ATK or DEF by 700 points. You cannot change your
// choice as long as this card remains face-up on the field."
// Native (RE/docs/evidence/c-7completed.txt 005948B0, primary 00584500, candidate 0057A470): the human gets OK dlg 0x65,
// clicks the Machine, then dlg 0x7F with 005BF9A0(2, 0): the dispatcher 005BF9C0 opens type 2 as 0043FD20(text, 2, -1), two
// buttons and no cancel (only type 3 passes a default answer); the option + 1 is
// stored on the card (1 ATK, 2 DEF) and recorded with command 0x88 (as Scroll of Bewitchment). The CPU always takes ATK
// (00592A50(card, 1)). The remembered option decides which of the two applies.
[CardId(962)]
public sealed class SevenCompleted : SpellCard
{
    public override EquipmentEffect? Equipment { get; } = new(700, 700, RequiredType: 7);

    public override EquippedStats StatsForEquipped(EquippedView at)
    {
        var bonus = base.StatsForEquipped(at);
        return at.Option == 1 ? new(0, bonus.Defense) : new(bonus.Attack, 0);
    }

    private const string WhichStat = "Which do you wish to increase?\n    @2ATK+700\n    @3DEF+700"; // dlg 0x7F

    public override IEnumerable<EffectStep> OnEquipActivated(EffectContext ctx, FieldMonster target)
    {
        yield return new ChooseOption(ctx.Owner, WhichStat, 2) { CpuOption = 0, Remember = true };
    }
}
