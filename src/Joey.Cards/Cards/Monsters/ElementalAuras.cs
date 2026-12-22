namespace Joey.Cards;

/// <summary>"Increases the ATK of all [attribute] monsters by 500 points and decreases the ATK of all [attribute] monsters
/// by 400 points." The signed table 005DCF98: both sides, itself included, ATK only.</summary>
public abstract class ElementalAura(CardAttribute boost, CardAttribute weaken) : MonsterCard
{
    public int AttackFor(CardAttribute attribute) => attribute == boost ? 500 : attribute == weaken ? -400 : 0;

    /// <summary>0056E48A: a monster Spell Cards do not affect is left out of the auras too.</summary>
    public sealed override (int Attack, int Defense) StatBonus(int owner, StatBoard board, StatTarget monster, StatTarget? self) =>
        monster.FaceDown || monster.UnaffectedBySpells ? default : (AttackFor(monster.Card.Attribute), 0);
}

[CardId(491)] public sealed class Hoshiningen() : ElementalAura(CardAttribute.Light, CardAttribute.Dark);
[CardId(627)] public sealed class WitchsApprentice() : ElementalAura(CardAttribute.Dark, CardAttribute.Light);
[CardId(523)] public sealed class StarBoy() : ElementalAura(CardAttribute.Water, CardAttribute.Fire);
[CardId(597)] public sealed class LittleChimera() : ElementalAura(CardAttribute.Fire, CardAttribute.Water);
[CardId(526)] public sealed class MilusRadiant() : ElementalAura(CardAttribute.Earth, CardAttribute.Wind);
[CardId(608)] public sealed class Bladefly() : ElementalAura(CardAttribute.Wind, CardAttribute.Earth);
