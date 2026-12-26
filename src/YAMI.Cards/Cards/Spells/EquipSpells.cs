namespace YAMI.Cards;

// Monster Types and Attributes of 0056FD40: Type equips give 300/300, Attribute equips 400/-200.
public abstract class TypeEquip(byte type) : EquipSpell(new(300, 300, RequiredType: type));
public abstract class AttributeEquip(CardAttribute attribute) : EquipSpell(new(400, -200, RequiredAttribute: attribute));

[CardId(300)] public sealed class LegendarySword() : TypeEquip(15);
[CardId(302)] public sealed class DarkEnergy() : TypeEquip(3);
[CardId(304)] public sealed class LaserCannonArmor() : TypeEquip(10);
[CardId(307)] public sealed class BeastFangs() : TypeEquip(11);
[CardId(309)] public sealed class VileGerms() : TypeEquip(13);
[CardId(311)] public sealed class SilverBowAndArrow() : TypeEquip(17);
[CardId(314)] public sealed class DragonTreasure() : TypeEquip(1);
[CardId(315)] public sealed class ElectroWhip() : TypeEquip(19);
[CardId(318)] public sealed class MysticalMoon() : TypeEquip(12);
[CardId(321)] public sealed class VioletCrystal() : TypeEquip(2);
[CardId(322)] public sealed class BookOfSecretArts() : TypeEquip(18);
[CardId(324)] public sealed class MachineConversionFactory() : TypeEquip(7);
[CardId(325)] public sealed class RaiseBodyHeat() : TypeEquip(9);
[CardId(326)] public sealed class FollowWind() : TypeEquip(16);
[CardId(327)] public sealed class PowerOfKaishin() : TypeEquip(14);

[CardId(301)] public sealed class SwordOfDarkDestruction() : AttributeEquip(CardAttribute.Dark);
[CardId(306)] public sealed class ElfsLight() : AttributeEquip(CardAttribute.Light);
[CardId(308)] public sealed class SteelShell() : AttributeEquip(CardAttribute.Water);
[CardId(1012)] public sealed class BurningSpear() : AttributeEquip(CardAttribute.Fire);
[CardId(1013)] public sealed class GustFan() : AttributeEquip(CardAttribute.Wind);
[CardId(653)] public sealed class Salamandra() : EquipSpell(new(700, 0, RequiredAttribute: CardAttribute.Fire));

// "A monster equipped with this card ... inflict the difference as Battle Damage."
[CardId(1313)] public sealed class FairyMeteorCrush() : EquipSpell(new(Pierces: true));

// Only "Gradius" (1339): 300 ATK and the piercing damage.
[CardId(1540)] public sealed class CyclonLaser() : EquipSpell(new(300, 0, RequiredCard: 1339, Pierces: true));

// "Only a Warrior can be equipped: 800 ATK. All WATER monsters lose 500 ATK." The second part reaches every face-up WATER
// monster (0056E4CB), except one Spell Cards do not affect.
[CardId(1422)]
public sealed class LightningBlade() : EquipSpell(new(800, 0, RequiredType: 15))
{
    public override (int Attack, int Defense) StatBonus(int owner, StatBoard board, StatTarget monster, StatTarget? self) =>
        !monster.FaceDown && !monster.UnaffectedBySpells && monster.Card.Attribute == CardAttribute.Water ? (-500, 0) : default;
}

// The original ATK doubles while its controller has fewer Life Points, and halves while they have more (0056EDB6).
[CardId(656)]
public sealed class Megamorph() : EquipSpell(new())
{
    public override EquippedStats StatsForEquipped(EquippedView at) => new(0, 0)
    {
        BaseAttack = at.OwnLifePoints < at.OpponentLifePoints ? at.Monster.Attack * 2
            : at.OwnLifePoints > at.OpponentLifePoints ? (at.Monster.Attack + 1) / 2 : null,
    };
}

// 800 ATK and DEF for each face-up monster its controller has.
[CardId(1449)]
public sealed class UnitedWeStand() : EquipSpell(new())
{
    public override EquippedStats StatsForEquipped(EquippedView at) => new(800 * at.FaceUpMonsters, 800 * at.FaceUpMonsters);
}

// 500 ATK and DEF for each Spell and Trap Card its controller has on the field.
[CardId(1450)]
public sealed class MagePower() : EquipSpell(new())
{
    public override EquippedStats StatsForEquipped(EquippedView at) => new(500 * at.SpellTraps, 500 * at.SpellTraps);
}
