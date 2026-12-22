namespace Joey.Cards;

// "You can activate this card when your opponent announces an attack. Select 1 of your opponent's face-up Monster Cards
// on the field and designate it as the target of the attack."
// Native (RE/docs/evidence/c-batch-1211c.txt): availability 00581210 (0x3DE) answers an attack declaration (event 0x480) by
// the opponent while its owner controls a monster (00569D50) and has a free Monster Zone (0056A000); candidate 0057B0E0 is an opponent's face-up,
// targetable monster other than the attacker; primary 0058D220 takes it (005747E0 code 3, 00575750 to the owner's first
// free zone 0056A030) and makes it the attack's target (command 0x33). It goes back when the Battle Phase ends
// (demo duel 1797925227 #51-69: 0x87 and 0x83 before the phase's own end).
[CardId(990)]
public sealed class MagicArmShield : AttackResponseTrap
{
    public override bool RespondsToAttack(EffectContext ctx, AttackView attack) =>
        attack.Attacker.Side != ctx.Owner && ctx.Board.MonstersOf(ctx.Owner).Count() is > 0 and < 5 &&
        ctx.Board.Monsters.Any(monster => Candidate(monster, attack));

    public override IEnumerable<EffectStep> OnOpponentAttack(EffectContext ctx, AttackView attack)
    {
        // The CPU takes the strongest one.
        var pick = ctx.ChooseMonster(monster => Candidate(monster, attack), monster => monster.Attack).OnActivation();
        yield return pick;
        if (pick.Chosen is not { } taken) yield break;
        yield return ctx.TakeControlUntilEndOfBattlePhase(taken);
        yield return ctx.RedirectAttack(taken);
    }

    private static bool Candidate(FieldMonster monster, AttackView attack) =>
        monster.Side == attack.Attacker.Side && !monster.FaceDown && !monster.Shielded && monster.Slot != attack.Attacker.Slot;
}
