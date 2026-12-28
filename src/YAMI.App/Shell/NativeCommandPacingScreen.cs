using YAMI.Core;
using YAMI.LookAndFeel;

static partial class Game
{
    // A card-moving command lasts at least as long as the original's (NativeCommandPacing): the handler passes around
    // the travel that the App's travel alone does not take.
    static long? pacedSequence;
    static DuelCommand? pacedCommand, previousPacedCommand;
    static int pacedMinimum, pacedUpdates;
    static readonly PresentationTickClock pacedClock = new();

    static int NativeCommandMinimum(DuelCommand command, bool resolvedSpellDeparture) => command switch
    {
        TurnDrawCommand or DrawCommand => NativeCommandPacing.DrawUpdates,
        DiscardCommand { DestroyedByEffect: true } => NativeCommandPacing.DestroyUpdates, // Crush Card's hand monsters: 0x79, 7
        EndTurnCommand => NativeCommandPacing.EndNoticeUpdates + NativeCommandPacing.TurnEndPassUpdates,
        EndTurnDiscardCommand => NativeCommandPacing.DiscardUpdates + NativeCommandPacing.TurnEndPassUpdates,
        SendToGraveyardCommand { Target.Zone: DuelZone.Hand or DuelZone.Deck, Cause: RemovalCause.EffectDestruction } => NativeCommandPacing.DestroyUpdates,
        // Fusion and Ritual materials and Tributes from the hand: the same 0x8E as a discard.
        DiscardCommand or TributeCommand { Target.Zone: DuelZone.Hand } or
            SendToGraveyardCommand { Target.Zone: DuelZone.Hand, Cause: RemovalCause.FusionMaterial } => NativeCommandPacing.DiscardUpdates,
        DestroyCommand => NativeCommandPacing.DestroyUpdates,
        ShowCardEffectCommand { Source.Zone: DuelZone.Hand, BeforeDiscard: false } => NativeCommandPacing.HandEffectUseUpdates,
        ShowCardEffectCommand { Source.Zone: DuelZone.Hand } => NativeActivationTimeline.QueueUpdates, // Kuriboh: the plain 20
        ShowCardEffectCommand { Source.Zone: DuelZone.Graveyard } show when duel.BelowGraveyardTop(show.Source) =>
            NativeCommandPacing.GraveyardEffectUseUpdates,
        SnapshotBattleRemovalCommand => NativeCommandPacing.BattleRemovalSnapshotUpdates,
        ChangeBattlePhaseCommand { EnterBattle: false } => NativeCommandPacing.LeaveBattleUpdates,
        SummonCommand { Defense: false } => NativeCommandPacing.NormalSummonUpdates,
        SetCommand { Destination: DuelZone.Monster } => NativeCommandPacing.MonsterSetUpdates,
        SetCommand => NativeCommandPacing.SpellTrapSetUpdates,
        MoveToHandCommand { Source.Zone: DuelZone.Deck } toHand => NativeCommandPacing.DeckToHandUpdates(toHand.Side == ViewPlayer),
        MoveToHandCommand { Source.Zone: DuelZone.Graveyard } toHand =>
            NativeCommandPacing.GraveyardToHandUpdates(toHand.Side == ViewPlayer),
        BanishCommand { Target.Zone: DuelZone.Graveyard or DuelZone.Hand } or SetAsideFromHandCommand => NativeCommandPacing.BanishUpdates,
        ReturnSetAsideCommand or ReturnHeldMonsterCommand => NativeCommandPacing.SetAsideReturnUpdates,
        BecomeEquipCardCommand { Source.Zone: DuelZone.Graveyard } => NativeCommandPacing.GraveyardEquipUpdates,
        LinkEquipmentCommand => NativeCommandPacing.EquipLinkUpdates,
        PickRandomFromHandCommand => NativeCommandPacing.RandomHandPickUpdates,
        ReturnToDeckCommand => NativeCommandPacing.ReturnToDeckUpdates,
        ReturnToHandCommand { Target.Zone: DuelZone.Monster or DuelZone.SpellTrap } => NativeCommandPacing.FieldToHandUpdates,
        ShuffleFieldCommand => NativeCommandPacing.FieldShuffleUpdates, // Applied only with two or more face-down monsters
        // One card left: 0xC6 ends at once (replaycomrelinquishe seq 184, 2 updates), like the field shuffle with fewer than two.
        ShuffleHandCommand shuffle when duel.HandFor(shuffle.Side).Count > 1 => NativeCommandPacing.HandShuffleUpdates,
        // 0x62 sends N cards in one call: 13 + 11 per further card (3 → 35, 5 → 57). The engine sends them one by one.
        SendToGraveyardCommand { Target.Zone: DuelZone.Deck } milled =>
            previousPacedCommand is SendToGraveyardCommand { Target.Zone: DuelZone.Deck } before && before.Target.Side == milled.Target.Side
                ? NativeCommandPacing.DeckToGraveyardNextUpdates : NativeCommandPacing.DeckToGraveyardUpdates,
        SendToGraveyardCommand when resolvedSpellDeparture => NativeCommandPacing.ResolvedSpellToGraveyardUpdates,
        // Crush Card (replaycomrelinquishe Wx9njs): every card drawn is shown (0x75, 1) and turned in the hand (0x1F); its
        // notice before a turn draw is held by DuelPhaseScreen.
        // 0x73 notice: once before effect draws watched by Crush Card (relinquished seq 444, Wx9njs 154), and Graverobber before its damage.
        AutomaticEffectNoticeCommand => NativeCommandPacing.AutomaticEffectNoticeUpdates,
        ShowLinkNegatedCommand => NativeCommandPacing.LinkNegatedUpdates, // only the wait; the 0xB1 mark is not drawn yet
        RevealHandCardCommand { Target.Zone: DuelZone.Hand } reveal => NativeCommandPacing.HandCardShownUpdates(reveal.Side == ViewPlayer),
        // 0x0D (16), 0x0D (17) and 0xE6 with no Tribute, one update each, before every untributed Normal Summon's 0xCE.
        _ when duel.TryDescribeTributeSummon(command, out _, out int tributes) && tributes == 0 => NativeCommandPacing.NormalSummonPreludeUpdates,
        _ => 0,
    };

