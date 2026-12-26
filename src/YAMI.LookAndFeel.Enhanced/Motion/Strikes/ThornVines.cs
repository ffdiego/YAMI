using System.Numerics;

namespace YAMI.LookAndFeel.Enhanced.Motion.Strikes;

/// <summary>Plants: vines grow up around the card, put out thorns and tighten.</summary>
public sealed class ThornVines(int seed) : BattleStrike(seed)
{
    private const int Vines = 5, Steps = 26;
    private static readonly StrikeTint bark = new(20, 44, 16), green = new(64, 142, 48), bright = new(142, 214, 84), thorn = new(226, 232, 180);

    public override float Lunge => 0.12f;

    public override IEnumerable<StrikeMark> At(float time, StrikeField field)
    {
        float gone = 1 - Part(time, 18, 32), tight = Part(time, 5, 11);
        if (time < -9 || gone <= 0) yield break;
        for (int vine = 0; vine < Vines; vine++)
        {
            float grown = Part(time, -9 + vine * 1.2f, 4 + vine * 1.2f);
            if (grown <= 0) continue;
            float hand = vine % 2 == 0 ? 1 : -1, phase = Between(vine, 0, 2), winds = Between(vine + 10, 1.1f, 1.7f), root = Between(vine + 20, -0.4f, 0.4f);
            Vector2 On(float along)
            {
                // From side to side of the card, closer to its middle once it tightens.
                float swing = MathF.Sin(along * winds * MathF.Tau + phase) * hand * field.Card.X * (0.58f - 0.13f * tight);
                float rooted = MathF.Min(1, along * 3);
                return new(field.Target.X + field.Card.X * root * (1 - rooted) + swing * rooted, field.Target.Y + field.Card.Y * (0.62f - 1.12f * along) + 7 * MathF.Sin(along * 17 + phase));
            }
            (Vector2, float)[] Stem(float width) => [.. Enumerable.Range(0, Steps + 1).Select(i => (On(grown * i / Steps), width * MathF.Min(1, (Steps - i) / 6f + 0.12f)))];
            yield return new Ribbon(Stem(30), bark, 0.95f * gone) { Covers = true };
            yield return new Ribbon(Stem(19), green, gone) { Covers = true };
            yield return new Ribbon(Stem(6), bright, 0.8f * gone) { Covers = true };
            for (int i = 1; i < 12; i++)
            {
                float along = i / 12f, out_ = Part(grown, along, along + 0.12f) * (0.7f + 0.3f * tight);
                if (out_ <= 0) continue;
                Vector2 at = On(along), way = Vector2.Normalize(On(along + 0.01f) - On(along - 0.01f)), across = new Vector2(-way.Y, way.X) * (i % 2 == 0 ? 1 : -1);
                yield return new Facet([at + way * 6, at + across * (8 + 17 * out_) + way * 3, at - way * 5], thorn, gone);
            }
        }
        // Where they tighten.
        float squeeze = Part(time, 5, 8) * (1 - Part(time, 8, 16));
        if (squeeze > 0) yield return new Glow(field.Target, 250, bright, 0.45f * squeeze);
        for (int leaf = 0; leaf < 16; leaf++)
        {
            float age = time - Between(leaf + 100, 2, 12);
            if (age is < 0 or > 18) continue;
            var at = field.Target + new Vector2(Between(leaf + 200, -0.5f, 0.5f) * field.Card.X + 15 * MathF.Sin(age * 0.4f + leaf), Between(leaf + 300, -0.45f, 0.2f) * field.Card.Y + age * 5);
            Vector2 long_ = Around(age * 0.25f + leaf) * 11, wide = new Vector2(-long_.Y, long_.X) * 0.42f;
            yield return new Facet([at + long_, at + wide, at - long_, at - wide], leaf % 2 == 0 ? green : bright, 1 - Part(age, 9, 18));
        }
    }
}
