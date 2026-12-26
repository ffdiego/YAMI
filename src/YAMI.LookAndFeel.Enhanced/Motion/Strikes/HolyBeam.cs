using System.Numerics;

namespace YAMI.LookAndFeel.Enhanced.Motion.Strikes;

/// <summary>Fairies: a column of light comes down on the card, under a halo, with feathers of light in it.</summary>
public sealed class HolyBeam(int seed) : BattleStrike(seed)
{
    private static readonly StrikeTint gold = new(255, 214, 120), cream = new(255, 246, 214);

    public override float Lunge => 0.12f;

    public override IEnumerable<StrikeMark> At(float time, StrikeField field)
    {
        if (time is < -10 or > 30) yield break;
        var halo = field.Target with { Y = field.Target.Y - field.Card.Y * 0.62f };
        float shown = Part(time, -10, -4) * (1 - Part(time, 16, 26));
        // Seen from below: a flat ring.
        foreach (var (width, tint, light) in new[] { (22f, gold, 0.6f), (6f, cream, 1f) })
        {
            var points = new (Vector2, float)[34];
            for (int i = 0; i < points.Length; i++) points[i] = (halo + Around(i * MathF.Tau / 32) * new Vector2(74, 15), width);
            yield return new Ribbon(points, tint, light * shown);
        }
        float down = Part(time, -3, 0), thin = 1 - Part(time, 11, 22);
        if (down > 0 && thin > 0)
        {
            var sky = field.Target with { Y = -40 };
            var foot = Vector2.Lerp(sky, field.Target with { Y = field.Target.Y + field.Card.Y * 0.5f }, down);
            float breathe = 1 + 0.06f * MathF.Sin(time * 1.3f);
            foreach (var (width, tint, light) in new[] { (300f, gold, 0.4f), (170f, cream, 0.5f), (70f, White, 0.7f) })
                yield return new Ribbon([(sky, width * thin * breathe), (Vector2.Lerp(sky, foot, 0.75f), width * thin * breathe), (foot, width * thin * breathe)], tint, light * MathF.Min(1, thin * 1.4f));
            yield return new Glow(foot, 260 * thin, cream, 0.6f * thin);
            yield return new Glow(field.Target, 210, gold, 0.4f * thin);
        }
        for (int i = 0; i < 22; i++)
        {
            float age = time - Between(i, -2, 12), life = 18;
            if (age < 0 || age > life) continue;
            float part = age / life, sway = MathF.Sin(age * 0.35f + i) * 16;
            var at = field.Target + new Vector2(Between(i + 100, -0.6f, 0.6f) * field.Card.X + sway, (-0.6f + 1.05f * part) * field.Card.Y);
            var lean = Around(MathF.Sin(age * 0.35f + i) * 0.7f + MathF.PI / 2) * 13;
            yield return new Ribbon([(at - lean, 0), (at, 10), (at + lean, 0)], cream, MathF.Sin(part * MathF.PI));
        }
    }
}
