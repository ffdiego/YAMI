using YAMI.Core;
using YAMI.LookAndFeel;
using Raylib_cs;

static partial class Game
{
    static ActionQueue? queuedDuel;
    static CardTarget? queuedPreviewSource;
    static SpellDeparture? queuedSpellDeparture;

    abstract record ActionVisualSnapshot;
    sealed record ActionPreview(DuelActionPresentation Action, Rectangle? Origin, ActionOrigin CommandOrigin,
        bool SourceFaceDown, DuelCommand? Command = null) : ActionVisualSnapshot;
    sealed record DeckBreak(int Side, Card Card) : ActionVisualSnapshot;
    sealed record SpellDeparture(CardTarget Source, Card Card, CardTravelPose Pose) : ActionVisualSnapshot;

    sealed class AppActionPresentationGate : ICommandPresentationGate
    {
        private readonly ActiveCommandPresentation<ActionVisualSnapshot> active = new();
        private int startedTurn;

        // Draw has its own batch. A committed turn advance must release the
        // queue before the new turn can admit that batch; a continuation left
        // by the old turn's batch (an End Phase discard) still runs, or the
        // phase presentation, which waits for an idle queue, never starts.
        // A command admitted before the turn advanced (a field removal finished after an End Phase choice) is also
        // part of the old turn's batch: holding it would deadlock with the Draw notice, which waits for an idle queue
        // (online Fast run, 17/12/2026: ResolveCardChoice, Destroy, EndTurn, AdvanceTurn, FinishFieldRemoval).
        private bool WaitingForPhase => PhaseBusy && !queuedTurnDraw &&
            (startedTurn == duel.Turn || active.Sequence is null && queuedDuel?.PendingCount != 0 && !LeftoverPending);
        // The last command to start before the turn changed was the turn advance; what was admitted by then is the old
        // turn's batch.
        private bool LeftoverPending => startedTurn != duel.Turn && lastStartedSequence < admittedAtLastStart;
        private long lastStartedSequence, admittedAtLastStart;

        public bool CanAdvance => !visualReviewPaused && !MotionBusy && !WaitingForPhase;

