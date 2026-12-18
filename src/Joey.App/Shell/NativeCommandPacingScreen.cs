using Joey.Core;
using Joey.LookAndFeel;

static partial class Game
{
    // A card-moving command lasts at least as long as the original's (NativeCommandPacing): the handler passes around
    // the travel that the App's travel alone does not take.
    static long? pacedSequence;
    static int pacedMinimum, pacedUpdates;
    static readonly PresentationTickClock pacedClock = new();

    static int NativeCommandMinimum(DuelCommand command, bool resolvedSpellDeparture) => command switch
    {
        TurnDrawCommand or DrawCommand => NativeCommandPacing.DrawUpdates,
        DiscardCommand or EndTurnDiscardCommand => NativeCommandPacing.DiscardUpdates,
        DestroyCommand => NativeCommandPacing.DestroyUpdates,
        ShowCardEffectCommand { Source.Zone: DuelZone.Hand } => NativeCommandPacing.HandEffectUseUpdates,
        ShowCardEffectCommand { Source.Zone: DuelZone.Graveyard } show when duel.BelowGraveyardTop(show.Source) =>
            NativeCommandPacing.GraveyardEffectUseUpdates,
        SnapshotBattleRemovalCommand => NativeCommandPacing.BattleRemovalSnapshotUpdates,
        SetCommand { Destination: DuelZone.Monster } => NativeCommandPacing.MonsterSetUpdates,
        SetCommand => NativeCommandPacing.SpellTrapSetUpdates,
        MoveToHandCommand { Source.Zone: DuelZone.Deck } toHand => NativeCommandPacing.DeckToHandUpdates(toHand.Side == ViewPlayer),
        MoveToHandCommand { Source.Zone: DuelZone.Graveyard } toHand =>
            NativeCommandPacing.GraveyardToHandUpdates(toHand.Side == ViewPlayer),
        BanishCommand { Target.Zone: DuelZone.Graveyard or DuelZone.Hand } => NativeCommandPacing.BanishUpdates,
        ReturnSetAsideCommand => NativeCommandPacing.SetAsideReturnUpdates,
        ReturnToDeckCommand => NativeCommandPacing.ReturnToDeckUpdates,
        ReturnToHandCommand { Target.Zone: DuelZone.Monster or DuelZone.SpellTrap } => NativeCommandPacing.FieldToHandUpdates,
        ShuffleFieldCommand => NativeCommandPacing.FieldShuffleUpdates, // Applied only with two or more face-down monsters
        ShuffleHandCommand shuffle when duel.HandFor(shuffle.Side).Count > 0 => NativeCommandPacing.HandShuffleUpdates,
        SendToGraveyardCommand { Target.Zone: DuelZone.Deck } => NativeCommandPacing.DeckToGraveyardUpdates,
        SendToGraveyardCommand when resolvedSpellDeparture => NativeCommandPacing.ResolvedSpellToGraveyardUpdates,
        _ => 0,
    };

    static void BeginCommandPacing(QueuedDuelCommand command, bool resolvedSpellDeparture)
    {
        pacedSequence = command.Sequence;
        pacedMinimum = presentation.Style.PlayAnimations ? NativeCommandMinimum(command.Command, resolvedSpellDeparture) : 0;
        pacedUpdates = 0;
        pacedClock.Reset();
    }

    static void AdvanceCommandPacing(TimeSpan elapsed)
    {
        if (pacedSequence is not null && pacedUpdates < pacedMinimum)
            pacedUpdates += Math.Min(pacedMinimum - pacedUpdates, pacedClock.Advance(elapsed, presentation.Style));
    }

    static bool CommandPacingHolding(QueuedDuelCommand command, CommandResult result) =>
        pacedSequence == command.Sequence && result.Outcome == CommandOutcome.Applied && pacedUpdates < pacedMinimum;

    static void ResetCommandPacing()
    {
        pacedSequence = null;
        pacedMinimum = pacedUpdates = 0;
        pacedClock.Reset();
    }
}
