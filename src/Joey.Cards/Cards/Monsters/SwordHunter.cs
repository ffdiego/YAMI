namespace Joey.Cards;

// "A monster destroyed by this card becomes an Equip Spell Card. Equip "Sword Hunter" with the card to increase the ATK
// of this monster by 200 points. The equipped card remains on the field until this card is destroyed."
// No native callback is catalogued (P001). perdi-por-cartas records 1042-1045 (and 1165-1168): after the battle, at the
// end of the Battle Phase, 0x72 of Sword Hunter, then 0x90 (the victim to a Spell & Trap Zone), 0xB2 and 0x87, with no
// question (no 0x0E): mandatory. With no free Spell & Trap Zone the victim stays in the Graveyard.
[CardId(1327)]
public sealed class SwordHunter : EffectMonster
{
    public override IEnumerable<EffectStep> OnBattleVictimAtBattlePhaseEnd(EffectContext ctx, ZoneCard victim)
    {
        if (ctx.SelfOnField is { } self && ctx.FreeSpellTrapZonesOf(ctx.Owner) > 0)
            yield return ctx.EquipFromGraveyard(victim, self);
    }

    public override (int Attack, int Defense) StatBonus(int owner, IReadOnlyList<StatTarget> monsters, StatTarget monster,
        StatTarget? self) =>
        self is { } me && monster.Side == me.Side && monster.Slot == me.Slot ? (200 * me.EquippedMonsters, 0) : default;
}
