using YAMI.Core;
using YAMI.LookAndFeel;
using Raylib_cs;

static partial class Game
{
    enum DuelPhaseDisplay { Draw, Standby, Main1, Battle, Main2, End }

    static readonly PresentationTickClock phaseClock = new();
    static DuelPhaseDisplay displayedPhase;
    static int displayedTurn, phaseUpdates;
    static int turnFlipElapsed;
    static bool drawNoticePending;
    static bool queuedTurnDraw;
    // A replay-timing run (replayFrameElapsed set) plays the live phase presentation (banners, turn flip) while the
    // replay stays the only command producer: at the Draw banner it waits for the replay's own turn draw.
    static bool replayTurnDrawDue;
    // The turn draw follows the Draw notice's hold, as the original's 0x61 follows 0x50.
    static bool turnDrawDue;
    static bool LivePhasePresentation => labSession is null || OriginalReplayRuns;
    static bool ReplayOwnsCommands => labSession is not null && OriginalReplayRuns;
    /// <summary>An original replay plays, timed by the harness or watched in Replay Mode.</summary>
    static bool OriginalReplayRuns => replayFrameElapsed is not null || originalReplay is not null;
    // The turn draw comes from outside this App: from the replay, or online from the remote seat (O04). The Draw
    // banner then waits for that draw to be admitted, as for a replay.
    static bool TurnDrawFromOutside => ReplayOwnsCommands || online is { } match && duel.ActivePlayer != match.Side;
    static bool ReplayTurnDrawAdmitted()
    {
        if (queuedDuel is not { IsBusy: true } queue) return false;
        var trace = queue.Trace;
        for (int i = trace.Count - 1; i >= 0; i--)
            if (trace[i].Entry.Command is TurnDrawCommand draw)
                return draw.ExpectedTurn == duel.Turn && trace[i].Stage == ActionTraceStage.Admitted;
        return false;
    }
    static NativeTurnNoticePlan? turnNoticePlan;
    // Blue is the near side's turn (00480BC0 compares the side with (~00A54E5C)&1). The panel keeps side 0 as its
    // reference in the local two-player view; Replay Mode (the timing run) looks from side 1.
    static int PanelPerspective => HotSeat ? 0 : ViewPlayer;
    /// <summary>Whoever goes first plays the odd turns.</summary>
    static int SideOfTurn(int turn) => (turn - 1 + duel.FirstPlayer) & 1;
    static bool RedPhaseSide => displayedTurn != 0 && SideOfTurn(displayedTurn) != PanelPerspective;
    static bool TurnFlipping => drawNoticePending && turnFlipElapsed < NativePhaseTurnFlip.Updates;
    // The notice keeps fading after its hold, but no longer holds the duel (004812B0).
    static int? watchedDrawNoticeLeft;
    static readonly PresentationTickClock watchedDrawNoticeClock = new();
    static bool PhaseNoticeHolding => phaseUpdates > 0 && PhaseNoticeElapsed < NativePhaseNotice.HoldUpdates(displayedPhase == DuelPhaseDisplay.Battle);
    static int PhaseNoticeElapsed => (displayedPhase == DuelPhaseDisplay.Battle ? NativePhaseNotice.BattleUpdates : NativePhaseNotice.StandardUpdates) - phaseUpdates;
    // The phase display only waits for the queue (no banner hold, turn flip or turn draw still due): a decision the
    // queue is waiting on, such as the turn-start "activate a card?" offer, is shown over it, as the original asks it
    // with DP lit (Proton capture, 10/12/2026). Without this both waited on each other.
    static bool PhaseWaitsOnQueue => !PhaseNoticeHolding && !TurnFlipping && !drawNoticePending && !turnDrawDue;
    static bool PhaseBusy => !duel.GameOver && (PhaseNoticeHolding || turnDrawDue ||
        drawNoticePending || displayedTurn != duel.Turn || displayedPhase is DuelPhaseDisplay.Draw or DuelPhaseDisplay.Standby ||
        LivePhasePresentation && queuedDuel is not null && displayedPhase != LogicalPhase());

    static void ResetDuelPhases()
    {
        yesNoDialog = null;
        coinCallDialog = null;
        responseTrapChoice = null;
        displayedTurn = 0;
        displayedPhase = DuelPhaseDisplay.Draw;
        phaseUpdates = 0;
        turnFlipElapsed = NativePhaseTurnFlip.Updates;
        drawNoticePending = queuedTurnDraw = replayTurnDrawDue = turnDrawDue = false;
        watchedDrawNoticeLeft = null;
        turnNoticePlan = null;
        phaseClock.Reset();
    }

    static void ShowPhase(DuelPhaseDisplay phase)
    {
        if(phase==DuelPhaseDisplay.Battle && displayedPhase!=phase)PlayDuelSound(DuelSoundCue.BattlePhase);
        displayedPhase = phase;
        phaseUpdates = presentation.Style.PlayAnimations
            ? phase == DuelPhaseDisplay.Battle ? NativePhaseNotice.BattleUpdates : NativePhaseNotice.StandardUpdates
            : 0;
        phaseClock.Reset();
    }

