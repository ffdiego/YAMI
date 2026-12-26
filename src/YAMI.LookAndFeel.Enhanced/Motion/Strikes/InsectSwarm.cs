using System.Numerics;

namespace YAMI.LookAndFeel.Enhanced.Motion.Strikes;

/// <summary>Insects: a swarm leaves the card, closes on the other one and stings it.</summary>
public sealed class InsectSwarm(int seed) : BattleStrike(seed)
{
    private const int Bugs = 54;
    private static readonly StrikeTint shell = new(22, 18, 12), wing = new(236, 226, 160), sting = new(255, 214, 60);

    public override float Lunge => 0.12f;

    public override IEnumerable<StrikeMark> At(float time, StrikeField field)
    {
        float gone = Part(time, 17, 30);
        if (time < -12 || gone >= 1) yield break;
        Vector2 Bug(int i, float when)
        {
            float come = Part(when, -12 + Between(i, 0, 6), 1 + Between(i, 0, 6)), turn = Between(i + 100, 0, MathF.Tau) + when * Between(i + 200, 0.16f, 0.3f) * (i % 2 == 0 ? 1 : -1);
            var circling = field.Target + Around(turn) * new Vector2(field.Card.X * Between(i + 300, 0.12f, 0.62f), field.Card.Y * Between(i + 400, 0.1f, 0.5f));
            // They leave as they came apart: outwards and up.
            circling += (circling - field.Target) * (Part(when, 17, 30) * 2.4f) - new Vector2(0, 90 * Part(when, 17, 30));
            var jitter = new Vector2(MathF.Sin(when * 1.9f + i * 2.1f), MathF.Cos(when * 2.3f + i * 1.3f)) * 6;
            return Vector2.Lerp(field.From + new Vector2(0, Between(i + 500, -50, 50)), circling, come * come * (3 - 2 * come)) + jitter;
        }
        foreach (bool body in new[] { true, false })
            for (int i = 0; i < Bugs; i++)
            {
                if (time < -12 + Between(i, 0, 6)) continue;
                var at = Bug(i, time);
                var way = at - Bug(i, time - 0.6f);
                way = way.LengthSquared() < 0.01f ? new Vector2(1, 0) : Vector2.Normalize(way);
                var across = new Vector2(-way.Y, way.X);
                float light = 1 - gone, size = Between(i + 600, 8, 13);
                if (body) yield return new Facet([at + way * size, at + across * size * 0.5f, at - way * size * 1.1f, at - across * size * 0.5f], shell, light);
                else
                {
                    // The wings beat: seen every other moment.
                    float beat = 0.45f + 0.55f * MathF.Abs(MathF.Sin(time * 2.6f + i));
                    foreach (int one in new[] { -1, 1 })
                        yield return new Ribbon([(at, 1), (at + (across * one - way * 0.5f) * size * 0.9f, 7), (at + (across * one - way * 0.6f) * size * 1.7f, 0)], wing, 0.55f * beat * light);
                }
            }
        for (int i = 0; i < 26; i++)
        {
            float age = time - Between(i + 700, -1, 15);
            if (age is < 0 or > 5) continue;
            var at = field.Target + new Vector2(Between(i + 800, -0.44f, 0.44f) * field.Card.X, Between(i + 900, -0.44f, 0.44f) * field.Card.Y);
            yield return new Glow(at, 34 * (1 - age / 5) + 6, sting, 1 - age / 5);
            yield return new Glow(at, 12, White, 1 - age / 5);
        }
    }
}