        public void OnStarting(QueuedDuelCommand command)
        {
            // O07: the server's cues are keyed by the command that asked.
            if (persona is CuedPersona cued) cued.Current = command.Sequence;
            bool leftover = startedTurn != duel.Turn && command.Sequence <= admittedAtLastStart;
            lastStartedSequence = command.Sequence;
            if (!leftover)
            {
                startedTurn = duel.Turn;
                admittedAtLastStart = queuedDuel?.Trace.Where(e => e.Stage == ActionTraceStage.Admitted)
                    .Select(e => e.Entry.Sequence).DefaultIfEmpty(0).Max() ?? 0;
            }
            SettleLifeDrainUnblocked();
            commandCardEffects.Begin(command.Sequence);
            // Native 0x51 (00404920): the Standby notice opens inside the draw batch and holds it like a phase command.
            if (command.Command is BeginStandbyPhaseCommand && LivePhasePresentation && displayedPhase == DuelPhaseDisplay.Draw)
                ShowPhase(DuelPhaseDisplay.Standby);
            positionCommandRunning = command.Command is FlipCommand or ChangePositionCommand or RevealFaceUpAttackCommand or GoblinAttackForceDefenseCommand or RevealBattleDefenderCommand;
            battleRevealRunning = command.Command is RevealBattleDefenderCommand;
            if (command.Command is FlipCommand flipSummon) BeginFlipSummonReaction(flipSummon);
            if (command.Command is ChangePositionCommand positionChange) BeginPositionChangeReaction(positionChange);
            if (command.Command is DestroyCommand { Banish: false } destroy) BeginDestroyedMonsterReaction(destroy); // 0x79 only
            BeginTributeSummonReaction(command.Command);
            if (command.Command is DamageCommand damage) BeginDamageReaction(damage);
            if (command.Command is DamageCommand { Unlogged: true } unlogged) lifeDrainUnblocked[unlogged.Side] = true;
            if (command.Command is RevealBattleDefenderCommand attacked) KeepDefenderHidden(attacked);
            if (command.Command is DeclareTargetedAttackCommand or DeclareDirectAttackCommand) AimBattle(command.Command);
            if (command.Command is RevealDeckTopCommand reveal) BeginDeckTopReveal(reveal.Side, reveal.TurnBack);
            if (command.Command is RevealSetCardCommand setReveal) BeginSetCardReveal(setReveal);
            if (command.Command is ShuffleHandCommand handShuffled) BeginHandShuffle(handShuffled);
            if (command.Command is AddCounterCommand) BeginCounterAnimation();
            if (command.Command is PauseCommand pause) BeginPause(pause.Updates);
            // A card picked from a Graveyard in the selection window (Spear Cretin, Monster Reborn, The Shallow Grave);
            // a summon without a choice (Time Machine, Revival Jam) has no 0xDF/0x08.
            if (command.Command is ResolveZoneChoiceCommand picked)
                foreach (var target in picked.Targets.Where(target => target.Zone == DuelZone.Graveyard))
                    QueueCardEffect(new GraveyardPick(target.Side), GraveyardPick.Updates);
            // Native 0x08 (00404460) after an effect's use: the picked field card is pointed at; 17 updates in every jam
            // BMbYGj sample (B = the zone), 15/24 in chainlink oWe014.
            if (command.Command is ResolveCardChoiceCommand { Target: { Zone: DuelZone.Monster or DuelZone.SpellTrap or DuelZone.FieldSpell } pointed })
            {
                BeginPause(NativeFieldPickUpdates - 1);
                BeginFieldPointer(pointed);
            }
            // The zones an effect blocks (Ground Collapse) are pointed at one by one, a 0x08 each: 15 in both chainlink
            // -speedy (bsooYP) samples; the pointer is drawn by DuelZoneCollapsePresentation.
            if (command.Command is BlockZonesCommand { Zones.Length: > 0 } blocked)
            {
                BeginPause(NativeBlockedZoneUpdates * blocked.Zones.Length - 1);
                BeginZoneCollapsePointer(blocked);
            }
            if (command.Command is ShowChainLinksCommand show) BeginChainLinks(show);
            else if (command.Command is ReleaseChainLinkCommand release) ReleaseChainLink(release);
            if (command.Command is SendToGraveyardCommand spend &&
                queuedSpellDeparture is { } departure && departure.Source == spend.Target)
            {
                BeginCommandPacing(command, resolvedSpellDeparture: true);
                active.Capture(command.Sequence, departure);
                return;
            }
            // Native 0x8F (00409240): every resolved Spell/Trap travels from its zone to the Graveyard, not only a
            // Spell activated from the hand (a Set Trap, a revealed Set Spell). A card sent to the Deck instead (Bait
            // Doll) finds no Graveyard arrival in BeginActionVisual: Duel.CardLeftField shows its travel.
            if (command.Command is SendToGraveyardCommand { Target.Zone: DuelZone.SpellTrap } resolved &&
                presentation.Style.PlayAnimations && ResolvedSpellDeparture(resolved.Target) is { } fromZone)
            {
                BeginCommandPacing(command, resolvedSpellDeparture: true);
                active.Capture(command.Sequence, fromZone);
                return;
            }
            BeginCommandPacing(command, resolvedSpellDeparture: false);
            if (command.Command is SendToGraveyardCommand { Target.Zone: DuelZone.Deck } milled && presentation.Style.PlayAnimations &&
                DeckTopDeparture(milled.Target) is { } fromDeck)
            {
                active.Capture(command.Sequence, milled.Cause == RemovalCause.EffectDestruction ? new DeckBreak(milled.Target.Side, fromDeck.Card) : fromDeck);
                return;
            }
            var description = duel.DescribeActionPresentation(command.Command);
            Rectangle? origin = null;
            if (description is { Source.Zone: DuelZone.Hand } hand)
                origin = hand.Source.Side == ViewPlayer ? HandBounds(hand.SourceIndex)
                    : CpuHandBounds(hand.SourceIndex, duel.HandFor(hand.Source.Side).Count);
            // Preserve the face before the command mutates or consumes the source.
            bool sourceFaceDown = PersonaTriggers.SourceFaceDown(duel, description);
            active.Capture(command.Sequence, description is null ? null :
                new ActionPreview(description, origin, description.DeclarationOrigin ?? command.Origin, sourceFaceDown,
                    command.Command));
        }

