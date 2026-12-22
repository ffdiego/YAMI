using Joey.Core;
namespace Joey.AI;

// Battle: every planned attack in order (the queue may refuse one), then leaving the Battle Phase.
public sealed partial class CpuDuelController
{
    private CpuDecision DecideBattle(Duel duel)
    {
        // A queue rejection (e.g. outside the battle pilot) skips this candidate;
        // it never leaves the CPU retrying the same attack.
        var choices = PlannedAttacks(duel).Where(attack => duel.CanAttack(attack.Source))
            .Select(attack => new CpuChoice(CpuAction.Attack, new AttackIntent(attack.Source, attack.Target),
                duel.Monsters[Player, attack.Source], attack.Source, attack.Target))
            .Append(new CpuChoice(CpuAction.EndBattle, new BattlePhaseIntent(false)))
            .ToArray();
        return new(choices);
    }

    /// <summary>The attacks Joey would declare, in his order: the weakest attacker with a target worth it goes first
    /// (target -1: direct), after the one whose direct attack was called off and may still be aimed at another target. Before the
    /// Battle Phase it is the same choice, looked at before the phase changes.</summary>
    private IEnumerable<NativeCpuAttack> PlannedAttacks(Duel duel) =>
        new NativeCpuField(duel, Player).Attacks().OrderBy(attack => attack.Source == duel.CalledOffAttack ? 0 : 1);
}
