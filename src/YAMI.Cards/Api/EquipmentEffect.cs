namespace YAMI.Cards;

/// <summary>What an Equip Card gives the monster it is linked to, and which monsters it may equip. State and links belong
/// to Core. Native 0056FD40 checks the Type or Attribute again every time the values are read: a monster that stops fitting
/// keeps the card without its bonus.
/// OwnMonsterOnly: it equips only a monster on its controller's side. Hinders: a handicap for the equipped monster (the CPU
/// equips an opposing one). Curse: the CPU counts it as a handicap although its numbers do not say so.
/// MonsterAsEquip: a Monster Card its owner may activate from the hand as an Equip Spell (Cocoon of Evolution).
/// Pierces: the equipped monster's attack on a Defense Position monster inflicts the difference as damage.</summary>
public sealed record EquipmentEffect(int Attack = 0, int Defense = 0, byte? RequiredType = null, CardAttribute? RequiredAttribute = null,
    byte? ExcludedType = null, ushort? RequiredCard = null, bool OwnMonsterOnly = false, bool Hinders = false, bool Curse = false,
    bool MonsterAsEquip = false, bool Pierces = false)
{
    public bool Fits(ushort card, int type, CardAttribute attribute) =>
        (RequiredType is null || type == RequiredType) && (RequiredAttribute is null || attribute == RequiredAttribute) &&
        (ExcludedType is null || type != ExcludedType) && (RequiredCard is null || card == RequiredCard);

    public static EquipmentEffect? For(ushort id) => CardRegistry.For(id).Equipment;

    /// <summary>CPU estimate: the Equip Card helps the monster it equips (Tailor of the Fickle, Collected Power).</summary>
    public static bool Helps(ushort id) =>
        For(id) is not { } effect || !(effect.Hinders || effect.Curse || effect.Attack + effect.Defense < 0);
}

/// <summary>The link as the bonus sees it: the monster (by the Type and Attribute it is treated as, this card's own change of
/// Type left out) and the side that controls the Equip Card.</summary>
public sealed record EquippedView(CardInfo Monster)
{
    public int OwnLifePoints { get; init; }
    public int OpponentLifePoints { get; init; }

    /// <summary>Face-up monsters, and Spell &amp; Trap Cards with the Field Spell, that the card's controller has.</summary>
    public int FaceUpMonsters { get; init; }
    public int SpellTraps { get; init; }

    /// <summary>Standby Phases counted on the link (<see cref="EffectContext.AdvanceEquipStandby"/>).</summary>
    public int StandbyPhases { get; init; }

    /// <summary>The option the card remembered (<see cref="ChooseOption.Remember"/>).</summary>
    public int? Option { get; init; }
}

/// <summary>A bonus, and the ATK/DEF that replace the printed ones when the card says so.</summary>
public readonly record struct EquippedStats(int Attack, int Defense)
{
    public int? BaseAttack { get; init; }
    public int? BaseDefense { get; init; }
}

/// <summary>An Equip Spell whose whole effect is its <see cref="CardBehavior.Equipment"/>.</summary>
public abstract class EquipSpell(EquipmentEffect equipment) : CardBehavior
{
    public sealed override EquipmentEffect? Equipment => equipment;
}