        public bool CanComplete(QueuedDuelCommand command, CommandResult result)
        {
            if (!ChainCommandSettled(command.Command)) return false;
            if (!active.TryRelease(command.Sequence, result.Outcome == CommandOutcome.Applied,
                BeginActionVisual, () => MotionBusy || WaitingForPhase || BattleResultHolding(command, result) ||
                command.Command is BeginStandbyPhaseCommand && PhaseNoticeHolding ||
                CommandPacingHolding(command, result))) return false;
            commandCardEffects.Release(command.Sequence);
            if (queuedTurnDraw && command.Command is TurnDrawCommand)
            {
                message = result.Detail.Length != 0 ? result.Detail :
                    duel.ExodiaWinner == command.Command.Side ? "Exodia complete: all five Forbidden One pieces in hand." : "Drew one card.";
                ClearDuelSelection();
            }
            return true;
        }
    }

    static SpellDeparture? ResolvedSpellDeparture(CardTarget target)
    {
        for (int zone = 0; zone < 5; zone++)
        {
            if (!duel.TryCaptureCardTarget(target.Side, DuelZone.SpellTrap, zone, out var at) || at != target ||
                duel.Spells[target.Side, zone] is not { } card) continue;
            var bounds = ZoneBounds(target.Side, zone, true);
            return new(target, card, new(DuelCardLayout.BoardPortrait(DuelCardLayout.FrameCenter(ToCardBounds(bounds))),
                target.Side == ViewPlayer ? 0 : 256, FaceDown: duel.SpellFaceDown[target.Side, zone]));
        }
        return null;
    }

    /// <summary>Native 0x62 (00571FC0): each card asks 0040CDB0 for its own travel from the Deck (0x801A: face-up from the start, unlike the
    /// 0x1A of a draw) to the Graveyard.</summary>
    static SpellDeparture? DeckTopDeparture(CardTarget target)
    {
        int count = duel.DeckCount(target.Side);
        for (int index = 0; index < count; index++)
            if (duel.TryCaptureCardTarget(target.Side, DuelZone.Deck, index, out var at) && at == target)
                return new(target, duel.DeckSnapshot(target.Side)[index],
                    new(PileTravelBounds(NativeDuelLayout.DeckBounds(target.Side == ViewPlayer), VisibleDeckCount(target.Side)), target.Side == ViewPlayer ? 0 : 256, FaceDown: false));
        return null;
    }

