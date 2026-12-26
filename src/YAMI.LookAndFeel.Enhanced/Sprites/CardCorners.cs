namespace YAMI.LookAndFeel.Enhanced.Sprites;

/// <summary>
/// The rounded corners of a card seen from the front or the back, in the proportion YGOPRODECK shows them with: 12 pixels on
/// a card 440 wide. Only the alpha changes.
/// </summary>
public static class CardCorners
{
    public static float Radius(float cardWidth) => cardWidth * 12 / 440;

    /// <summary>How much of this pixel of a <paramref name="width"/>×<paramref name="height"/> card is inside it, 0 to 1.</summary>
    public static float Coverage(int x, int y, int width, int height)
    {
        float radius = Radius(width);
        float inX = Math.Min(x, width - 1 - x) + 0.5f, inY = Math.Min(y, height - 1 - y) + 0.5f;
        if (inX >= radius || inY >= radius) return 1;
        return Math.Clamp(radius - MathF.Sqrt((radius - inX) * (radius - inX) + (radius - inY) * (radius - inY)) + 0.5f, 0, 1);
    }

    public static void Round(Span<byte> rgba, int width, int height)
    {
        int corner = (int)MathF.Ceiling(Radius(width));
        for (int y = 0; y < height; y++)
        {
            if (y >= corner && y < height - corner) continue;
            for (int x = 0; x < width; x++)
            {
                if (x >= corner && x < width - corner) continue;
                int alpha = (y * width + x) * 4 + 3;
                rgba[alpha] = (byte)MathF.Round(rgba[alpha] * Coverage(x, y, width, height));
            }
        }
    }
}
