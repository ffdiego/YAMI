using Joey.Cards;
using Joey.Core;
namespace Joey.AI;

// Answers to the queue's yes/no questions and summon positions: static, they need no per-side state.
public sealed partial class CpuDuelController
{
    /// <summary>
    /// Position of a summon that asks it (window 0xF7). Approximates native 005AE270/005AE0A0, which
    /// compare the monster's ATK with the opponent's strongest (not ported): Defense for a monster
    /// that is weaker than a visible enemy attacker and defends better than it attacks.
    /// </summary>
    public static bool PrefersDefense(Duel duel, int side, Card card) =>
        card.Attack < Enumerable.Range(0, 5).Where(z => duel.Monsters[1 - side, z] is not null)
            .Select(z => duel.MonsterFaceDown[1 - side, z] ? 1200 : duel.AttackValue(1 - side, z)).DefaultIfEmpty(0).Max() &&
        card.Defense > card.Attack;

    // A CPU-owned queue decision must not wait for a human preference or click.
    // A coin call is Heads (native CPU calls at random: 005835F0 state 0x80).
    // It answers the opponent's activations but does not chain onto its own.
    public static EffectDecisionAnswer DecideOptionalEffect(Duel duel, PendingEffectDecision request) =>
        request.CpuAnswer is { } fixedAnswer ? fixedAnswer :
        request.Kind == EffectDecisionKind.SummonPosition
            ? (PrefersDefense(duel, request.Owner, request.Source) ? EffectDecisionAnswer.Decline : EffectDecisionAnswer.Accept) :
        request.Prompt is { Event: ActivationPromptEvent.ChainLink, Actor: var linked } && linked == request.Owner
            ? EffectDecisionAnswer.Decline :
        request.Kind is EffectDecisionKind.ActivateCard or EffectDecisionKind.PayLifePointsForRevival or
            EffectDecisionKind.OptionalEffect or EffectDecisionKind.CoinCall or EffectDecisionKind.RitualTribute or
            EffectDecisionKind.Notice or EffectDecisionKind.ChooseOption or EffectDecisionKind.ChooseAttributes or
            EffectDecisionKind.ChooseMonsterType
            ? EffectDecisionAnswer.Accept : EffectDecisionAnswer.Decline;

    /// <summary>
    /// The CPU's answer with the card it picks: an activation offer is accepted only
    /// for a card whose class wants to be activated now (first such choice).
    /// </summary>
    public static (EffectDecisionAnswer Answer, CardTarget? Choice) DecideActivation(Duel duel,
        PendingEffectDecision request)
    {
        var answer = DecideOptionalEffect(duel, request);
        if (answer != EffectDecisionAnswer.Accept || request.Kind != EffectDecisionKind.ActivateCard ||
            request.Choices is not { Count: > 0 } choices)
            return (answer, null);
        foreach (var choice in choices)
            if (duel.TryResolveCardTarget(choice, out _, out var card) && duel.CpuWantsToActivate(card, request.Owner, request.Event))
                return (EffectDecisionAnswer.Accept, choice);
        return (EffectDecisionAnswer.Decline, null);
    }
}
