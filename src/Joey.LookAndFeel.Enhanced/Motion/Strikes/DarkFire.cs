using System.Numerics;

namespace Joey.LookAndFeel.Enhanced.Motion.Strikes;

/// <summary>Fiends: black and violet flames that break out from under the card and swallow it.</summary>
public sealed class DarkFire(int seed) : BattleStrike(seed)
{
    private const int Tongues = 9;
    private static readonly StrikeTint night = new(20, 4, 34), violet = new(118, 34, 226), magenta = new(226, 90, 255);

    public override float Lunge => 0.3f;

    public override IEnumerable<StrikeMark> At(float time, StrikeField field)
    {
        float ground = field.Target.Y + field.Card.Y * 0.48f;
        // The dark under the card opens before the fire.
        if (time is > -8 and < 26)
            yield return new Glow(field.Target with { Y = ground - 6 }, field.Card.X * 1.7f * Part(time, -8, 0), night, 0.8f * (1 - Part(time, 14, 26))) { Covers = true };
        // Tongues that waver from the ground to over the card: a dark one behind, the violet fire, and its hot heart.
        float alive = 1 - Part(time, 13, 24);
        foreach (var (wide, tint, light, cover) in new[] { (1.5f, night, 0.6f, true), (1f, violet, 0.6f, false), (0.34f, magenta, 0.6f, false) })
            for (int i = 0; i < Tongues; i++)
            {
                float risen = Part(time, -4 + Between(i, 0, 6), 3 + Between(i, 0, 6)), place = (i + 0.5f) / Tongues * 2 - 1;
                if (risen <= 0 || alive <= 0) continue;
                // The middle ones are the tallest, and each one licks up and down.
                float tall = field.Card.Y * (1.12f - 0.45f * place * place) * risen * (0.8f + 0.2f * MathF.Sin(time * 0.7f + i * 2.4f)) * (0.35f + 0.65f * alive) * (wide < 0.5f ? 0.72f : 1);
                var points = new (Vector2, float)[12];
                for (int k = 0; k < points.Length; k++)
                {
                    float up = k / 11f;
                    float waver = MathF.Sin(up * 5.5f - time * 0.75f + i * 1.9f) * 20 * up;
                    points[k] = (new(field.Target.X + place * field.Card.X * 0.5f * (1 - 0.35f * up) + waver, ground + 16 - tall * up), 64 * wide * MathF.Min(1, up * 7 + 0.1f) * MathF.Pow(1 - up, 0.7f) * (0.75f + 0.25f * MathF.Sin(up * 9 - time + i)));
                }
                yield return new Ribbon(points, tint, light * alive) { Covers = cover };
            }
        for (int i = 0; i < 26; i++)
        {
            float age = time - Between(i + 300, -2, 14), life = Between(i + 340, 8, 15);
            if (age < 0 || age > life) continue;
            float part = age / life;
            yield return new Glow(new(field.Target.X + Between(i + 380, -0.55f, 0.55f) * field.Card.X + 10 * MathF.Sin(age * 0.6f + i), ground - field.Card.Y * 1.15f * part), 13 * (1 - part) + 3, magenta, 1 - part);
        }
        // Two eyes in the fire.
        float gaze = Part(time, 3, 6) * (1 - Part(time, 11, 15));
        if (gaze <= 0) yield break;
        foreach (int eye in new[] { -1, 1 })
        {
            var at = field.Target + new Vector2(eye * 34, -34);
            yield return new Ribbon([(at + new Vector2(eye * 24, -13), 0), (at, 17 * gaze), (at + new Vector2(-eye * 20, 9), 0)], new(255, 214, 120), gaze);
            yield return new Glow(at, 60, magenta, 0.5f * gaze);
        }
    }
}
