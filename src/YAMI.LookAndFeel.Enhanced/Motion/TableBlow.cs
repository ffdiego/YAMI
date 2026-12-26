using System.Numerics;

namespace YAMI.LookAndFeel.Enhanced.Motion;

/// <summary>A card thrown off the table for a moment.</summary>
/// <param name="Hop">How far its lowest point is over the table, in pixels of the 800x600 table.</param>
/// <param name="Axis">The line along the table it leans around, in degrees.</param>
/// <param name="Lean">How much it leans, in degrees; the sign tells to which side.</param>
/// <param name="Turn">Its turn flat on the table, in degrees.</param>
public readonly record struct Jolt(float Hop, float Axis, float Lean, float Turn);

/// <summary>
/// E14: a monster summoned with Tributes hits the table like a fist. Every card jumps at nearly the same moment, leans its own way by
/// chance, and falls back exactly where it was: none slides. The near ones and those of a blow with two Tributes jump more. Only a
/// model: nothing in the duel waits for it, and nothing here draws.
/// </summary>
public sealed class TableBlow
{
    /// <summary>Pixels of the table per second: the far corner answers about a tenth of a second later.</summary>
    public const float Speed = 7000;
    public const float Seconds = 0.8f, FirstHop = 0.27f, SecondHop = 0.15f;
    private const float RockHertz = 2.9f, SettleRate = 3.4f, Reach = 900, LatestStart = 0.04f, FarthestCorner = 830;

    private readonly Vector2 center;
    private readonly int seed;
    private readonly float lean, hop;
    private float age;

    /// <param name="seed">Which way each card leans in this blow.</param>
    public TableBlow(Vector2 center, int tributes, int seed)
    {
        (this.center, this.seed) = (center, seed);
        Tributes = Math.Max(1, tributes);
        (lean, hop) = Tributes == 1 ? (27f, 11f) : (38f, 19f);
    }

    public int Tributes { get; }
    public bool Over => age > FarthestCorner / Speed + LatestStart + Seconds;
    public void Advance(float seconds) => age += Math.Max(0, seconds);

    /// <summary>1 beside the monster, a little less further away: a fist shakes the whole table.</summary>
    public static float Strength(float distance) => MathF.Exp(-distance / Reach);

    /// <summary>A card with its middle at this point. The one that landed stays put.</summary>
    public Jolt At(Vector2 card)
    {
        float distance = Vector2.Distance(card, center);
        if (distance < 1) return default;
        var chance = new Random(HashCode(card));
        float Between(float low, float high) => low + (high - low) * chance.NextSingle();
        float since = age - distance / Speed - Between(0, LatestStart);
        float share = Strength(distance) * Between(0.7f, 1), axis = Between(0, 360), turn = Between(-9, 9);
        if (since <= 0 || since >= Seconds) return default;
        // It rocks once each way, and fades to nothing by the end, not only nearly so.
        float left = MathF.Exp(-SettleRate * since) * (1 - since / Seconds), rock = MathF.Sin(since * RockHertz * MathF.Tau) * left;
        return new(hop * share * Bounce(since), axis, lean * share * rock, turn * share * rock);
    }

    /// <summary>The first jump, and the small one after it, from 0 to 1.</summary>
    private static float Bounce(float since)
    {
        static float Arc(float t) => 4 * t * (1 - t);
        return since < FirstHop ? Arc(since / FirstHop) : since < FirstHop + SecondHop ? 0.22f * Arc((since - FirstHop) / SecondHop) : 0;
    }

    /// <summary>The same for a place during the whole blow, and other for its neighbour and for the next blow.</summary>
    private int HashCode(Vector2 card) => unchecked((seed * 397 ^ (int)MathF.Round(card.X)) * 397 ^ (int)MathF.Round(card.Y));
}

/// <summary>A card leaning over the table, as a change of the picture drawn flat: in perspective, seen as <see cref="TurningCard"/> is.</summary>
public static class LeaningCard
{
    /// <summary>The height of its middle: its lowest corner is the one at the hop's height.</summary>
    public static float Height(Jolt jolt, float width, float height, float degrees)
    {
        var (sine, cosine) = MathF.SinCos((degrees - jolt.Axis) * MathF.PI / 180);
        // How far the corners are from the axis, on a card that lies turned by "degrees".
        float away = (MathF.Abs(sine) * width + MathF.Abs(cosine) * height) / 2;
        return jolt.Hop + away * MathF.Abs(MathF.Sin(jolt.Lean * MathF.PI / 180));
    }

    /// <summary>
    /// For a column (x, y, 0, 1) of the drawing. The depth it gives is always half of the way in, so that nothing is cut off.
    /// </summary>
    /// <param name="middle">The card's middle, in the units of the drawing; <paramref name="unit"/> of them make a pixel of the table.</param>
    /// <param name="height">From <see cref="Height"/>.</param>
    /// <param name="tall">The card's height on the table: the eye is as many of them away as for a card that turns over.</param>
    public static Matrix4x4 Projection(Jolt jolt, Vector2 middle, float unit, float height, float tall)
    {
        const float circle = MathF.PI / 180;
        float eye = TurningCard.Eye * tall * unit, up = height * unit;
        var (turnSine, turnCosine) = MathF.SinCos(jolt.Turn * circle);
        var (axisY, axisX) = MathF.SinCos(jolt.Axis * circle);
        var (leanSine, leanCosine) = MathF.SinCos(jolt.Lean * circle);
        // The columns of p -> (ground, height) for p from the middle: turned flat, then squeezed across the axis and raised there.
        (float X, float Y, float Z) Column(float x, float y)
        {
            (x, y) = (x * turnCosine - y * turnSine, x * turnSine + y * turnCosine);
            float along = x * axisX + y * axisY, across = -x * axisY + y * axisX;
            float ground = across * leanCosine;
            return (along * axisX - ground * axisY, along * axisY + ground * axisX, across * leanSine);
        }
        var right = Column(1, 0);
        var down = Column(0, 1);
        // seen = middle + (ground - tilt * z) * eye / (eye - z), as rows over the common divisor.
        const float tilt = TurningCard.Tilt;
        (float X, float Y, float W) Row((float X, float Y, float Z) c) => (c.X, c.Y - tilt * c.Z, -c.Z / eye);
        var (ax, ay, aw) = Row(right);
        var (bx, by, bw) = Row(down);
        float cx = 0, cy = -tilt * up, cw = 1 - up / eye;
        // From the middle to the drawing's own corner, before and after.
        (cx, cy, cw) = (cx - ax * middle.X - bx * middle.Y, cy - ay * middle.X - by * middle.Y, cw - aw * middle.X - bw * middle.Y);
        (ax, bx, cx) = (ax + middle.X * aw, bx + middle.X * bw, cx + middle.X * cw);
        (ay, by, cy) = (ay + middle.Y * aw, by + middle.Y * bw, cy + middle.Y * cw);
        return new(
            ax, bx, 0, cx,
            ay, by, 0, cy,
            -aw / 2, -bw / 2, 0, -cw / 2,
            aw, bw, 0, cw);
    }
}