    static DuelPhaseDisplay LogicalPhase() => duel.Phase switch
    {
        DuelPhase.Battle => DuelPhaseDisplay.Battle,
        DuelPhase.End => DuelPhaseDisplay.End,
        _ => duel.IsMainPhase2 ? DuelPhaseDisplay.Main2 : DuelPhaseDisplay.Main1
    };

    static void AdvanceDuelPhases(TimeSpan elapsed)
    {
        // A laboratory starts from an explicit checkpoint, often with an empty
        // deck. Presentation must not become a second command producer.
        // Until A07 owns phase transitions, mirror the logical phase only.
        if (!LivePhasePresentation)
        {
            displayedTurn = duel.Turn;
            displayedPhase = LogicalPhase();
            phaseUpdates = 0;
            drawNoticePending = turnDrawDue = false;
            turnNoticePlan = null;
            turnFlipElapsed = NativePhaseTurnFlip.Updates;
            return;
        }
        if (TurnFlipping)
        {
            int updates = phaseClock.Advance(elapsed, presentation.Style);
            turnFlipElapsed += Math.Min(updates, NativePhaseTurnFlip.Updates - turnFlipElapsed);
            if (TurnFlipping) return;
        }
        if (replayTurnDrawDue)
        {
            // The Draw banner holds until the replay issues the turn draw; from then on it is the live queued draw.
            if (!ReplayTurnDrawAdmitted()) return;
            replayTurnDrawDue = false;
            queuedTurnDraw = true;
        }
        if (phaseUpdates > 0)
            phaseUpdates = Math.Max(0, phaseUpdates - phaseClock.Advance(elapsed, presentation.Style));
        if (MotionBusy || PhaseNoticeHolding || duel.GameOver || queuedTurnDraw) return;

        if (displayedTurn != duel.Turn)
        {
            if (displayedTurn != 0 && displayedPhase != DuelPhaseDisplay.End)
            {
                ShowPhase(DuelPhaseDisplay.End);
                if (PhaseNoticeHolding) return;
            }
            bool animate = displayedTurn != 0 && presentation.Style.PlayAnimations;
            if(displayedTurn!=0)PlayDuelSound(DuelSoundCue.TurnChange);
            // Match the existing blue/red phase panel (fixed side 0
            // reference even in the local two-player view).
            int previousSide=displayedTurn==0?duel.ActivePlayer:SideOfTurn(displayedTurn);
            int newSide=SideOfTurn(duel.Turn);
            turnNoticePlan=animate?new NativeTurnNoticePlan(previousSide,newSide,PanelPerspective,0):null;
            displayedTurn = duel.Turn;
            drawNoticePending = true;
            // 00481230(-1) -> 00480BC0: the turn change rewrites the same notice (state 6, counter 0), so the End
            // notice's fade stops here instead of running under the turn notice.
            phaseUpdates = 0;
            if (animate)
            {
                // The 0x03 head (the turn advance) takes one update before the flip (0x01) starts; the flip is drawn
                // from elapsed 0 (NativeCommandPacing.TurnAdvanceUpdates).
                turnFlipElapsed = -NativeCommandPacing.TurnAdvanceUpdates;
                phaseClock.Reset();
                return;
            }
        }
        if (drawNoticePending)
        {
            bool replayDrew = TurnDrawFromOutside && ReplayTurnDrawAdmitted(); // the replay may issue it before the notice
            if (queuedDuel?.IsBusy == true && !replayDrew) return;
            drawNoticePending = false;
            turnNoticePlan = null;
            ShowPhase(DuelPhaseDisplay.Draw);
            turnDrawDue = true;
            if (PhaseNoticeHolding) return;
        }
        if (turnDrawDue)
        {
            // Online, the own draw waits until the server's check of the last move has arrived.
            if (!TurnDrawFromOutside && duel.CanDraw && !OnlineInputOpen) return;
            // Crush Card watching this draw: its 0x73 notice (35) plays after the Draw notice (0x50), before the 0x61
            // (replaycomrelinquishe Wx9njs, 7 samples).
            if (watchedDrawNoticeLeft is null && presentation.Style.PlayAnimations && duel.TurnDrawWatched(duel.ActivePlayer, duel.Turn))
            {
                watchedDrawNoticeLeft = NativeCommandPacing.AutomaticEffectNoticeUpdates;
                watchedDrawNoticeClock.Reset();
                BeginAutomaticNotice(duel.DrawWatcher(duel.ActivePlayer, duel.Turn));
            }
            if (watchedDrawNoticeLeft > 0)
            {
                watchedDrawNoticeLeft -= Math.Min(watchedDrawNoticeLeft.Value, watchedDrawNoticeClock.Advance(elapsed, presentation.Style));
                if (watchedDrawNoticeLeft > 0) return;
            }
            watchedDrawNoticeLeft = null;
            turnDrawDue = false;
            // A turn draw the replay already admitted starts in this update, as the original's 0x61 follows the Draw notice's
            // 17 updates (0x03, 0x01 1, 0x50 64, 0x61 17: 77 of 77 turn changes in three probes); waiting for the next update
            // cost every turn one.
            if (TurnDrawFromOutside && ReplayTurnDrawAdmitted()) queuedTurnDraw = true;
            else if (TurnDrawFromOutside) replayTurnDrawDue = duel.CanDraw;
            else if (duel.CanDraw)
            {
                var origin = CpuPlaying(duel.ActivePlayer) is not null ? ActionOrigin.Cpu : ActionOrigin.Player;
                queuedTurnDraw = duel.Submit(new TurnDrawIntent(), out message, origin);
            }
            if (queuedTurnDraw || replayTurnDrawDue) return;
        }
        if (displayedPhase == DuelPhaseDisplay.Draw)
        {
            ShowPhase(DuelPhaseDisplay.Standby);
            if (PhaseNoticeHolding) return;
        }
        var phase = LogicalPhase();
        if (displayedPhase != phase) ShowPhase(phase);
    }

