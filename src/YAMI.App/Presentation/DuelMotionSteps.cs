using YAMI.LookAndFeel;
using Raylib_cs;

// V61: the duel advances in fixed steps; a drawn frame may run none, one or several. With the smooth motion on, the
// window follows the monitor's rate and the frames between two steps draw the travelling cards between two updates.
static partial class Game
{
    static readonly PresentationStepClock duelSteps = new();
    /// <summary>Draws per step of a replay-timing run (--timing-draws=N), and the draw within the step.</summary>
    static int replayDrawsPerStep = 1, replayDraw;
    static bool SmoothMotion => replayFrameElapsed is not null ? replayDrawsPerStep > 1
        : playerOptions.SmoothMotion ?? enhanced is not null && enhancedView;

    /// <summary>Advances the duel by the steps due in this frame.</summary>
    /// <returns>The time those steps cover: zero on a frame that only draws.</returns>
    static TimeSpan AdvanceDuelSteps(out int updates)
    {
        // A replay-timing run takes fixed 1/60 s steps so that the count of steps is the time.
        if (replayFrameElapsed is { } replayElapsed)
        {
            updates = replayDraw == 0 ? AdvanceDuelFrame(replayElapsed) : 0;
            return replayDraw == 0 ? replayElapsed : TimeSpan.Zero;
        }
        var realElapsed = TimeSpan.FromSeconds(Raylib.GetFrameTime());
        if (visualReviewPaused)
        {
            duelSteps.Reset();
            var paused = VisualReviewTiming.Elapsed(realElapsed, presentation.Style, true, visualReviewStep);
            updates = AdvanceDuelFrame(paused);
            return paused;
        }
        double rate = PresentationStepClock.StepsPerSecond(presentation.Style);
        var stepElapsed = PresentationStepClock.StepElapsed(rate);
        int steps = duelSteps.Advance(realElapsed, rate);
        updates = 0;
        for (int step = 0; step < steps; step++)
        {
            updates += AdvanceDuelFrame(stepElapsed);
            AdvanceOriginalReplay();
        }
        return stepElapsed * steps;
    }

    /// <summary>How far the next update of a running clock is; 0 (the native sample) when it is held or motion is not smooth.</summary>
    static double UpdateFraction(PresentationTickClock? clock)
    {
        if (clock is null || !SmoothMotion || visualReviewPaused || !presentation.Style.PlayAnimations) return 0;
        double step = replayFrameElapsed is not null ? (double)replayDraw / replayDrawsPerStep : duelSteps.Fraction;
        return Math.Clamp(clock.Fraction + step * presentation.Style.UpdatesPerSecond /
            PresentationStepClock.StepsPerSecond(presentation.Style), 0, 1);
    }

    static NativePlacementTravelSample SmoothTravel(int elapsedUpdates, PresentationTickClock? clock,
        Func<int, NativePlacementTravelSample> sample)
    {
        int update = NativePlacementTravel.MotionSampleUpdate(elapsedUpdates);
        var pose = sample(update);
        double fraction = update < CardTravel.Updates ? UpdateFraction(clock) : 0;
        return fraction > 0 ? NativePlacementTravel.Between(pose, sample(update + 1), fraction) : pose;
    }

    /// <summary>Where a hand card is drawn: its fan slides and the hovered card lifts between two updates. Clicks and
    /// flights keep using the update's own position (HandBounds, CpuHandBounds).</summary>
    static Rectangle DrawnHandBounds(int player, int index, int count)
    {
        bool near = player == ViewPlayer;
        int lift = near ? HandLiftAt(index) : CpuHandDropAt(index);
        double fraction = UpdateFraction(hoverClock);
        // DrawDuel does not lift hand cards while Joey speaks; the fan still slides.
        if (fraction > 0 && !IsJoeySpeaking())
        {
            int target = index == (near ? hoverHand : hoverCpuHand) ? HandPresentation.HoverOffset : 0;
            lift = (int)Math.Round(lift + (presentation.Style.MoveCardAxis(lift, target) - lift) * fraction);
        }
        return ToRectangle(handLayouts[player].Bounds(index, count, lift, fraction));
    }

    // The clock that moves each travel, or null while something holds it (see AdvanceDuelFrame).
    static PresentationTickClock? ActivationTravelClock => liveReaction is null ? activationClock : null;
    static PresentationTickClock? CardEffectTravelClock => CanPlayCardEffects && !JankenWipeActive ? cardEffectClock : null;

    static int appliedTargetFps;

    /// <summary>60 FPS, or the monitor's rate with smooth motion.</summary>
    static void ApplyFrameRate()
    {
        int target = PresentationStepClock.BaseStepsPerSecond;
        if (SmoothMotion && replayFrameElapsed is null)
            target = Math.Clamp(Raylib.GetMonitorRefreshRate(Raylib.GetCurrentMonitor()), target, 360);
        if (target == appliedTargetFps) return;
        appliedTargetFps = target;
        Raylib.SetTargetFPS(target);
    }
}
