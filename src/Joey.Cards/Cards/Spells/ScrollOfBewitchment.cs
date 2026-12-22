namespace Joey.Cards;

// "Select 1 Attribute when you activate this card. Change the Attribute of the equipped monster to the one you select."
// Native target preparation 005971A0: after the target (00593A20), state 2 asks for 1 Attribute (request 005BCF80, kind
// 10: dlg 0xF2 and the six-icon window; the CPU rule of 005A99C0) among all but the target's own (mask 0xFF minus its
// bit); state 3 stores the lowest picked bit + 1 on the card (00592A50, recorded with command 0x88 as for 7 Completed).
// While the link lasts the monster is treated as that Attribute (field and aura bonuses, card conditions).
[CardId(1448)]
public sealed class ScrollOfBewitchment : SpellCard
{
    public override EquipmentEffect? Equipment { get; } = new();

    public override IEnumerable<EffectStep> OnEquipActivated(EffectContext ctx, FieldMonster target)
    {
        yield return new ChooseAttributes(ctx.Owner, 1, ChooseAttributes.All & ~ChooseAttributes.Bit(target.Card.Attribute)) { Remember = true };
    }
}