    static void BeginActionVisual(ActionVisualSnapshot snapshot)
    {
        if (snapshot is DeckBreak broken)
        {
            QueueDeckBreak(broken.Side, broken.Card);
            return;
        }
        if (snapshot is SpellDeparture departure)
        {
            int owner = departure.Source.Side;
            var graveyard = duel.Graveyard(owner);
            if (!duel.TryCaptureCardTarget(owner, DuelZone.Graveyard, graveyard.Count - 1, out var arrival) ||
                arrival.Occurrence != departure.Source.Occurrence) return;

            // The arrival is already in the Core Graveyard: land on the pile as it is shown.
            var pile = PileTravelBounds(NativeDuelLayout.GraveBounds(owner == ViewPlayer),
                Math.Max(0, VisibleGraveCount(owner) - 1));
            var destination = new CardTravelPose(pile, departure.Pose.AngleIndex, FaceDown: false);
            QueueCardEffect(new GraveyardTravel(departure.Card, departure.Pose, destination, owner),
                NativePlacementTravel.DescriptorCommitUpdates);
            queuedSpellDeparture = null;
            return;
        }

        var preview = (ActionPreview)snapshot;
        var a = preview.Action;
        int side = a.Source.Side, slot = a.DestinationSlot;
        bool near = side == ViewPlayer;
        switch (a.Kind)
        {
            case ActionPresentationKind.DirectAttack:
            case ActionPresentationKind.TargetedAttack:
                // Player input follows the existing click-based aiming rule.
                BeginAttackCue(side, a.SourceIndex, slot,
                    alreadyAimed: preview.CommandOrigin == ActionOrigin.Player ? null : false);
                break;
            case ActionPresentationKind.Activate:
                // Producer has emitted followups, but no source movement or
                // damage/destruction yet. Show the existing travel + glow.
                queuedPreviewSource = presentation.Style.PlayAnimations ? a.Source : null;
                Rectangle zone = a.Destination == DuelZone.FieldSpell
                    ? FieldZoneBounds(side) : ZoneBounds(side, slot, true);
                BeginCardActivation(a.Card, zone, preview.Origin, near,
                    revealFromField: preview.SourceFaceDown);
                queuedSpellDeparture = presentation.Style.PlayAnimations && a.Card.ClassCode == 22 &&
                    a.Destination == DuelZone.SpellTrap && a.Source.Zone is DuelZone.Hand or DuelZone.SpellTrap
                    ? new(a.Source, a.Card, new(
                        DuelCardLayout.BoardPortrait(DuelCardLayout.FrameCenter(ToCardBounds(zone))),
                        near ? 0 : 256, FaceDown: false))
                    : null;
                BeginLiveActivationReaction(a, preview.SourceFaceDown);
                break;
            case ActionPresentationKind.Summon:
            case ActionPresentationKind.Set:
                bool set = a.Kind == ActionPresentationKind.Set;
                bool field = a.Destination == DuelZone.FieldSpell;
                bool spell = field || a.Destination == DuelZone.SpellTrap;
                ShowPlayedCardDetail(a.Card, hiddenFromPlayer: !near && set);
                if (preview.Origin is { } from)
                {
                    handLayouts[side].RemoveAt(a.SourceIndex);
                    BeginFlight(a.Card, side, slot, from, spell, set, field, defense: !spell && duel.DefensePosition[side, slot]);
                    if (PersonaTriggers.SetReacts(a)) BeginLiveSetReaction(a);
                    if (set) QueueSetEffect(side, slot, spell, field);
                    else QueueNormalSummonEffect(a.Card, side, slot);
                }
                break;
            case ActionPresentationKind.Flip when a.Source.Zone == DuelZone.Graveyard:
                // A Graveyard card's effect glows on the pile, with that card shown on top
                // (maintainer's report of the original: Sangan, Witch, Revival Jam).
                ShowActivatedDetail(a.Card);
                graveyardGlowTop[side] = a.Card;
                var pileTop = DuelCardLayout.FrameCenter(PileTravelBounds(NativeDuelLayout.GraveBounds(near),
                    Math.Max(1, VisibleGraveCount(side))));
                BeginSpellActivation(pileTop.X, pileTop.Y, category: 1);
                break;
            case ActionPresentationKind.Show:
                // Native 0x75 (00407120) puts the card in the detail panel; 0xF1 then waits 0xF updates.
                ShowPlayedCardDetail(a.Card);
                BeginFieldShowHold();
                break;
            case ActionPresentationKind.Flip when a.Source.Zone is DuelZone.SpellTrap or DuelZone.FieldSpell:
                // A face-up Spell/Trap that triggers (native 0x72 at the card's place: Appropriate, Card of Safe Return).
                // 00406B20 passes the card's index to 00450260, so the glow takes the Spell/Trap colour of an activation.
                ShowActivatedDetail(a.Card);
                var zoneCenter = DuelCardLayout.FrameCenter(ToCardBounds(a.Source.Zone == DuelZone.FieldSpell
                    ? FieldZoneBounds(side) : ZoneBounds(side, slot, true)));
                BeginSpellActivation(zoneCenter.X, zoneCenter.Y, category: 0);
                break;
            case ActionPresentationKind.Flip when a.Source.Zone == DuelZone.Hand:
                // Native 0x72 of a hand card (a drawn Parasite Paracide): the card comes out of the hand to be used.
                // The detail panel shows it; its 36 updates are held by NativeCommandPacing.HandEffectUseUpdates.
                // The hand card's own travel is not drawn yet.
                ShowActivatedDetail(a.Card);
                break;
            case ActionPresentationKind.Flip:
            {
                ShowActivatedDetail(a.Card);
                bool flipSummon = preview.Command is FlipCommand;
                bool flipEffect = PersonaTriggers.FlipEffectReacts(duel, a, preview.Command, out bool battleFlip);
                void Glow()
                {
                    // Native 0xAD (00407440 -> 00403C80 -> 00403770) reacts before the FLIP effect's use (0x72);
                    // the glow waits for the reaction (AdvanceLiveActivationReaction) and is hidden meanwhile.
                    if (flipEffect) BeginFlipEffectReaction(side, battle: battleFlip);
                    BeginMonsterActivation(side, slot);
                }
                if (flipSummon && presentation.Style.PlayAnimations)
                {
                    // Native 0x6F after the flip (0x7F): the summon effect of 0044F9F0 (33 updates), as after a Normal
                    // Summon, then 0xAD/0x72. The glow starts once that effect ends (jam capture BMbYGj).
                    // The visual starts with the command, under the 0xE6 voice: wait for the voice and the flip pose.
                    deferredFlipGlow = () =>
                    {
                        QueueNormalSummonEffect(a.Card, side, slot);
                        // 0xAD/0x72 only come for a FLIP effect: a plain Flip Summon ends after 0x6F (chainlink
                        // oWe014, card 800: 0xE6 31, 0x7F 12, 0x6F 34, 0x92/0x0E).
                        deferredFlipGlow = flipEffect ? Glow : null;
                    };
                }
                else Glow();
                break;
            }
        }
    }

