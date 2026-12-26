using System.Numerics;

namespace YAMI.LookAndFeel.Enhanced.Motion.Strikes;

public readonly record struct StrikeTint(byte Red, byte Green, byte Blue);

/// <summary>Something a strike leaves on the screen: light, added to what is under it, unless it covers it.</summary>
public abstract record StrikeMark(StrikeTint Tint, float Opacity)
{
    public bool Covers { get; init; }
}

/// <summary>A band through these points, soft at the sides, as wide at each point as it says.</summary>
public sealed record Ribbon((Vector2 At, float Width)[] Points, StrikeTint Tint, float Opacity) : StrikeMark(Tint, Opacity);

/// <summary>A round soft spot.</summary>
public sealed record Glow(Vector2 At, float Size, StrikeTint Tint, float Opacity) : StrikeMark(Tint, Opacity);

/// <summary>A solid shape with straight sides, in order around it and without hollows: stone, thorn, fang. It covers.</summary>
public sealed record Facet : StrikeMark
{
    public Vector2[] Corners { get; }
    public Facet(Vector2[] corners, StrikeTint tint, float opacity) : base(tint, opacity) => (Corners, Covers) = (corners, true);
}

/// <summary>Where the blow goes: from the front of the attacker's card to the middle of the other one.</summary>
/// <param name="Card">Size of a card in the scene.</param>
public readonly record struct StrikeField(Vector2 From, Vector2 Target, Vector2 Card)
{
    /// <summary>1 when the attacker is on the left, -1 on the right.</summary>
    public float Forward => Target.X >= From.X ? 1 : -1;
}

/// <summary>
/// E15: how a monster strikes in the battle scene (E12), one class for each manner. A strike only says what is seen at each
/// moment; the App draws it, and neither the length of the scene nor the result of the battle depends on it. To add one,
/// derive from this class and list its monster types in <see cref="BattleStrikes"/>.
/// </summary>
public abstract class BattleStrike(int seed)
{
    /// <summary>The first and the last moment anything may be seen, in updates from the blow.</summary>
    public const float Earliest = -12, Latest = 40;

    protected static readonly StrikeTint White = new(255, 255, 255);

    /// <summary>How much of the way to the other card the attacker goes: 1 strikes with its body, less stays and shoots.</summary>
    public virtual float Lunge => 1;

    /// <param name="time">Updates since the blow; before it, negative.</param>
    public abstract IEnumerable<StrikeMark> At(float time, StrikeField field);

    /// <summary>Always the same number, 0 to 1, for the same strike and index: a scene may be drawn at any moment, twice.</summary>
    protected float Chance(int index)
    {
        uint value = unchecked((uint)(seed * 73856093) ^ (uint)(index * 19349663) + 0x9E3779B9);
        value = (value ^ value >> 16) * 0x45D9F3B;
        value = (value ^ value >> 16) * 0x45D9F3B;
        return ((value ^ value >> 16) & 0xFFFFFF) / (float)0x1000000;
    }

    protected float Between(int index, float from, float to) => from + (to - from) * Chance(index);

    protected static Vector2 Around(float turn) => new(MathF.Cos(turn), MathF.Sin(turn));

    /// <summary>A closed band around a middle. <paramref name="corners"/>: 40 for a circle, 3 for a triangle.</summary>
    protected static Ribbon Ring(Vector2 middle, float radius, float width, StrikeTint tint, float opacity, float turn = 0, int corners = 40)
    {
        // One point more than a round trip, so that the ends meet at the same angle.
        var points = new (Vector2, float)[corners + 2];
        for (int i = 0; i < points.Length; i++) points[i] = (middle + Around(turn + i * MathF.Tau / corners) * radius, width);
        return new(points, tint, opacity);
    }

    protected static StrikeTint Mix(StrikeTint from, StrikeTint to, float part)
    {
        byte One(byte a, byte b) => (byte)(a + (b - a) * Math.Clamp(part, 0, 1));
        return new(One(from.Red, to.Red), One(from.Green, to.Green), One(from.Blue, to.Blue));
    }

    protected static float Part(float value, float from, float to) => Math.Clamp((value - from) / (to - from), 0, 1);

    /// <summary>A curve through three points, thin at both ends, as far as it has been cut: 0 nothing, 1 all of it.</summary>
    protected static (Vector2 At, float Width)[] Cut(Vector2 from, Vector2 bend, Vector2 to, float width, float drawn)
    {
        const int steps = 18;
        var points = new (Vector2, float)[steps + 1];
        for (int i = 0; i <= steps; i++)
        {
            float t = drawn * i / steps, back = 1 - t;
            // Thin where it starts and at its moving end.
            float body = MathF.Min(1, t * 5) * MathF.Min(1, (drawn - t) * 6 + 0.02f);
            points[i] = (from * (back * back) + bend * (2 * back * t) + to * (t * t), width * body);
        }
        return points;
    }
}
