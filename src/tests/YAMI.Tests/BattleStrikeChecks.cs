using System.Numerics;
using YAMI.LookAndFeel.Enhanced.Motion;
using YAMI.LookAndFeel.Enhanced.Motion.Strikes;

/// <summary>E15: the manner in which each monster type strikes.</summary>
static class BattleStrikeChecks
{
    public static void Run(Action<bool, string> check)
    {
        var field = new StrikeField(new(470, 296), new(657, 296), new(190, 276));
        var mirrored = new StrikeField(new(580, 296), new(393, 296), new(190, 276));
        static IEnumerable<Vector2> Points(StrikeMark mark) => mark switch
        {
            Glow glow => [glow.At],
            Ribbon ribbon => ribbon.Points.Select(point => point.At),
            Facet facet => facet.Corners,
            _ => [],
        };
        bool sound = true, ends = true, same = true, lands = true;
        int most = 0;
        for (int type = 0; type <= 20; type++)
            foreach (var at in new[] { field, mirrored })
            {
                BattleStrike strike = BattleStrikes.For(type, 7), again = BattleStrikes.For(type, 7);
                bool seenOnTarget = false;
                for (float time = -30; time <= BattleShowcase.Updates; time += 0.5f)
                {
                    var marks = strike.At(time, at).Where(mark => mark.Opacity > 0).ToArray();
                    most = Math.Max(most, marks.Length);
                    sound &= marks.All(mark => mark.Opacity <= 1.001f && Points(mark).All(point => float.IsFinite(point.X) && float.IsFinite(point.Y)));
                    ends &= marks.Length == 0 || time is >= BattleStrike.Earliest and <= BattleStrike.Latest;
                    same &= marks.SelectMany(Points).SequenceEqual(again.At(time, at).Where(mark => mark.Opacity > 0).SelectMany(Points));
                    seenOnTarget |= time is >= 0 and <= BattleShowcase.Break - BattleShowcase.Strike && marks.SelectMany(Points).Any(point => Vector2.Distance(point, at.Target) < 100);
                }
                lands &= seenOnTarget;
            }
        check(sound && most < 400, "E15 every strike gives marks that can be drawn, and not too many");
        check(ends, "E15 no strike shows anything outside its time");
        check(same, "E15 a strike looks the same however often a moment is drawn");
        check(lands, "E15 every strike reaches the other card, from either side, before it breaks");
        check(BattleStrikes.For(1, 1) is FlameBreath && BattleStrikes.For(15, 1) is BladeSlash && BattleStrikes.For(11, 1) is ClawRake && BattleStrikes.For(7, 1) is CannonVolley &&
            BattleStrikes.For(19, 1) is LightningBolt && BattleStrikes.For(0, 1) is PlainBlow && Enumerable.Range(1, 20).All(type => BattleStrikes.For(type, 1) is not PlainBlow),
            "E15 each of the twenty types strikes in its own manner");
    }
}
