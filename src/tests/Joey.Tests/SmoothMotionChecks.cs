using Joey.LookAndFeel;

/// <summary>V61: fixed logical steps under any drawing rate, and the poses drawn between two native updates.</summary>
static class SmoothMotionChecks
{
    public static void Run(Action<bool, string> check)
    {
        foreach (var (style, name) in new (DuelLookAndFeel, string)[]
            { (new DuelLookAndFeel(), "0.5x"), (new FastLookAndFeel(), "1x"), (new FastLookAndFeel { SpeedOverride = 3 }, "1.5x") })
        foreach (int fps in new[] { 30, 60, 75, 120, 144, 165, 240 })
        {
            double rate = PresentationStepClock.StepsPerSecond(style);
            var elapsed = PresentationStepClock.StepElapsed(rate);
            var steps = new PresentationStepClock();
            var updates = new PresentationTickClock();
            int stepCount = 0, updateCount = 0, mostPerStep = 0;
            bool fractionInRange = true;
            for (int frame = 0; frame < fps * 10; frame++)
            {
                int due = steps.Advance(TimeSpan.FromSeconds(1.0 / fps), rate);
                stepCount += due;
                for (int i = 0; i < due; i++)
                {
                    int advanced = updates.Advance(elapsed, style);
                    mostPerStep = Math.Max(mostPerStep, advanced);
                    updateCount += advanced;
                }
                fractionInRange &= steps.Fraction is >= 0 and < 1;
            }
            check(Math.Abs(stepCount - rate * 10) <= 1 && Math.Abs(updateCount - style.UpdatesPerSecond * 10) <= 1 &&
                mostPerStep == 1 && fractionInRange,
                $"V61 {name} at {fps} FPS: ten seconds are {rate * 10:0} steps and {style.UpdatesPerSecond * 10:0} updates ({stepCount}, {updateCount})");
        }
        var jitter = new PresentationStepClock();
        check(new[] { 0.0162, 0.0171, 0.0166, 0.0168, 0.0163 }.All(s => jitter.Advance(TimeSpan.FromSeconds(s), 60) == 1),
            "V61 a jittering 60 FPS display runs exactly one step per frame");
        check(jitter.Advance(TimeSpan.FromSeconds(2), 60) == PresentationStepClock.MaximumCatchUp &&
            jitter.Advance(TimeSpan.Zero, 60) == 0, "V61 a stall runs a few steps and drops the rest");

        int[] cosine = Enumerable.Range(0, 512).Select(i => (int)Math.Round(Math.Cos(i * Math.PI / 256) * 65536)).ToArray();
        CardBounds from = new(100, 500, 66, 96), to = new(400, 300, 50, 72);
        NativePlacementTravelSample At(int update) => NativePlacementTravel.Sample(from, to, true, true, true, update, cosine);
        bool exact = true, between = true, closes = true;
        for (int update = 0; update < CardTravel.Updates; update++)
        {
            var a = At(update);
            var b = At(update + 1);
            exact &= NativePlacementTravel.Between(a, b, 0) == a &&
                CardTravel.Sample(from, to, update, 0) == CardTravel.Sample(from, to, update);
            var half = NativePlacementTravel.Between(a, b, 0.5);
            int ca = a.Portrait.X + a.Portrait.Width / 2, cb = b.Portrait.X + b.Portrait.Width / 2;
            int ch = half.Portrait.X + half.Portrait.Width / 2;
            between &= ch >= Math.Min(ca, cb) && ch <= Math.Max(ca, cb) &&
                half.AngleIndex >= a.AngleIndex && half.AngleIndex <= b.AngleIndex;
            if (a.FaceDown != b.FaceDown)
                closes &= half.FaceWidthFixed16 <= Math.Max(a.FaceWidthFixed16, b.FaceWidthFixed16);
        }
        check(exact, "V61 a fraction of zero is exactly the native sample");
        check(between && closes, "V61 a pose between two updates stays between them and turns through its edge");
        check(NativeHandDrawReveal.FromUpdate(3, true, 0) == NativeHandDrawReveal.FromUpdate(3, true) &&
            NativeHandDrawReveal.FromUpdate(3, true, 0.25).FaceDown && !NativeHandDrawReveal.FromUpdate(4, true, 0.5).FaceDown,
            "V61 the drawn card turns once between two updates");
    }
}
