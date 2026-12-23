using System.Numerics;

namespace Joey.LookAndFeel.Enhanced.Motion;

/// <summary>How a card on the table answers a shockwave: pushed along the table, turned a little, and thrown off it.</summary>
/// <param name="Lift">0 on the table; the share its image grows by, as if nearer to the eye.</param>
public readonly record struct Jolt(Vector2 Offset, float Degrees, float Lift);

/// <summary>
/// E14: a monster summoned with Tributes lands hard. The blow runs over the table from where it landed; each card jumps when
/// it arrives and trembles until it settles, the near ones a lot and the far ones a little. Two Tributes hit harder
/// and are felt further. Only a model: nothing in the duel waits for it, and nothing here draws.
/// </summary>
public sealed class Shockwave
{
    /// <summary>Pixels of the 800x600 table per second.</summary>
    public const float Speed = 760;
    private const float TrembleHertz = 8, SettleRate = 4.2f, SettleSeconds = 1.1f, FarthestCorner = 830;

    private readonly Vector2 center;
    private readonly float peak, reach;
    private float age;

    public Shockwave(Vector2 center, int tributes)
    {
        this.center = center;
        Tributes = Math.Max(1, tributes);
        (peak, reach) = Tributes == 1 ? (15f, 165f) : (26f, 260f);
    }

    public int Tributes { get; }
    public bool Over => age > FarthestCorner / Speed + SettleSeconds;
    public void Advance(float seconds) => age += Math.Max(0, seconds);

    /// <summary>The push at this distance, in pixels: strongest by the monster, less the further away.</summary>
    public float Strength(float distance) => peak * MathF.Exp(-distance / reach);

    /// <summary>A card with its middle at this point. The one that landed stays put.</summary>
    public Jolt At(Vector2 card)
    {
        var from = card - center;
        float distance = from.Length(), since = age - distance / Speed;
        if (distance < 1 || since <= 0 || since > SettleSeconds) return default;
        // It fades to nothing by the end, not only nearly so.
        float left = MathF.Exp(-SettleRate * since) * (1 - since / SettleSeconds), strength = Strength(distance) * left;
        float swing = MathF.Sin(since * TrembleHertz * MathF.Tau);
        // Each card leans its own way, always the same one, so that the row does not move as a block.
        float lean = MathF.Sin(card.X * 0.37f + card.Y * 0.71f) >= 0 ? 1 : -1;
        return new(from / distance * (strength * swing), lean * strength * 0.55f * MathF.Cos(since * TrembleHertz * 0.8f * MathF.Tau),
            strength * 0.008f * MathF.Abs(swing));
    }
}
