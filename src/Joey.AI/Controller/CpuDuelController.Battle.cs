using Joey.Core;
namespace Joey.AI;

// Battle: every planned attack in order (the queue may refuse one), then leaving the Battle Phase.
public sealed partial class CpuDuelController
{
    private CpuDecision DecideBattle(Duel duel)
    {
        // A queue rejection (e.g. outside the battle pilot) skips this candidate;
        // it never leaves the CPU retrying the same attack.
        var choices = PlannedAttacks(duel, inBattle: true)
            .Select(attack => new CpuChoice(CpuAction.Attack, new AttackIntent(attack.Source, attack.Target),
                duel.Monsters[Player, attack.Source], attack.Source, attack.Target))
            .Append(new CpuChoice(CpuAction.EndBattle, new BattlePhaseIntent(false)))
            .ToArray();
        return new(choices);
    }

    /// <summary>The attacks the CPU would declare, best first (target -1: direct). From Main Phase 1
    /// (<paramref name="inBattle"/> false) it is the same choice, looked at before the phase changes.</summary>
    private IEnumerable<(int Source, int Target)> PlannedAttacks(Duel duel, bool inBattle)
    {
        int enemy = 1 - Player;
        foreach (int source in Enumerable.Range(0, 5).Where(z => inBattle ? duel.CanAttack(z) : duel.CouldAttackInBattle(z))
            .OrderByDescending(z => duel.AttackValue(Player, z)))
        {
            int power = duel.AttackValue(Player, source);
            var enemies = Enumerable.Range(0, 5).Where(z => duel.Monsters[enemy, z] is not null).ToArray();
            if ((power > 0 || enemies.Length == 0) &&
                (inBattle ? duel.CanAttackDirectly(source) : duel.CouldAttackDirectlyInBattle(source)))
                yield return (source, -1);
            var targets = enemies.Select(z => (Zone: z,
                    Margin: !duel.MonsterFaceDown[enemy, z]
                        ? duel.QueuedTargetedBattlePower(Player, source, z).Difference
                        : power - KnownPower(duel, enemy, z)))
                .Where(candidate => candidate.Margin > 0)
                .OrderByDescending(candidate => !duel.MonsterFaceDown[enemy, candidate.Zone] &&
                    !duel.DefensePosition[enemy, candidate.Zone] ? candidate.Margin + 1000 : 500)
                .ThenBy(candidate => candidate.Zone).Select(candidate => candidate.Zone);
            foreach (int target in targets) yield return (source, target);
        }
    }
}
