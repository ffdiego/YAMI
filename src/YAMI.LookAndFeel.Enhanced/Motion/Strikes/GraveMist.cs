using System.Numerics;

namespace YAMI.LookAndFeel.Enhanced.Motion.Strikes;

/// <summary>Zombies: a green mist creeps over the table, and hands come out of it and close on the card.</summary>
public sealed class GraveMist(int seed) : BattleStrike(seed)
{
    private const int Clouds = 60;
    private static readonly StrikeTint mist = new(70, 190, 90), bone = new(206, 236, 190), mould = new(16, 34, 20);

    public override float Lunge => 0.15f;

    public override IEnumerable<StrikeMark> At(float time, StrikeField field)
    {
        float ground = field.Target.Y + field.Card.Y * 0.5f, fade = 1 - Part(time, 14, 32);
        var start = field.From with { Y = ground - 20 };
        foreach (bool under in new[] { true, false })
            for (int i = 0; i < Clouds; i++)
            {
                float come = Part(time, -12 + Between(i, 0, 7), 3 + Between(i, 0, 7));
                if (come <= 0) continue;
                // Along the ground, then up around the card.
                float swirl = Between(i + 100, 0, MathF.Tau) + time * 0.045f * (i % 2 == 0 ? 1 : -1);
                var around = field.Target + new Vector2(MathF.Cos(swirl) * field.Card.X * 0.62f, field.Card.Y * (0.42f - Between(i + 200, 0, 0.62f)) + MathF.Sin(swirl) * 26);
                var at = Vector2.Lerp(start + new Vector2(0, Between(i + 300, -26, 26)), around, come * come * (3 - 2 * come));
                float size = Between(i + 400, 70, 130), light = MathF.Min(1, come * 3) * fade;
                yield return under ? new Glow(at, size, mould, 0.2f * light) { Covers = true } : new Glow(at, size, mist, 0.2f * light);
            }
        float reach = Part(time, -3, 4), grip = Part(time, 4, 10), gone = 1 - Part(time, 16, 26);
        if (reach <= 0 || gone <= 0) yield break;
        foreach (int hand in new[] { -1, 1 })
        {
            var wrist = new Vector2(field.Target.X + hand * field.Card.X * 0.42f, ground + 26);
            var palm = Vector2.Lerp(wrist, new Vector2(field.Target.X + hand * field.Card.X * 0.36f, field.Target.Y + field.Card.Y * 0.16f), reach);
            foreach (var (tint, width, cover) in new[] { (mould, 1.6f, true), (bone, 1f, true), (mist, 1.9f, false) })
            {
                float light = (cover ? 0.95f : 0.35f) * gone;
                yield return new Ribbon([(wrist, 26 * width), (palm, 22 * width)], tint, light) { Covers = cover };
                for (int finger = 0; finger < 4; finger++)
                {
                    float open = (finger - 1.5f) * 0.36f, length = 66 - 6 * MathF.Abs(finger - 1.5f);
                    // They lean in over the card as they close.
                    var up = Around(-MathF.PI / 2 + open - hand * grip * 0.55f);
                    var knuckle = palm + up * length * 0.55f * reach;
                    var tip = knuckle + Around(-MathF.PI / 2 + open * 0.6f - hand * (0.3f + grip * 1.25f)) * length * 0.7f * reach;
                    yield return new Ribbon([(palm, 13 * width), (knuckle, 12 * width), (tip, 3 * width)], tint, light) { Covers = cover };
                }
            }
        }
    }
}