    /// <summary>Native 0x75 (00407120: the card in the detail panel), 0x20 (0040AE80 with B=13, the Deck pile: card_open
    /// through 0044EF40(6) and the pile's top card turns over, 9 updates) and 0xF1 (0040BA20: wait 30, 31 updates).
    /// The pile's own turn-over is not drawn yet (its geometry is not ported): the panel shows the card meanwhile.</summary>
    static void BeginDeckTopReveal(int side, bool turnBack)
    {
        var deck = duel.DeckSnapshot(side);
        if (!presentation.Style.PlayAnimations || deck.Count == 0) return;
        // TurnBack (Drill Bug): no 0x75, so the panel keeps the card it shows; the second 0x20's card_open is not played.
        if (!turnBack) ShowPlayedCardDetail(deck[0]);
        PlayDuelSound(DuelSoundCue.CardOpen);
        if (!FieldPoseBusy) fieldPoseClock.Reset();
        // Shown (0x75, 1), turned (0x20, 9) and held (0xF1, 31): 41 in all 60 samples of the probes (Cyber Jar, Morphing Jar #2 and other
        // deck-top reveals in esgota-cartas, perdi, chainlink, relinquished and esgota-cartas-2).
        fieldShowHold = turnBack ? 9 + 16 + 9 : 1 + 9 + 31;
    }

    /// <summary>Bait Doll's look at a Set card: 0x80 (00407E60 turns it face-up through 0040CD70, card_open.wav; 12),
    /// 0x75 (1) and 0xF1 15 (16), then 0x80 again (12) when it is turned back (perdi-por-cartas RznMX1, 4 samples).
    /// The card's turn in its zone is not drawn, and the second card_open is not played.</summary>
    static void BeginSetCardReveal(RevealSetCardCommand reveal)
    {
        if (!presentation.Style.PlayAnimations || duel.CardOfOccurrence(reveal.Target.Occurrence) is not { } card) return;
        ShowPlayedCardDetail(card);
        PlayDuelSound(DuelSoundCue.CardOpen);
        BeginSetCardTurn(reveal, card);
        BeginPause(!reveal.Waits ? NativePositionCommandUpdates : NativePositionCommandUpdates + 1 + NativeShowWaitUpdates + 1 + (reveal.TurnBack ? NativePositionCommandUpdates : 0) - 1);
    }

    /// <summary>Native 0x8B (0040B270): the card's status object enters state 3 at 0x200 and the opcode waits until no
    /// field object is busy (0041D050). Observed 33 updates per Swords of Revealing Light count (chainlink oWe014, three
    /// End Phases). The status icon itself is not drawn.</summary>
    /// <summary>Native 0xF1 (0040BA20): measured N + 1 updates for a pause of N (30 → 31 in the chainlink).</summary>
    const int NativeFieldPickUpdates = 17, NativeBlockedZoneUpdates = 15;

