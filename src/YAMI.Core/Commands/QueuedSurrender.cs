namespace YAMI.Core;

public sealed partial class Duel
{
    /// <summary>The side that gave the duel up, if any.</summary>
    public int? SurrenderedBy { get; private set; }

    /// <summary>The turn player gives the duel up: their Life Points go to 0 at once, as in the original.</summary>
    public bool TryQueueSurrender(out string message, ActionOrigin origin = ActionOrigin.Player)
    {
        message = "Surrender requires an idle duel.";
        if (primitiveActionQueue is not { IsBusy: false } queue || ActionsBlocked) return false;
        queue.Enqueue(new SurrenderCommand(ActivePlayer, Turn), origin);
        message = "Surrendered.";
        return true;
    }

    private CommandResult ExecuteSurrender(SurrenderCommand command)
    {
        if (command.Side != ActivePlayer || command.ExpectedTurn != Turn) return new(CommandOutcome.Rejected, "Not this player's turn.");
        SurrenderedBy = command.Side;
        ChangeLife(command.Side, -Life[command.Side]);
        Winner = 1 - command.Side;
        return new(CommandOutcome.Applied);
    }
}