    static void BeginCommandPacing(QueuedDuelCommand command, bool resolvedSpellDeparture)
    {
        previousPacedCommand = pacedCommand;
        pacedCommand = command.Command;
        pacedSequence = command.Sequence;
        pacedMinimum = presentation.Style.PlayAnimations ? NativeCommandMinimum(command.Command, resolvedSpellDeparture) : 0;
        pacedUpdates = 0;
        pacedClock.Reset();
        BeginAutomaticNotice(command.Command switch
        {
            AutomaticEffectNoticeCommand notice => notice.Card,
            ReturnSetAsideCommand back => duel.SetAsideReturnedBy(back.Side),
            ReturnHeldMonsterCommand back => duel.HeldMonsterReturnedBy(back.Side),
            _ => null,
        });
    }

    static void AdvanceCommandPacing(TimeSpan elapsed)
    {
        AdvanceAutomaticNotice(elapsed);
        if (pacedSequence is not null && pacedUpdates < pacedMinimum)
            pacedUpdates += Math.Min(pacedMinimum - pacedUpdates, pacedClock.Advance(elapsed, presentation.Style));
    }

    static bool CommandPacingHolding(QueuedDuelCommand command, CommandResult result)
    {
        // Leaving the Battle Phase with end-of-battle effects (Goblin Attack Force): only 0x0C and 0x56 come before them;
        // 0x0D and the 0x54 notice follow with the phase's own end (exodia2 tMUWbh 577-584).
        if (pacedSequence == command.Sequence && command.Command is ChangeBattlePhaseCommand { EnterBattle: false } && !duel.IsMainPhase2)
            pacedMinimum = Math.Min(pacedMinimum, NativeCommandPacing.BattleEndPassUpdates);
        // End Phase discards: each 0x8E (11) follows the last at once; the App starts the next one from a continuation, a
        // pass later (chainlink bsooYP 611-620, 10 discards 11 apart): one that is not the last holds 10.
        if (pacedSequence == command.Sequence && command.Command is EndTurnDiscardCommand && duel.PendingEndDiscards > 0)
            pacedMinimum = Math.Min(pacedMinimum, NativeCommandPacing.DiscardUpdates - 1);
        // Discards still to come: 0x02 is not next, the last discard holds it.
        if (pacedSequence == command.Sequence && command.Command is EndTurnCommand && duel.PendingEndDiscards > 0)
            pacedMinimum = 0;
        return pacedSequence == command.Sequence && result.Outcome == CommandOutcome.Applied && pacedUpdates < pacedMinimum;
    }

    static void ResetCommandPacing()
    {
        pacedSequence = null;
        pacedCommand = previousPacedCommand = null;
        StopAutomaticNotice();
        pacedMinimum = pacedUpdates = 0;
        pacedClock.Reset();
    }
}
