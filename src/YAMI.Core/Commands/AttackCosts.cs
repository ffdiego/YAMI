using YAMI.Cards;

namespace YAMI.Core;

/// <summary>Paid before an attack with a cost is declared; then the declaration follows.</summary>
internal sealed record PayAttackCostCommand(int Side, CardTarget Attacker, DuelCommand Declaration) : DuelCommand(Side);

/// <summary>After a Tribute taken behind the declaration: the response window opens, or the battle follows.</summary>
internal sealed record ResumeAttackAfterCostCommand(int Side, CardTarget Attacker, CardTarget? Defender) : DuelCommand(Side);

public sealed partial class Duel
{
    // Native 0056B7D0: the attacker's own cost plus 500 per face-up Toll, paid in LP.
    private int AttackLifeCost(int side, int slot, Card attacker)
    {
        var view = Monster(side, slot, attacker);
        int cost = 0;
        if (Overrides(attacker, nameof(CardBehavior.AttackLifePointCost)) &&
            TryCaptureCardTarget(side, DuelZone.Monster, slot, out var at))
            cost += CardRegistry.For(attacker.Id).AttackLifePointCost(ActivationContext(attacker, side, at), view);
        for (int owner = 0; owner < 2; owner++)
        for (int zone = 0; zone < 5; zone++)
            if (Spells[owner, zone] is Card card && !SpellFaceDown[owner, zone] &&
                !CardEffectsNegated(card, owner) &&
                Overrides(card, nameof(CardBehavior.AttackLifePointCost)) &&
                TryCaptureCardTarget(owner, DuelZone.SpellTrap, zone, out var source))
                cost += CardRegistry.For(card.Id).AttackLifePointCost(ActivationContext(card, owner, source), view);
        return cost;
    }

    // Cards the attacker's controller sends from the top of the Deck to attack (Gravekeeper's Servant, any face-up owner).
    private int AttackDeckCost(int side, int slot, Card attacker) => AttackDeckCost(side, slot, attacker, null);

    private int AttackDeckCost(int side, int slot, Card attacker, List<CardTarget>? sources)
    {
        var view = Monster(side, slot, attacker);
        int cost = 0;
        for (int owner = 0; owner < 2; owner++)
        for (int zone = 0; zone < 5; zone++)
            if (Spells[owner, zone] is Card card && !SpellFaceDown[owner, zone] &&
                !CardEffectsNegated(card, owner) &&
                Overrides(card, nameof(CardBehavior.AttackDeckCost)) &&
                TryCaptureCardTarget(owner, DuelZone.SpellTrap, zone, out var source))
            {
                int paid = CardRegistry.For(card.Id).AttackDeckCost(ActivationContext(card, owner, source), view);
                if (paid > 0) sources?.Add(source);
                cost += paid;
            }
        return cost;
    }

    // The Tribute of an attack that a response called off still counts when the monster declares again that turn
    // (demo duel 1797929090 #84: Panther Warrior, Call Of The Haunted).
    private bool TributesToAttack(Card attacker) => CardRegistry.For(attacker.Id).TributesToAttack &&
        Modifier<AttackTributePaidModifier>(attacker)?.Turn != Turn;

    // The Tribute's own triggers finish before the attack goes on, a pick included (demo duel 1797930429 #96-108:
    // Panther Warrior tributes Witch of the Black Forest, whose search comes before the battle).
    private static bool HoldAttackForTriggers(ResumeAttackAfterCostCommand command, IActionCommandSink followups)
    {
        if (followups is not IActionBatchSink sink || sink is { ContinuationCount: 0, PendingCount: 0 }) return false;
        followups.ScheduleContinuation(_ => new([command]));
        return true;
    }

    private bool HasAttackCost(int side, int slot, Card attacker) =>
        TributesToAttack(attacker) || Overrides(attacker, nameof(MonsterCard.OnDeclaringAttack)) || AttackLifeCost(side, slot, attacker) > 0 || AttackDeckCost(side, slot, attacker) > 0;

    // Checked before the declaration only: once paid, the attack itself no longer depends on it.
    private bool CanPayAttackCost(int side, int slot, Card attacker)
    {
        int cost = AttackLifeCost(side, slot, attacker);
        if (cost > 0 && cost >= Life[side]) return false;
        return !TributesToAttack(attacker) || !TributesForbidden(side) &&
            Enumerable.Range(0, 5).Any(zone => zone != slot && Monsters[side, zone] is not null);
    }

