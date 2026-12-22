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

        // The sword: near and far sides, a monster and a direct attack.
        bool swordExact = true, swordBetween = true;
        foreach (bool near in new[] { true, false })
        foreach (var target in new[] { NativeDuelLayout.MonsterCenter(3, !near), NativeAttackFrame.DirectTarget(near) })
        for (int update = 0; update + 1 < NativeAttackFrame.Updates; update++)
        {
            var origin = NativeAttackFrame.SwordAnchor(1, near);
            var a = NativeAttackFrame.Sample(update, origin, target, near, cosine);
            var b = NativeAttackFrame.Sample(update + 1, origin, target, near, cosine);
            var half = NativeAttackFrame.Between(a, b, 0.5);
            swordExact &= NativeAttackFrame.Between(a, b, 0) == a;
            int step = Math.Abs(((b.RotationIndex - a.RotationIndex + 256) & 511) - 256);
            int turned = Math.Abs(((half.RotationIndex - a.RotationIndex + 256) & 511) - 256);
            swordBetween &= half.PartialSword == a.PartialSword && turned <= step / 2 + 1 &&
                half.Position.Y >= Math.Min(a.Position.Y, b.Position.Y) && half.Position.Y <= Math.Max(a.Position.Y, b.Position.Y);
        }
        check(swordExact && swordBetween, "V61 the sword flies and turns the shorter way between two updates");

        bool poses = true;
        foreach (var (fromDefense, fromDown, toDefense, toDown) in new[]
            { (false, false, true, false), (true, true, false, false), (true, false, false, false), (true, true, true, false) })
        {
            var turn = new NativeFieldPoseTransition(true, fromDefense, fromDown, toDefense, toDown);
            for (; turn.Active; turn.Advance())
            {
                var next = new NativeFieldPoseTransition(true, fromDefense, fromDown, toDefense, toDown);
                while (next.Progress <= turn.Progress) next.Advance();
                poses &= ReferenceEquals(turn.Ahead(0), turn) && turn.Ahead(1).Degrees == next.Degrees &&
                    turn.Ahead(1).WidthScale == next.WidthScale && turn.Ahead(0.5).Progress == turn.Progress + 0x10;
            }
        }
        check(poses, "V61 a seated card's turn a whole update ahead is exactly the next update");

        var fan = new HandReflow<object>();
        object[] held = [new(), new(), new()];
        fan.Synchronize(held, true, 0, true);
        fan.Synchronize(held[..2], true, 0, true);
        int start = fan.Bounds(0, 2).X, middle = fan.Bounds(0, 2, 0, 0.5).X;
        fan.Synchronize(held[..2], true, 1, true);
        int after = fan.Bounds(0, 2).X;
        check(start != after && middle > Math.Min(start, after) && middle < Math.Max(start, after),
            "V61 the hand slides between two updates");
    }
}
