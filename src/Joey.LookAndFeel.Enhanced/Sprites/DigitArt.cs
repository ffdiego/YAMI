namespace Joey.LookAndFeel.Enhanced.Sprites;

/// <summary>E18: the small outlined digits of the table (ATK/DEF, piles, counters), redrawn in the same cells and colours.</summary>
public static class DigitArt
{
    private readonly record struct Look(uint Top, uint Bottom, uint Edge);

    private static Look? For(string resource) => resource.ToLowerInvariant() switch
    {
        @"j\duel\font\duel_fontm.bmp" or @"j\duel\font\duel_fonts.bmp" => new(0xFFFFFF, 0xF2F2F2, 0x101010),
        @"j\duel\font\duel_fontm_b.bmp" => new(0x9CF6FF, 0x62D2FF, 0x003A84),
        @"j\duel\font\duel_fontm_r.bmp" => new(0xFFA0A0, 0xFFE4F2, 0x740018),
        @"j\duel\font\duel_fontm_y.bmp" => new(0xFFFF48, 0xFFC034, 0x301000),
        _ => null,
    };

    public static bool Has(string resource) => For(resource) is not null;

    /// <param name="light">The share of the light the original leaves in the digits of an idle position.</param>
    public static VectorCanvas Draw(string resource, int width, int height, float scale, float light, NarrowLettering letters)
    {
        var look = For(resource) ?? throw new ArgumentException("Not a digit strip: " + resource, nameof(resource));
        var canvas = new VectorCanvas(width, height, scale);
        // Ten digits, and in some strips the slash; each has one pixel of outline on every side.
        int cells = width % 11 == 0 ? 11 : 10;
        float cell = width / (float)cells;
        uint Dim(uint color) => (uint)((color >> 16 & 255) * light) << 16 | (uint)((color >> 8 & 255) * light) << 8 | (uint)((color & 255) * light);
        for (int i = 0; i < cells; i++)
        {
            string text = i == 10 ? "/" : i.ToString(System.Globalization.CultureInfo.InvariantCulture);
            float across = i switch { 1 => cell * 0.4f, 10 => cell * 0.55f, _ => cell - 2 };
            var ink = letters.Mask(canvas, text, i * cell + (cell - across) / 2, 1, across, height - 2);
            canvas.Paint(VectorCanvas.Both(canvas.Grow(ink, 0.95f), canvas.Polygon(default, new(i * cell, 0), new((i + 1) * cell, 0), new((i + 1) * cell, height), new(i * cell, height))), Dim(look.Edge));
            canvas.Paint(ink, p => Dim(VectorCanvas.Blend(p.Y / height, (0.2f, look.Top), (0.8f, look.Bottom))));
        }
        return canvas;
    }
}
