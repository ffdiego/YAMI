namespace Joey.Cards;

// "When this monster is attacked in face-down Defense Position, you can designate 1 opponent's monster as
// the attack's target instead. When this card is on the field, you can Special Summon "La Jinn the Mystical
// Genie of the Lamp" from your hand."
// Native: the summon procedure 005AAE00 lets La Jinn (0x17A) be Special Summoned from the hand while a
// face-up Ancient Lamp (0x4DB) is on either side (005699C0), like a Toon.
// The redirect (RE/docs/evidence/ancient-lamp-redirect.txt): availability 00582140 needs this card attacked by the
// other side while in Defense Position (slot flag bit 0; the face is not checked); candidates 0057B7D0 are the
// attacker's side's other monsters, not shielded (0056C510); the primary 0058D970 is Dreamsprite's, which changes the
// attack target (opcode 0x33), so the attacker battles a monster of its own side. The human is asked with dlg 0xE2
// (prep 00596910); the CPU's pick (005B0090) is a heuristic here.
[CardId(1243)]
public sealed class AncientLamp : AttackedMonsterEffect
{
    private const ushort LaJinn = 378;

    public override bool LetsSpecialSummonFromHand(CardInfo handMonster) => handMonster.Id == LaJinn;

    public override bool RespondsWhileFaceDown => true;

    public override bool RespondsToAttack(EffectContext ctx, AttackView attack) =>
        ctx.SelfOnField is { InDefensePosition: true } self && attack.Target is { } target &&
        target.Side == self.Side && target.Slot == self.Slot && ctx.Board.MonstersOf(ctx.Opponent).Any(m => Candidate(m, attack));

    public override IEnumerable<EffectStep> OnOpponentAttack(EffectContext ctx, AttackView attack)
    {
        // The CPU sends the attack onto the strongest monster the attacker would destroy, else the weakest loss.
        var pick = ctx.ChooseMonster(monster => monster.Side == ctx.Opponent && Candidate(monster, attack), monster =>
        {
            int guard = monster.FaceDown ? 0 : monster.InDefensePosition ? monster.Defense : monster.Attack;
            return guard < attack.Attacker.Attack ? 10000 + monster.Attack : -guard;
        });
        yield return pick;
        if (pick.Chosen is { } to) yield return ctx.RedirectAttack(to);
    }

    private static bool Candidate(FieldMonster monster, AttackView attack) =>
        monster.Side == attack.Attacker.Side && monster.Slot != attack.Attacker.Slot && !monster.Shielded;
}
