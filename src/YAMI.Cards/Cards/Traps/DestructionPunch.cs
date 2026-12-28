namespace YAMI.Cards;

// "When an opponent's monster attacks one of your Defense Position monsters and the ATK of the attacking monster is lower
// than the DEF of your monster, destroy the attacking monster."
// Native (RE/docs/evidence/c-destruction-punch.txt): availability 00583370 answers event 0xD only, raised by 005A2740 right after
// 005B7C50 calculated the ATK and DEF of the battle: a Set target is already face-up then. Primary 0058DE30 only marks the battle, which
// goes on as usual ("Damage calculation is applied normally", on the card itself); the attacker is destroyed at its end (005A35AC).
// Seen in the original on 28/12/2026: a Gemini Elf against a Set Aqua Madoor, 100 of damage, the notice of the card, the destruction.
[CardId(1535)]
public sealed class DestructionPunch : AttackResponseTrap
{
    public override bool AnswersCalculation => true;

    public override bool RespondsToAttack(EffectContext ctx, AttackView attack) =>
        attack.Target is { InDefensePosition: true } target && target.Side == ctx.Owner && attack.Attacker.Attack < target.Defense;

    public override IEnumerable<EffectStep> OnOpponentAttack(EffectContext ctx, AttackView attack)
    {
        yield return new DestroyAfterBattle(attack.Attacker);
    }
}
