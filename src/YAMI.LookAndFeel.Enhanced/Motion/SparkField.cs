using System.Numerics;

namespace YAMI.LookAndFeel.Enhanced.Motion;

/// <summary>What on the table gives off light or dust.</summary>
public enum LightBurst { Activation, Summon, Impact, Shatter }

/// <summary>One speck: where it is, how large and how bright, 0 to 1.</summary>
public readonly record struct Spark(Vector2 At, float Size, float Brightness, byte Red, byte Green, byte Blue);

/// <summary>
/// E10: a few specks around what happens on the table, as a model without raylib. They are only drawn: nothing waits for
/// them, and there are never more than <see cref="Capacity"/>. The table is seen from above, so there is no falling; the
/// specks spread, slow down and fade.
/// </summary>
public sealed class SparkField(Random random)
{
    public const int Capacity = 320;

    private struct Speck
    {
        public Vector2 At, Speed;
        public float Age, Life, Size, Drag;
        public (byte R, byte G, byte B) Tint;
    }

    private readonly List<Speck> specks = [];

    public int Count => specks.Count;

    /// <param name="card">Size of the card, along the screen.</param>
    public void Add(LightBurst kind, Vector2 center, Vector2 card)
    {
        var (count, life, speed, size) = kind switch
        {
            LightBurst.Activation => (26, 0.9f, 26f, 5f),
            LightBurst.Summon => (34, 0.7f, 90f, 7f),
            LightBurst.Impact => (40, 0.45f, 260f, 4.5f),
            _ => (44, 0.8f, 130f, 4f),
        };
        for (int i = 0; i < count; i++)
        {
            float turn = Next(0, MathF.Tau), strength = Next(0.4f, 1);
            var outward = new Vector2(MathF.Cos(turn), MathF.Sin(turn));
            // From the card's rim, except for the blow, which starts where the sword lands.
            var rim = kind == LightBurst.Impact ? outward * 4 : Rim(outward, card / 2) * (kind == LightBurst.Shatter ? Next(0.2f, 1) : 1);
            var move = outward * (speed * strength);
            if (kind == LightBurst.Activation) move += new Vector2(0, -34 * strength); // drifts up, as if off the card
            if (specks.Count == Capacity) specks.RemoveAt(0);
            specks.Add(new()
            {
                At = center + rim, Speed = move, Life = life * Next(0.6f, 1), Size = size * Next(0.5f, 1.2f), Drag = kind == LightBurst.Activation ? 1.2f : 4,
                Tint = kind switch
                {
                    LightBurst.Activation => (150, 235, 200),
                    LightBurst.Summon => (225, 205, 170),
                    LightBurst.Impact => (255, 214, 130),
                    _ => (255, 150, 90),
                },
            });
        }
    }

    public void Advance(float seconds)
    {
        if (seconds <= 0) return;
        for (int i = specks.Count - 1; i >= 0; i--)
        {
            var speck = specks[i];
            speck.Age += seconds;
            if (speck.Age >= speck.Life) { specks.RemoveAt(i); continue; }
            speck.At += speck.Speed * seconds;
            speck.Speed *= MathF.Exp(-speck.Drag * seconds);
            specks[i] = speck;
        }
    }

    public void Clear() => specks.Clear();

    public IEnumerable<Spark> Sparks()
    {
        foreach (var speck in specks)
        {
            float left = 1 - speck.Age / speck.Life;
            yield return new(speck.At, speck.Size * (0.5f + left / 2), left * left, speck.Tint.R, speck.Tint.G, speck.Tint.B);
        }
    }

    private float Next(float from, float to) => from + (to - from) * random.NextSingle();

    /// <summary>Where a line from the middle leaves a rectangle.</summary>
    private static Vector2 Rim(Vector2 direction, Vector2 half)
    {
        float x = MathF.Abs(direction.X) < 1e-4f ? float.MaxValue : half.X / MathF.Abs(direction.X);
        float y = MathF.Abs(direction.Y) < 1e-4f ? float.MaxValue : half.Y / MathF.Abs(direction.Y);
        return direction * MathF.Min(x, y);
    }
}
