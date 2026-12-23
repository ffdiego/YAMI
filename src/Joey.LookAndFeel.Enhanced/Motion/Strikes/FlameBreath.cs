using System.Numerics;

namespace Joey.LookAndFeel.Enhanced.Motion.Strikes;

/// <summary>Dragons: a breath of fire from the card, that spreads over the other one and goes up in smoke.</summary>
public sealed class FlameBreath(int seed) : BattleStrike(seed)
{
    private const int Puffs = 130;
    private const float Start = -9, End = 13, Flight = 7;

    /// <summary>It stays where it is and breathes.</summary>
    public override float Lunge => 0.25f;

    public override IEnumerable<StrikeMark> At(float time, StrikeField field)
    {
        var way = field.Target - field.From;
        var side = Vector2.Normalize(new Vector2(-way.Y, way.X));
        // The smoke first: the fire is over it.
        foreach (bool smoke in new[] { true, false })
            for (int i = 0; i < Puffs; i++)
            {
                float age = time - (Start + (End - Start) * i / Puffs), life = Between(i, 13, 20);
                if (age < 0 || age > life) continue;
                float part = age / life, gone = MathF.Min(1, age / Flight), late = MathF.Max(0, age - Flight);
                // A narrow stream that opens; on the card it curls outwards and up.
                float aside = Between(i + 300, -1, 1), spread = 6 + 62 * gone * gone + 5 * late;
                var at = field.From + way * (gone * Between(i + 600, 0.86f, 1.12f)) + side * (aside * spread) + Vector2.Normalize(way) * (Between(i + 900, -1, 1) * (44 * gone * gone + 3 * late))
                    + new Vector2(0, -2.6f * late);
                float size = 26 + 78 * MathF.Min(1, part * 1.5f);
                if (smoke)
                {
                    if (part > 0.45f) yield return new Glow(at + new Vector2(0, -14 * part), size * 1.15f, new(26, 20, 18), 0.22f * MathF.Sin((part - 0.45f) / 0.55f * MathF.PI)) { Dark = true };
                    continue;
                }
                var tint = part < 0.25f ? Mix(new(255, 244, 190), new(255, 190, 70), part / 0.25f)
                    : part < 0.6f ? Mix(new(255, 190, 70), new(255, 92, 22), (part - 0.25f) / 0.35f) : Mix(new(255, 92, 22), new(150, 22, 8), (part - 0.6f) / 0.4f);
                yield return new Glow(at, size, tint, 0.5f * (1 - part * part));
            }
    }

    private static StrikeTint Mix(StrikeTint from, StrikeTint to, float part)
    {
        byte One(byte a, byte b) => (byte)(a + (b - a) * part);
        return new(One(from.Red, to.Red), One(from.Green, to.Green), One(from.Blue, to.Blue));
    }
}
