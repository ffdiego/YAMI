namespace Joey.LookAndFeel;

/// <summary>
/// Turns drawn frames of any length into the duel's fixed logical steps (V61). The queue, the pacing and the
/// animation clocks advance only on a step, so the duel lasts the same whatever the monitor's rate; the frames
/// between two steps only draw, with <see cref="Fraction"/> telling how far the next step is.
/// </summary>
public sealed class PresentationStepClock
{
    /// <summary>The queue's base: one step per frame at 60 FPS, as the A11 timings were calibrated.</summary>
    public const int BaseStepsPerSecond = 60;
    /// <summary>After a stall, at most this many steps run in one frame; the rest of the delay is dropped.</summary>
    public const int MaximumCatchUp = 3;
    private double pending;

    /// <summary>Faster profiles need more steps: an animation advances at most one update per step.</summary>
    public static double StepsPerSecond(DuelLookAndFeel style) =>
        style.PlayAnimations ? Math.Max(BaseStepsPerSecond, style.UpdatesPerSecond) : BaseStepsPerSecond;

    /// <summary>One step's time, rounded up so that a clock at the same rate always advances exactly one update.</summary>
    public static TimeSpan StepElapsed(double stepsPerSecond) =>
        TimeSpan.FromTicks((long)Math.Ceiling(TimeSpan.TicksPerSecond / stepsPerSecond));

    /// <summary>Part of the next step already elapsed, from 0 to just under 1.</summary>
    public float Fraction => (float)pending;

    /// <returns>How many steps this frame runs.</returns>
    public int Advance(TimeSpan elapsed, double stepsPerSecond)
    {
        if (elapsed < TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(elapsed));
        double steps = elapsed.TotalSeconds * stepsPerSecond;
        // A display at the step rate jitters around one step per frame: keep it at exactly one, or motion would
        // stutter with frames of zero and two steps.
        if (Math.Abs(steps - 1) < 0.1) { pending = 0; return 1; }
        pending += steps;
        int due = (int)Math.Min(int.MaxValue, Math.Floor(pending + 1e-9));
        pending = Math.Max(0, pending - due);
        return Math.Min(due, MaximumCatchUp);
    }

    public void Reset() => pending = 0;
}
