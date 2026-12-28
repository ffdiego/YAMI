namespace YAMI.Cards;

// "Reduce the ATK of an opponent's monster attacking this card to 0. This effect can be used only once. The card's
// owner chooses when to activate this effect." Native 0057F6F0: event 0xD only, once the battle is calculated, for the attack target
// (one that was Set is already revealed), with the attacker still targetable and the effect unused since this card was placed
// (0056B191). 00585310 makes the attacker's ATK count as 0 in this battle (opcode 0x3A, bit 0x20 of A57840 read by 005B8210): the
// monster itself keeps its ATK.
public abstract class AttackZeroGuardian : AttackedMonsterEffect
{
    public sealed override bool OnceWhileOnField => true;

    public sealed override bool AnswersCalculation => true;

    public override bool RespondsToAttack(EffectContext ctx, AttackView attack) => base.RespondsToAttack(ctx, attack) && !attack.Attacker.Shielded;

    public override IEnumerable<EffectStep> OnOpponentAttack(EffectContext ctx, AttackView attack) => [new AttackerFightsWithoutAttack()];
}

[CardId(370)] public sealed class SangaOfTheThunder : AttackZeroGuardian;
[CardId(371)] public sealed class Kazejin : AttackZeroGuardian;
[CardId(372)] public sealed class Suijin : AttackZeroGuardian;
