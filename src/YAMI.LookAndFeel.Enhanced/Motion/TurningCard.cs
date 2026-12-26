using System.Numerics;

namespace YAMI.LookAndFeel.Enhanced.Motion;

/// <summary>
/// E9: a card turning over on the table, seen in perspective from above. The original narrows the image by a cosine; this
/// takes the same updates. The table is solid: the card does not spin around its middle, which would push half of it
/// through, but rises with its lowest edge or corner always resting on it.
/// <para>A turn over is one half turn around a line on the table. A card that keeps its position tips over an edge; one
/// that also goes from Defense to Attack Position tips over a corner, around the diagonal, and arrives upright: no
/// separate rotation is needed.</para>
/// </summary>
public readonly struct TurningCard
{
    /// <summary>The eye's height over the table, in card heights. Lower is more dramatic.</summary>
    public const float Eye = 3f;
    /// <summary>The eye looks slightly from the player's side: what is higher is drawn further up.</summary>
    public const float Tilt = 0.2f;
    /// <summary>Where the light throws the shadow of a point, per unit of its height.</summary>
    public static readonly Vector2 ShadowSlope = new(0.35f, 0.4f);

    private readonly Vector2 center, across, down, axis, side;
    private readonly float eye, sine, cosine, reach;

    /// <param name="faceUp">How far the card is from face-down, 0, to face-up, 1.</param>
    /// <param name="upDegrees">Its rotation on the table when it lies face-up, clockwise.</param>
    /// <param name="downDegrees">The same when it lies face-down.</param>
    public TurningCard(Vector2 center, float width, float height, float faceUp, float upDegrees, float downDegrees)
    {
        FaceUp = Math.Clamp(faceUp, 0, 1);
        this.center = center;
        eye = Eye * height;
        across = Direction(upDegrees) * width;
        down = Direction(upDegrees + 90) * height;
        axis = Direction((upDegrees + downDegrees) / 2 + 90);
        // The side that rises first is the far one on the screen, or the right one when both are as far.
        side = new(-axis.Y, axis.X);
        if (side.Y > 0.001f || MathF.Abs(side.Y) <= 0.001f && side.X < 0) side = -side;
        (sine, cosine) = MathF.SinCos((1 - FaceUp) * MathF.PI);
        reach = (MathF.Abs(Vector2.Dot(across, side)) + MathF.Abs(Vector2.Dot(down, side))) / 2;
    }

    public float FaceUp { get; }
    public bool ShowsBack => FaceUp < 0.5f;
    /// <summary>Brightness of the face: full when flat, darker as it turns away from the light above.</summary>
    public float Light => 0.6f + 0.4f * MathF.Abs(cosine);
    public float Steepness => sine;

    /// <summary>A point of the card, from its top left corner (0, 0) to the bottom right one (1, 1) of its face, as it is
    /// seen, and its height over the table. The back's image runs the other way across: (1 - x, y).</summary>
    public (Vector2 Seen, Vector2 Shadow, float Height) At(float x, float y)
    {
        var flat = across * (x - 0.5f) + down * (y - 0.5f);
        float away = Vector2.Dot(flat, side);
        var ground = axis * Vector2.Dot(flat, axis) + side * (away * cosine);
        // Turned from face-down, the side away from the axis rises first; "reach" keeps the lowest point on the table.
        float height = Math.Max(0, reach * sine - away * sine);
        return (center + ground * (eye / (eye - height)) - new Vector2(0, Tilt * height), center + ground + ShadowSlope * height, height);
    }

    private static Vector2 Direction(float degrees)
    {
        var (sine, cosine) = MathF.SinCos(degrees * MathF.PI / 180);
        return new(cosine, sine);
    }
}
