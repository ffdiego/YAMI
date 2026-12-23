using System.Numerics;

namespace Joey.LookAndFeel.Enhanced.Motion.Strikes;

/// <summary>Thunder: bolts from above, one after the other, each with its branches.</summary>
public sealed class LightningBolt(int seed) : BattleStrike(seed)
{
    private static readonly (float From, float To, float Strength)[] flashes = [(-1, 7, 1), (9, 13, 0.75f), (15, 19, 0.9f), (21, 24, 0.5f)];
    private static readonly StrikeTint violet = new(140, 130, 255), pale = new(226, 232, 255);

    public override float Lunge => 0.25f;

    public override IEnumerable<StrikeMark> At(float time, StrikeField field)
    {
        for (int flash = 0; flash < flashes.Length; flash++)
        {
            var (from, to, strength) = flashes[flash];
            if (time < from || time >= to) continue;
            // A new path every two updates: the bolt writhes.
            int dice = 1000 * flash + 100 * (int)((time - from) / 2);
            float light = strength * (1 - 0.45f * Part(time, from, to));
            var foot = field.Target + new Vector2(Between(dice, -26, 26), Between(dice + 1, -30, 40));
            var sky = new Vector2(field.Target.X + Between(dice + 2, -120, 120), -30);
            yield return new Glow(field.Target, 420, violet, 0.32f * light);
            var trunk = Path(sky, foot, 15, 34, dice + 10);
            foreach (var mark in Bolt(trunk, 1, light)) yield return mark;
            for (int branch = 0; branch < 4; branch++)
            {
                var root = trunk[5 + branch * 2];
                var tip = root + new Vector2(Between(dice + 60 + branch, 50, 130) * (branch % 2 == 0 ? 1 : -1), Between(dice + 70 + branch, 40, 120));
                foreach (var mark in Bolt(Path(root, tip, 6, 16, dice + 80 + branch * 7), 0.45f, light * 0.8f)) yield return mark;
            }
            yield return new Glow(foot, 120, pale, 0.9f * light);
        }
    }

    private Vector2[] Path(Vector2 from, Vector2 to, int steps, float stray, int dice)
    {
        var side = Vector2.Normalize(new Vector2(from.Y - to.Y, to.X - from.X));
        var points = new Vector2[steps + 1];
        for (int i = 0; i <= steps; i++)
            points[i] = Vector2.Lerp(from, to, i / (float)steps) + (i == 0 || i == steps ? default : side * Between(dice + i, -stray, stray));
        return points;
    }

    private static IEnumerable<StrikeMark> Bolt(Vector2[] path, float size, float light)
    {
        // Thinner towards the end.
        (Vector2, float)[] Wide(float width) => [.. path.Select((at, i) => (at, width * size * (1 - 0.6f * i / (path.Length - 1))))];
        yield return new Ribbon(Wide(44), violet, 0.55f * light);
        yield return new Ribbon(Wide(12), White, light);
    }
}
