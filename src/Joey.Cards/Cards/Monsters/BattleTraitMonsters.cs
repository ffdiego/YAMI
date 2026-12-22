namespace Joey.Cards;

// "When this card battles with a Warrior-Type monster, increase the ATK and DEF of this card by 2000 points during damage
// calculation only."
[CardId(1253)]
public sealed class KineticSoldier : MonsterCard
{
    private const int Warrior = 15;

    public override (int Attack, int Defense) BattleBonus(CardInfo opponent, bool attacking) =>
        opponent.MonsterType == Warrior ? (2000, 2000) : default;
}

// 1000 ATK while it attacks a WIND monster.
[CardId(477)]
public sealed class InsectSoldiersOfTheSky : MonsterCard
{
    public override (int Attack, int Defense) BattleBonus(CardInfo opponent, bool attacking) =>
        attacking && opponent.Attribute == CardAttribute.Wind ? (1000, 0) : default;
}

// "During battle between this attacking card and a Defense Position monster whose DEF is lower than the ATK of this card,
// inflict the difference as Battle Damage."
[CardId(1341)]
public sealed class MadSwordBeast : MonsterCard
{
    public override bool Pierces => true;
}

// "This card can attack twice during the same Battle Phase."
[CardId(1336)]
public sealed class HayabusaKnight : MonsterCard
{
    public override int AttacksPerTurn => 2;
}

// "If this card attacks, it is changed to Defense Position at the end of the Battle Phase. This position cannot be changed
// during your next turn."
[CardId(1344)]
public sealed class GoblinAttackForce : MonsterCard
{
    public override int? DefenseTurnsAfterAttack => 2;
}
