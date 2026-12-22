namespace Joey.Cards;

// DAT: "the monster it attacked loses 500 ATK until the end of the turn; its controller takes no battle damage" (exodia replay 411-414:
// 072 on the attack, then no Life Points row at all against a Defense Position monster).
// The battle uses the values from before the cut, which lasts until the end of the turn (demo duel 1797924445 #107-115).
[CardId(1231)]
public sealed class RocketWarrior : EffectMonster
{
    public override int AttackedMonsterAttackReduction => 500;
    // Its effect holds in its owner's own Battle Phase: no damage to it, so a stronger monster does not destroy it either
    // (demo duel 1797924616 #32-41: 1500 against 1800, no 0x3C and no Life Points row).
    public override bool TakesNoDamageWhileAttacking => true;
}
