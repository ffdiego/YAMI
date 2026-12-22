using Joey.Cards;
using Joey.Core;
namespace Joey.AI;

/// <summary>
/// Deterministic alpha strategy, NOT yet a reproduction of Joey's native selector (that is the AI track).
/// <see cref="Decide"/> reads the duel and returns intents; <see cref="Step"/> submits them through
/// <see cref="Duel.Submit"/>, the same API as a player, so one Step commits or admits one engine action.
/// The host drives the attached queue. Responds to its own choices even during the opponent's turn.
/// Create per duel/side. The partial files split it by subject: Responses (queue decisions), Choices (pending
/// selections), MainPhase, Battle and Heuristics.
/// </summary>
public sealed partial class CpuDuelController
{
    public int Player { get; }
    public const int TacticalActionLimit = 48;
    public const int MaxActionsPerTurn = 256;
    public int ActionsThisTurn { get; private set; }
    private int observedTurn = -1;
    private int tacticalActions;
    private Duel? observedDuel;

    public CpuDuelController(int player)
    {
        if (player is < 0 or > 1) throw new ArgumentOutOfRangeException(nameof(player));
        Player = player;
    }

    /// <summary>Who owns the current blocking choice; null means ordinary turn play.</summary>
    public static int? PendingOwner(Duel duel) =>
        duel.PendingCardChoice?.Owner ?? duel.PendingCardSelection?.Owner ??
        duel.PendingFusionSummon?.Owner;

    // Historical source compatibility only: false cannot select an executor.
    [Obsolete("Use Step(duel); the typed action queue is mandatory.")]
    internal CpuStep Step(Duel duel, bool queueTurnActions) =>
        queueTurnActions ? Step(duel) : new(CpuStepStatus.Blocked, CpuAction.None, Player,
            "Legacy CPU execution has been removed.");

    /// <summary>Decide and submit one move.</summary>
    public CpuStep Step(Duel duel)
    {
        var decision = Decide(duel);
        if (decision.Choices.Count == 0) return new(decision.Idle, CpuAction.None, Player, decision.IdleReason);
        bool turnPlay = PendingOwner(duel) is null;
        CpuStep? refused = null;
        foreach (var choice in decision.Choices)
        {
            if (!duel.Submit(choice.Intent, out string message, ActionOrigin.Cpu))
            {
                refused = new(CpuStepStatus.Blocked, choice.Action, Player, "CPU action rejected: " + message);
                continue;
            }
            ActionsThisTurn++;
            if (turnPlay) tacticalActions++;
            // A set card's identity is private, even in the public action log.
            return new(CpuStepStatus.Acted, choice.Action, Player,
                choice.Action switch
                {
                    CpuAction.Set => "Set a card face-down.",
                    CpuAction.Summon => $"Summoned {choice.Card!.Name}.",
                    _ => message
                }, choice.Card, choice.SourceZone, choice.TargetZone, choice.HandIndex, null, choice.FieldOwner);
        }
        return refused!;
    }

    /// <summary>The move for the current state, without changing the duel. The controller remembers how far into the turn it is.</summary>
    public CpuDecision Decide(Duel duel)
    {
        ArgumentNullException.ThrowIfNull(duel);
        if (!ReferenceEquals(duel, observedDuel) || observedTurn != duel.Turn)
        {
            observedDuel = duel; observedTurn = duel.Turn;
            ActionsThisTurn = tacticalActions = 0;
            closingTurn = passedBattle = -1;
        }
        if (duel.GameOver) return CpuDecision.Wait(CpuStepStatus.GameOver, "Duel finished.");
        if (duel.ActionQueueBusy) return CpuDecision.Wait(CpuStepStatus.Blocked, "Waiting for the current action to finish.");
        int? pendingOwner = PendingOwner(duel);
        if (pendingOwner is int owner && owner != Player || pendingOwner is null && duel.ActivePlayer != Player)
            return CpuDecision.Wait(CpuStepStatus.WaitingForOpponent, "Waiting for opponent.");
        if (ActionsThisTurn >= MaxActionsPerTurn)
            return CpuDecision.Wait(CpuStepStatus.Blocked, "CPU safety limit reached; unsupported state. Reset the duel.");

        if (DecidePendingChoice(duel) is { } pending) return pending;
        if (duel.PendingEndDiscards > 0) return CpuDecision.Single(DecideEndDiscard(duel));
        if (tacticalActions >= TacticalActionLimit) return CpuDecision.Single(new(CpuAction.EndTurn, new EndTurnIntent()));
        if (duel.CanDraw) return CpuDecision.Single(new(CpuAction.Draw, new TurnDrawIntent()));
        if (duel.Phase == DuelPhase.Main && DecideMainPhase(duel) is { } main) return CpuDecision.Single(main);
        if (duel.Phase == DuelPhase.Battle) return DecideBattle(duel);
        return CpuDecision.Single(new(CpuAction.EndTurn, new EndTurnIntent()));
    }
}
