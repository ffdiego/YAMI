using System.Numerics;

namespace Joey.LookAndFeel.Enhanced.Motion;

/// <summary>
/// E16: a monster summoned with Tributes is shown large, as an activated Spell is, drawn back, and slammed onto its zone. It
/// lands at full speed: the shockwave (E14) starts on the update this ends.
/// </summary>
/// <param name="hand">The middle of the card where it leaves the hand.</param>
/// <param name="shown">Where it is shown.</param>
/// <param name="zone">The middle of its zone.</param>
/// <param name="handScale">Sizes, 1 being the card as it is shown.</param>
public sealed class TributeLanding(Vector2 hand, Vector2 shown, Vector2 zone, float handScale, float zoneScale, int tributes)
{
    public const int Rise = 14, Hold = 20, DrawBack = 9, Slam = 5, Updates = Rise + Hold + DrawBack + Slam;

    /// <summary>How much it grows, nearer to the eye, before it comes down.</summary>
    private readonly float reach = tributes > 1 ? 0.3f : 0.18f;

    private static float Risen(float update) => ActivationShowcase.Ease(update / Rise);
    private static float Drawn(float update) => ActivationShowcase.Ease((update - Rise - Hold) / DrawBack);
    /// <summary>Faster and faster until it hits.</summary>
    private static float Fallen(float update)
    {
        float t = Math.Clamp((update - Rise - Hold - DrawBack) / Slam, 0, 1);
        return t * t;
    }

    public Vector2 Center(float update)
    {
        var top = shown + (shown - zone) * (0.12f * Drawn(update));
        return Vector2.Lerp(Vector2.Lerp(hand, top, Risen(update)), zone, Fallen(update));
    }

    public float Scale(float update)
    {
        float top = 1 + reach * Drawn(update);
        return float.Lerp(float.Lerp(handScale, top, Risen(update)), zoneScale, Fallen(update));
    }

    /// <summary>0 as it lies on its owner's side, 1 upright to the player.</summary>
    public static float Upright(float update) => Risen(update) * (1 - Fallen(update));

    /// <summary>It leans back before the blow, and lands straight.</summary>
    public float Lean(float update) => (shown.X <= zone.X ? -1 : 1) * 7 * Drawn(update) * (1 - Fallen(update));

    /// <summary>The far side's card leaves the hand face-down. 0 its back, 1 its face.</summary>
    public static float FaceUp(float update) => ActivationShowcase.Ease((update - 2) / (Rise - 2));

    /// <summary>The table darkens while the card is shown, 0 to 1.</summary>
    public static float Dark(float update) => Risen(update) * (1 - Fallen(update));
}
