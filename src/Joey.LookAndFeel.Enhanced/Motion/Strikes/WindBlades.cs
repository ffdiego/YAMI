using System.Numerics;

namespace Joey.LookAndFeel.Enhanced.Motion.Strikes;

/// <summary>Winged Beasts: beats of the wings send blades of wind across the table; each one cuts and goes on.</summary>
public sealed class WindBlades(int seed) : BattleStrike(seed)
{
    private const int Blades = 6;
    private static readonly StrikeTint air = new(130, 235, 215), pale = new(232, 255, 250);

    public override float Lunge => 0.35f;

    public override IEnumerable<StrikeMark> At(float time, StrikeField field)
    {
        for (int blade = 0; blade < Blades; blade++)
        {
            float age = time - (-5 + blade * 2.6f), high = Between(blade, -0.3f, 0.3f) * field.Card.Y, tilt = Between(blade + 10, -0.45f, 0.45f);
            if (age < 0) continue;
            var way = Around(tilt * 0.5f) * new Vector2(field.Forward, 1);
            var hit = field.Target + new Vector2(0, high);
            if (age < 9)
            {
                // Past the card and out.
                var middle = hit + way * ((age / 5 - 1) * MathF.Abs(field.Target.X - field.From.X));
                float light = MathF.Min(1, age) * (1 - Part(age, 6, 9)), radius = 74;
                var points = new (Vector2, float)[15];
                foreach (var (width, tint, strength) in new[] { (40f, air, 0.7f), (12f, pale, 1f) })
                {
                    for (int i = 0; i < points.Length; i++)
                    {
                        float along = i / 14f * 2 - 1, turn = along * 1.15f + tilt;
                        points[i] = (middle + (Around(turn) - new Vector2(0.6f, 0)) * new Vector2(field.Forward, 1) * radius, width * (1 - along * along));
                    }
                    yield return new Ribbon([.. points], tint, strength * light);
                }
            }
            float cut = age - 4.5f;
            if (cut is < 0 or > 18) continue;
            var length = way * field.Card.X * 0.56f;
            float left = 1 - Part(cut, 5, 18);
            yield return new Ribbon(Cut(hit - length, hit + new Vector2(0, 5), hit + length, 11, Part(cut, 0, 1.5f)), new(10, 34, 34), 0.7f * left) { Covers = true };
            yield return new Ribbon(Cut(hit - length, hit + new Vector2(0, 5), hit + length, 9, Part(cut, 0, 1.5f)), pale, left * left);
        }
        // The air it leaves turning around the card.
        for (int i = 0; i < 9; i++)
        {
            float age = time - Between(i + 40, -1, 9);
            if (age is < 0 or > 14) continue;
            float part = age / 14, turn = Between(i + 60, 0, MathF.Tau) + age * 0.22f, radius = Between(i + 80, 70, 150);
            var points = new (Vector2, float)[10];
            for (int k = 0; k < points.Length; k++) points[k] = (field.Target + Around(turn + k * 0.11f) * new Vector2(radius, radius * 0.72f), 5 * MathF.Sin(k / 9f * MathF.PI));
            yield return new Ribbon(points, pale, 0.7f * MathF.Sin(part * MathF.PI));
        }
    }
}
