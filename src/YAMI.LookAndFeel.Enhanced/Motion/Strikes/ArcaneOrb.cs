using System.Numerics;

namespace YAMI.LookAndFeel.Enhanced.Motion.Strikes;

/// <summary>Spellcasters: a circle of signs opens before the card, gathers an orb and throws it; the seal it leaves turns and goes out.</summary>
public sealed class ArcaneOrb(int seed) : BattleStrike(seed)
{
    private static readonly StrikeTint indigo = new(120, 90, 255), rose = new(255, 150, 240);

    public override float Lunge => 0.12f;

    public override IEnumerable<StrikeMark> At(float time, StrikeField field)
    {
        var open = field.From + new Vector2(26 * field.Forward, 0);
        if (time < 6)
            foreach (var mark in Seal(open, 78 * Part(time, -12, -7), time * 0.09f, Part(time, -12, -8) * (1 - Part(time, -1, 6)))) yield return mark;
        if (time is > -9 and < 0)
        {
            // It gathers, then goes.
            float flown = Part(time, -4, 0), size = 26 + 34 * Part(time, -9, -4);
            var orb = Vector2.Lerp(open, field.Target, flown * flown);
            for (int i = 0; i < 8; i++)
            {
                var from = open + Around(Between(i, 0, MathF.Tau)) * (70 * (1 - Part(time, -9, -4)));
                if (time < -4) yield return new Glow(from, 14, rose, 0.8f);
                else yield return new Glow(Vector2.Lerp(open, orb, i / 8f), size * (0.3f + 0.5f * i / 8), indigo, 0.35f * i / 8);
            }
            yield return new Glow(orb, size * 2.1f, indigo, 0.9f);
            yield return new Glow(orb, size, White, 1);
        }
        if (time is < 0 or > 26) yield break;
        float fade = 1 - Part(time, 9, 26);
        foreach (var mark in Seal(field.Target, 70 + 46 * Part(time, 0, 9), -time * 0.07f, fade)) yield return mark;
        float burst = Part(time, 0, 11);
        yield return new Glow(field.Target, 130 + 210 * burst, indigo, 0.9f * (1 - burst));
        yield return Ring(field.Target, 24 + 150 * burst, 16 * (1 - burst), rose, 1 - burst);
        for (int i = 0; i < 18; i++)
        {
            float left = 1 - Part(time, 0, Between(i + 20, 12, 24));
            yield return new Glow(field.Target + Around(Between(i + 40, 0, MathF.Tau)) * (Between(i + 60, 60, 170) * (1 - left * left)), 15 * left, i % 2 == 0 ? rose : White, left);
        }
    }

    /// <summary>Two circles with a six-pointed star between them.</summary>
    private static IEnumerable<StrikeMark> Seal(Vector2 middle, float radius, float turn, float light)
    {
        if (radius < 4 || light <= 0) yield break;
        yield return Ring(middle, radius, 18, indigo, 0.55f * light);
        yield return Ring(middle, radius, 5, rose, light);
        yield return Ring(middle, radius * 0.82f, 3.5f, rose, 0.8f * light);
        yield return Ring(middle, radius * 0.82f, 4.5f, White, 0.8f * light, turn, 3);
        yield return Ring(middle, radius * 0.82f, 4.5f, White, 0.8f * light, turn + MathF.PI, 3);
    }
}