    private DuelCommand WithAttackCost(int side, int slot, Card attacker, CardTarget at, DuelCommand declaration) =>
        HasAttackCost(side, slot, attacker) ? new PayAttackCostCommand(side, at, declaration) : declaration;

    // The Tribute is picked first (the CPU gives its weakest monster), then the LP are paid;
    // an unpaid Tribute cancels the attack.
    private CommandResult PayAttackCost(PayAttackCostCommand command, IActionCommandSink followups)
    {
        if (!TryResolveCardTarget(command.Attacker, out int slot, out var attacker) || Phase != DuelPhase.Battle ||
            !CanPayAttackCost(command.Side, slot, attacker))
            return new(CommandOutcome.Skipped, "The attack cost can no longer be paid.");
        // A Tribute alone is taken after the declaration: 0x33/0x34, then the Tribute (0x95), then the window
        // (esgota-cartas-2 seq 72, Panther Warrior; esgota-cartas 1089 on a direct attack).
        if (TributesToAttack(attacker) && AttackLifeCost(command.Side, slot, attacker) == 0 &&
            !Overrides(attacker, nameof(MonsterCard.OnDeclaringAttack)) &&
            command.Declaration switch
            {
                DeclareTargetedAttackCommand targeted => (DuelCommand)(targeted with { TributeAfter = true }),
                DeclareDirectAttackCommand direct => direct with { TributeAfter = true },
                _ => null,
            } is { } declaration)
        {
            followups.Enqueue(declaration);
            return new(CommandOutcome.Applied);
        }
        bool tributed = !TributesToAttack(attacker);
        IEnumerable<EffectStep> Cost()
        {
            if (!tributed)
            {
                var pick = new ChooseMonster(command.Side, monster => monster.Side == command.Side && monster.Slot != slot,
                    monster => -monster.Attack) { IgnoresShield = true };
                yield return pick;
                if (pick.Chosen is not { } tribute) yield break;
                tributed = true;
                yield return new YAMI.Cards.Tribute(tribute);
            }
            int cost = AttackLifeCost(command.Side, slot, attacker);
            if (cost > 0) yield return new LoseLifePoints(command.Side, cost);
            if (CardRegistry.For(attacker.Id) is MonsterCard declaring)
                foreach (var step in declaring.OnDeclaringAttack(ActivationContext(attacker, command.Side, command.Attacker)))
                    yield return step;
        }
        followups.ScheduleContinuation(start => RunSteps(attacker, Cost().GetEnumerator(),
            () => tributed && TryResolveCardTarget(command.Attacker, out _, out _)
                ? new([command.Declaration]) : new([])));
        return new(CommandOutcome.Applied);
    }

    // The Tribute behind a declaration (TributeAfter): the CPU gives its weakest monster; unpaid, the attack stops.
    private void ScheduleAttackTribute(int side, int slot, Card attacker, CardTarget at, CardTarget? defender, IActionCommandSink followups)
    {
        bool tributed = false;
        IEnumerable<EffectStep> Tribute()
        {
            var pick = new ChooseMonster(side, monster => monster.Side == side && monster.Slot != slot,
                monster => -monster.Attack) { IgnoresShield = true };
            yield return pick;
            if (pick.Chosen is not { } tribute) yield break;
            tributed = true;
            yield return new YAMI.Cards.Tribute(tribute);
        }
        followups.ScheduleContinuation(start => RunSteps(attacker, Tribute().GetEnumerator(),
            () => tributed && TryResolveCardTarget(at, out _, out _)
                ? new([new ResumeAttackAfterCostCommand(side, at, defender)]) : new([])));
    }

    // The Deck cost follows the declaration (esgota-cartas-2 seq 105: 0x33, then the Servant's use 0x1E, 0040AA40,
    // 19 updates, then the mill 0x62), ahead of the response window and the battle.
    private void EnqueueAttackDeckCost(int side, int slot, Card attacker, IActionCommandSink followups)
    {
        var millers = new List<CardTarget>();
        int mill = Math.Min(AttackDeckCost(side, slot, attacker, millers), DeckCount(side));
        if (mill <= 0) return;
        foreach (var source in millers) followups.Enqueue(new ShowCardEffectCommand(source.Side, source));
        foreach (var target in Captured(side, DuelZone.Deck, Enumerable.Range(0, mill)))
            followups.Enqueue(new SendToGraveyardCommand(side, target));
    }
}
