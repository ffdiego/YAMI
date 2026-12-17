using Joey.Cards;
using Joey.Core;
namespace Joey.AI;

public enum CpuStepStatus { Acted, WaitingForOpponent, GameOver, Blocked }
public enum CpuAction { None, Draw, Summon, Set, Spell, Equip, Position, BeginBattle, Attack, Selection, Response, Decision, Discard, EndTurn, EndBattle }

/// <summary>What one <see cref="CpuDuelController.Step"/> did: the action, and the move it submitted.</summary>
public sealed record CpuStep(CpuStepStatus Status, CpuAction Action, int Player, string Message,
    Card? Card = null, int? SourceZone = null, int? TargetZone = null, int? HandIndex = null,
    IReadOnlyList<int>? AdditionalSpentHandIndices = null, int? FieldOwner = null);

/// <summary>One move the CPU would make: the intent it submits (the player's own API) and what to report.</summary>
public sealed record CpuChoice(CpuAction Action, DuelIntent Intent, Card? Card = null, int? SourceZone = null,
    int? TargetZone = null, int? HandIndex = null, int? FieldOwner = null);

/// <summary>
/// The CPU's decision for the current state, made by reading the duel only. <see cref="Choices"/> are tried in
/// order until the rules admit one (an attack the queue refuses falls through to the next, then to leaving the
/// Battle Phase); null with <see cref="Idle"/> when the CPU has nothing to do now.
/// </summary>
public sealed record CpuDecision(IReadOnlyList<CpuChoice> Choices, CpuStepStatus Idle = CpuStepStatus.Acted, string IdleReason = "")
{
    public static CpuDecision Single(CpuChoice choice) => new([choice]);
    public static CpuDecision Wait(CpuStepStatus status, string reason) => new([], status, reason);
}
