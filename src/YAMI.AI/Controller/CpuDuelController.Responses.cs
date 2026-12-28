using YAMI.Cards;
using YAMI.Core;
namespace YAMI.AI;

// Answers to the queue's yes/no questions and summon positions: static, they need no per-side state.
public sealed partial class CpuDuelController
{
    /// <summary>Position of a face-up summon that asks it (window 0xF7): 005AE0A0 on the printed attributes.</summary>
    public static bool PrefersDefense(Duel duel, int side, Card card) => new NativeCpuSummons(duel, side).PrefersDefense(card);

    // A CPU-owned queue decision must not wait for a human preference or click.
    // A coin call is Heads (native CPU calls at random: 005835F0 state 0x80).
    // It answers the opponent's activations but does not chain onto its own.
    public static EffectDecisionAnswer DecideOptionalEffect(Duel duel, PendingEffectDecision request) =>
        request.CpuAnswer is { } fixedAnswer ? fixedAnswer :
        request.Kind == EffectDecisionKind.SummonPosition
            ? ((request.DefenseFaceDown ? new NativeCpuSummons(duel, request.Owner).Sets(request.Source) : PrefersDefense(duel, request.Owner, request.Source)) ? EffectDecisionAnswer.Decline : EffectDecisionAnswer.Accept) :
        request.Prompt is { Event: ActivationPromptEvent.ChainLink, Actor: var linked, ChainedTo: not { IsMonster: true } } && linked == request.Owner
            ? EffectDecisionAnswer.Decline :
        request.Kind is EffectDecisionKind.ActivateCard or EffectDecisionKind.PayLifePointsForRevival or
            EffectDecisionKind.OptionalEffect or EffectDecisionKind.CoinCall or EffectDecisionKind.RitualTribute or
            EffectDecisionKind.Notice or EffectDecisionKind.ChooseOption or EffectDecisionKind.ChooseAttributes or
            EffectDecisionKind.ChooseMonsterType or EffectDecisionKind.ChooseMonsterZone
            ? EffectDecisionAnswer.Accept : EffectDecisionAnswer.Decline;

    /// <summary>
    /// The CPU's answer with the card it picks: an activation offer is accepted only
    /// for the first card of Joey's lists that he wants to use now (<see cref="NativeCpuResponses"/>).
    /// </summary>
    public static (EffectDecisionAnswer Answer, CardTarget? Choice) DecideActivation(Duel duel,
        PendingEffectDecision request)
    {
        var answer = DecideOptionalEffect(duel, request);
        if (answer != EffectDecisionAnswer.Accept || request.Kind != EffectDecisionKind.ActivateCard ||
            request.Choices is not { Count: > 0 })
            return (answer, null);
        return new NativeCpuResponses(duel, request).Decide() is { } choice ? (EffectDecisionAnswer.Accept, choice) : (EffectDecisionAnswer.Decline, null);
    }
}