    static void BeginPause(int updates)
    {
        if (!presentation.Style.PlayAnimations) return;
        if (!FieldPoseBusy) fieldPoseClock.Reset();
        fieldShowHold = Math.Max(fieldShowHold, updates + 1);
    }

    static void BeginCounterAnimation()
    {
        if (!presentation.Style.PlayAnimations) return;
        if (!FieldPoseBusy) fieldPoseClock.Reset();
        fieldShowHold = Math.Max(fieldShowHold, 33);
    }

    // The FLIP glow (and its 0xAD reaction) waiting for the Flip Summon's 0x6F effect.
    static Action? deferredFlipGlow;

    static void AdvanceDeferredFlipGlow()
    {
        if (deferredFlipGlow is not { } glow || CardEffectsBusy || liveReaction is not null || FieldPoseBusy) return;
        deferredFlipGlow = null;
        glow();
    }

    static bool IsQueuedPreviewCard(int side, int index) =>
        queuedPreviewSource is { } source && source.Side == side && source.Zone == DuelZone.Hand &&
        duel.TryCaptureCardTarget(side, DuelZone.Hand, index, out var current) && source == current;

    static bool IsQueuedFixedSpell(Card card) => Duel.SupportsQueuedFixedSpell(card);

    static bool TryQueuedFixedSpell(DuelZone zone, int index, out string result) =>
        duel.Submit(new ActivationIntent(index, zone == DuelZone.SpellTrap), out result);

    static void AdvanceQueuedDuel()
    {
        // Online the match client drives the queue, also while it is idle: the server's messages arrive then.
        if (online is not null)
        {
            if (!visualReviewPaused && !cpuBlocked) AdvanceOnlineDuel();
            return;
        }
        if (queuedDuel is not { IsBusy: true } queue || visualReviewPaused || cpuBlocked) return;
        try
        {
            // Only one scheduler passage per frame; the Core never reads time.
            AnswerQueuedDecision(queue);
            queue.Tick();
            if (!queue.IsBusy) QueuedDuelSettled();
        }
        catch (InvalidOperationException ex)
        {
            cpuBlocked = true;
            message = "Queued action fault: " + ex.Message;
        }
    }

    static void QueuedDuelSettled()
    {
        queuedPreviewSource = null;
        queuedSpellDeparture = null;
        queuedTurnDraw = false;
    }

    /// <summary>The CPU's answers, and the human's automatic ones (right button held, prompts off). Online only for
    /// a decision of the local seat, once the server has confirmed everything before it.</summary>
    static void AnswerQueuedDecision(ActionQueue queue)
    {
        if (labSession is null && !ConsoleCapturesInput && queue.PendingDecision is { } request &&
            (online is not { } match || request.Owner == match.Side && OnlineInputOpen))
        {
            if (watching is { } replay) { AdvanceReplay(replay); return; }
            // Original UI: holding the right mouse button skips the activation prompt (answers no).
            bool skipActivation = request.Kind == EffectDecisionKind.ActivateCard &&
                !ConsoleCapturesInput && ButtonDown(MouseButton.Right);
            bool cpuOwned = CpuPlaying(request.Owner) is not null;
            var cpuDecision = cpuOwned ? CpuDuelController.DecideActivation(duel, request) : default;
            EffectDecisionAnswer? answer = cpuOwned
                ? cpuDecision.Answer
                : skipActivation ? EffectDecisionAnswer.Decline
                : EffectDecisionPolicies.Choose(optionalEffectPrompts, request,
                    effect => effect.Kind == EffectDecisionKind.OptionalEffect
                        ? EffectDecisionAnswer.Accept : EffectDecisionAnswer.Decline);
            if (answer is { } choice) duel.Submit(new DecisionIntent(request.Id, choice, cpuOwned ? cpuDecision.Choice : null), out _,
                cpuOwned ? ActionOrigin.Cpu : ActionOrigin.Player);
        }
    }
}
