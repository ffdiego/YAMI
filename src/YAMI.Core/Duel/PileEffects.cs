using YAMI.Cards;

namespace YAMI.Core;

/// <summary>Use what a card left for its owner in their own pile this turn (Last Will: the Deck).</summary>
internal sealed record UsePileEffectCommand(int Side, DuelZone Pile) : DuelCommand(Side);

/// <summary>
/// Effects used from a pile. Native: the card leaves a mark on its owner until the turn ends (00579790, 0056AEA0); in their own turn,
/// outside the damage step, the menu of the pile (0059FF90 with the table 005EFA44: 1054 the Deck; 1430, 1433, 1439 and 1444 the
/// Graveyard) offers "activate" while the card's availability holds, and using it takes the mark away. What was not used is offered once
/// more in the End Phase (005A4F00), where the CPU always uses it.
/// </summary>
public sealed partial class Duel
{
    private readonly List<(Card Card, int Side, DuelZone Pile, int Turn)> pileEffects = [];

    // The turn a monster of the side's own last went from its field to the Graveyard, and the turn whose Main Phase 1 the player acted in.
    private readonly int[] lostMonsterTurn = [-1, -1];
    private int actedTurn = -1;

    private int UsablePileEffect(DuelZone pile) => pileEffects.FindIndex(waiting => waiting.Turn == Turn && waiting.Side == ActivePlayer &&
        waiting.Pile == pile && CardRegistry.For(waiting.Card.Id).CanUseFromPile(ActivationContext(waiting.Card, waiting.Side)));

    /// <summary>Whether the active player can use an effect from their Deck or Graveyard now.</summary>
    public bool CanUsePileEffect(DuelZone pile) => pileEffects.Count > 0 && primitiveActionQueue is { IsBusy: false } && !ActionsBlocked &&
        PendingEndDiscards == 0 && Phase is DuelPhase.Main or DuelPhase.Battle && UsablePileEffect(pile) >= 0;

    public bool TryQueuePileEffect(DuelZone pile, out string message, ActionOrigin origin = ActionOrigin.Player)
    {
        message = "Nothing can be activated from this pile now.";
        if (!CanUsePileEffect(pile)) return false;
        primitiveActionQueue.Enqueue(new UsePileEffectCommand(ActivePlayer, pile), origin);
        message = "Effect admitted.";
        return true;
    }

    private CommandResult UsePileEffect(UsePileEffectCommand command, IActionCommandSink followups)
    {
        if (command.Side != ActivePlayer || UsablePileEffect(command.Pile) is not (>= 0 and var at))
            return new(CommandOutcome.Skipped, "The effect can no longer be used.");
        var (card, side, _, _) = pileEffects[at];
        pileEffects.RemoveAt(at);
        followups.ScheduleContinuation(_ => StartMonsterEffect(card, side, CardRegistry.For(card.Id).OnUsedFromPile(ActivationContext(card, side)).GetEnumerator()));
        return new(CommandOutcome.Applied);
    }

    private bool HasPileEffectAtEnd => pileEffects.Exists(waiting => waiting.Turn == Turn && waiting.Side == ActivePlayer);

    // 005A4F00: each one that can still be used, in turn; yes/no 0xFA unless it is used without asking.
    private ActionContinuationStep RunPileEffectsAtEnd(Func<ActionContinuationStep> done)
    {
        int at = pileEffects.FindIndex(waiting => waiting.Turn == Turn && waiting.Side == ActivePlayer);
        if (GameOver || at < 0) return done();
        var (card, side, _, _) = pileEffects[at];
        pileEffects.RemoveAt(at);
        var behavior = CardRegistry.For(card.Id);
        ActionContinuationStep Next() => RunPileEffectsAtEnd(done);
        if (!behavior.CanUseFromPile(ActivationContext(card, side))) return Next();
        ActionContinuationStep Use()
        {
            var steps = behavior.OnUsedFromPile(ActivationContext(card, side)).GetEnumerator();
            return CardEffectShown(card, side) is { } show ? new([show], _ => RunSteps(card, steps, Next)) : RunSteps(card, steps, Next);
        }
        if (behavior.UsedFromPileAtEndPhase) return Use();
        var ask = new Confirm(side);
        return RunSteps(card, ((IEnumerable<EffectStep>)[ask]).GetEnumerator(), () => ask.Accepted ? Use() : Next());
    }

    // 005B8C00: any action taken from the menu in Main Phase 1. Who asked for it does not matter, so that every copy of the duel agrees.
    private void NoteMainPhaseAction(QueuedDuelCommand done)
    {
        if (done.Origin == ActionOrigin.Effect || Phase != DuelPhase.Main || battlePhaseEndedThisTurn) return;
        if (done.Command is DamageCommand or TurnDrawCommand or ResolveCardChoiceCommand or ResolveZoneChoiceCommand or ChangeBattlePhaseCommand or
            EndTurnCommand or AdvanceTurnCommand or LabSpawnCommand or LabMoveCommand or LabCoinResultCommand or LabDiceResultCommand or LabResetSummonCommand) return;
        actedTurn = Turn;
    }
}