    static void DrawPhasePanel(bool canChoosePhase)
    {
        for (int i = 0; i < DatGraphics.PhaseButtons.Length; i++)
        {
            var phase = (DuelPhaseDisplay)i;
            bool enabled = canChoosePhase && (phase switch
            {
                DuelPhaseDisplay.Battle => duel.CanBeginBattle,
                DuelPhaseDisplay.Main2 => duel.Phase == DuelPhase.Battle,
                DuelPhaseDisplay.End => duel.Phase is DuelPhase.Main or DuelPhase.Battle,
                _ => false
            });
            var bounds = ToRectangle(DuelSurfaceLayout.PhaseButton(i));
            bool active = phase == displayedPhase;
            bool red = RedPhaseSide;
            const int frameWidth = DuelSurfaceLayout.PhaseWidth, frameHeight = DuelSurfaceLayout.PhaseHeight;
            string spriteName = DatGraphics.PhaseButtons[i];
            int sourceX = active || enabled && Hit(bounds) ? frameWidth : 0;
            int sourceY = red ? frameHeight : 0;
            if (TurnFlipping)
            {
                if (NativePhaseTurnFlip.Frame(i, Math.Max(0, turnFlipElapsed)) is int frame)
                {
                    spriteName = (red ? DatGraphics.PhaseFlipToRed : DatGraphics.PhaseFlipToBlue)[i];
                    sourceX = frame * frameWidth;
                    sourceY = 0;
                }
                else
                {
                    sourceX = 0;
                    sourceY = red ? 0 : frameHeight;
                }
            }
            var sheet = graphics.Texture(spriteName);
            // A smoothed (upscaled) sheet would show the frames around this one as thin lines at its edges.
            float left = 0, top = 0, right = 0, bottom = 0;
            if (sheet.Mipmaps > 1)
                (left, top, right, bottom) = (sourceX > 0 ? 0.5f : 0, sourceY > 0 ? 0.5f : 0, sourceX + frameWidth < sheet.Width ? 0.5f : 0, sourceY + frameHeight < sheet.Height ? 0.5f : 0);
            Raylib.DrawTexturePro(sheet, new Rectangle(sourceX + left, sourceY + top, frameWidth - left - right, frameHeight - top - bottom),
                bounds, System.Numerics.Vector2.Zero, 0, Color.White);
            if (!enabled || !Hit(bounds) || !PointerPressed(MouseButton.Left)) continue;

            TryChooseDuelPhase(phase);
        }
    }

    static bool TryChooseDuelPhase(DuelPhaseDisplay phase)
    {
        bool accepted = phase switch
        {
            DuelPhaseDisplay.Battle => duel.Submit(new BattlePhaseIntent(true), out message),
            DuelPhaseDisplay.Main2 => duel.Submit(new BattlePhaseIntent(false), out message),
            DuelPhaseDisplay.End => duel.Submit(new EndTurnIntent(), out message),
            _ => false
        };
        if (!accepted) return false;
        ClearDuelSelection();
        return true;
    }

    static void DrawPhaseNotice()
    {
        if (TurnFlipping && turnNoticePlan is { } plan)
            DrawTurnNotice(plan,Math.Max(0, turnFlipElapsed));
        if (phaseUpdates <= 0) return;
        var banners = RedPhaseSide ? DatGraphics.PhaseBannersRed : DatGraphics.PhaseBannersBlue;
        string asset = banners[(int)displayedPhase];
        bool battle = displayedPhase == DuelPhaseDisplay.Battle;
        int elapsed = (battle ? NativePhaseNotice.BattleUpdates : NativePhaseNotice.StandardUpdates) - phaseUpdates;
        if (battle && NativePhaseNotice.BattleFrame(elapsed) is int frame)
            asset = (RedPhaseSide ? DatGraphics.BattleBannersRed : DatGraphics.BattleBannersBlue)[frame];
        var banner = graphics.Texture(asset);
        var (offset, opacity) = NativePhaseNotice.Motion(elapsed, battle, effectCosine);
        if (opacity == 0) return;
        int x = 525 - banner.Width / 2, y = 300 - banner.Height / 2;
        var tint = new Color(255, 255, 255, opacity);
        Raylib.DrawTexture(banner, x - offset, y, tint);
        if (offset != 0) Raylib.DrawTexture(banner, x + offset, y, tint);
    }
}
