using System.Numerics;

namespace Joey.LookAndFeel.Enhanced.Motion;

/// <summary>
/// E16: a monster summoned with Tributes goes from the hand to over its own zone, stays there raised long enough to be seen, is drawn
/// up, and falls straight down onto it. It hits at full speed: the blow on the table (E14) starts on the update this ends. Its size and
/// its place on the screen both come from its height, as for a card that turns over (<see cref="TurningCard"/>).
/// </summary>
/// <param name="hand">The middle of the card where it leaves the hand.</param>
/// <param name="zone">The middle of its zone.</param>
/// <param name="handScale">Sizes, 1 being a card as large as the detail panel's.</param>
public sealed class TributeLanding(Vector2 hand, Vector2 zone, float handScale, float zoneScale, int tributes)
{
    public const int Rise = 14, Hold = 28, DrawUp = 8, Fall = 4, Updates = Rise + Hold + DrawUp + Fall;

    /// <summary>How large it is seen while it is raised.</summary>
    public const float ShownScale = 0.62f;
    /// <summary>The eye's height over the table, in pixels of it.</summary>
    private const float Eye = 420, SeenUp = 0.16f;

    private readonly float highest = tributes > 1 ? 0.84f : 0.74f;

    private static float Risen(float update) => ActivationShowcase.Ease(update / Rise);
    private static float Drawn(float update) => ActivationShowcase.Ease((update - Rise - Hold) / DrawUp);
    /// <summary>Faster and faster until it hits.</summary>
    private static float Fallen(float update)
    {
        float t = Math.Clamp((update - Rise - Hold - DrawUp) / Fall, 0, 1);
        return t * t;
    }

    private float HeightFor(float scale) => Eye * (1 - zoneScale / scale);

    /// <summary>Over the table, once it is above its zone.</summary>
    public float Height(float update) => float.Lerp(HeightFor(ShownScale), HeightFor(highest), Drawn(update)) * Risen(update) * (1 - Fallen(update));

    public Vector2 Center(float update) => Vector2.Lerp(hand, zone - new Vector2(0, SeenUp * Height(update)), Risen(update));

    public float Scale(float update)
    {
        float over = zoneScale * Eye / (Eye - Height(update));
        return update < Rise ? float.Lerp(handScale, ShownScale, Risen(update)) : over;
    }

    /// <summary>Where its shadow is on the table, how large, and how dark from 0 to 1: it closes in as the card falls.</summary>
    public (Vector2 Center, float Scale, float Dark) Shadow(float update)
    {
        float height = Height(update), high = height / HeightFor(ShownScale);
        return (Vector2.Lerp(hand, zone, Risen(update)) + new Vector2(0.18f, 0.2f) * height, zoneScale * (1 + 0.35f * high), Risen(update) * (1 - 0.45f * MathF.Min(1, high)));
    }

    /// <summary>0 as it lies on its owner's side, 1 upright to the player. The far side's card turns back before it falls, not as it does.</summary>
    public static float Upright(float update) => Risen(update) * (1 - Drawn(update));

    /// <summary>It leans back before the blow, and lands straight.</summary>
    public static float Lean(float update) => -6 * Drawn(update) * (1 - Fallen(update));

    /// <summary>The far side's card leaves the hand face-down. 0 its back, 1 its face.</summary>
    public static float FaceUp(float update) => ActivationShowcase.Ease((update - 2) / (Rise - 2));

    /// <summary>The table darkens while the card is shown, 0 to 1.</summary>
    public static float Dark(float update) => Risen(update) * (1 - Fallen(update));
}
