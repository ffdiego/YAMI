using YAMI.LookAndFeel.Enhanced.CardFaces;
using Raylib_cs;

namespace YAMI.LookAndFeel.Enhanced.Sprites;

/// <summary>The words of the cursor's balloons and the digits of the table, from a narrow bold font of the system. No graphics card is used.</summary>
public sealed unsafe class NarrowLettering
{
    private readonly byte[]? font;

    public NarrowLettering()
    {
        if (SystemFonts.Find("LiberationSansNarrow-Bold.ttf", "ARIALNB.TTF", "NimbusSansNarrow-Bold.otf", "LiberationSans-Bold.ttf", "arialbd.ttf", "Arial Bold.ttf", "DejaVuSans-Bold.ttf") is not { } path) return;
        try { font = File.ReadAllBytes(path); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    public bool Available => font is not null;

    /// <summary>The words as a mask of the canvas: the capitals are this high and stand on the box's lower side, and the line is as wide as the box.</summary>
    public float[] Mask(VectorCanvas canvas, string words, float x, float y, float width, float height)
    {
        var mask = new float[canvas.Width * canvas.Height];
        if (font is null) return mask;
        int[] codes = [.. words.Distinct().Append('H').Distinct().Select(c => (int)c)];
        float capital = height * canvas.Scale;
        int size = Math.Max(8, (int)MathF.Round(capital * 1.4f));
        GlyphInfo* glyphs = Load(codes, size);
        if (glyphs is null) return mask;
        int H() => glyphs[Array.IndexOf(codes, 'H')].Image.Height;
        if (H() > 0 && Math.Abs(H() - capital) > 0.6f)
        {
            int better = Math.Max(8, (int)MathF.Round(size * capital / H()));
            Raylib.UnloadFontData(glyphs, codes.Length);
            glyphs = Load(codes, better);
            if (glyphs is null) return mask;
        }
        try
        {
            GlyphInfo Glyph(char c) => glyphs[Array.IndexOf(codes, c)];
            var stand = Glyph('H');
            int baseline = stand.OffsetY + stand.Image.Height, left = int.MaxValue, right = 0, pen = 0;
            foreach (char c in words)
            {
                var g = Glyph(c);
                if (c != ' ') (left, right) = (Math.Min(left, pen + g.OffsetX), Math.Max(right, pen + g.OffsetX + g.Image.Width));
                pen += g.AdvanceX;
            }
            if (right <= left) return mask;
            float narrow = width * canvas.Scale / (right - left), startX = (x + canvas.Margin) * canvas.Scale;
            int foot = (int)MathF.Round((y + height + canvas.Margin) * canvas.Scale);
            pen = -left;
            foreach (char c in words)
            {
                var g = Glyph(c);
                if (c != ' ' && g.Image.Data != null)
                {
                    var pixels = (byte*)g.Image.Data;
                    float from = startX + (pen + g.OffsetX) * narrow, to = from + g.Image.Width * narrow;
                    for (int row = 0; row < g.Image.Height; row++)
                    {
                        int ty = foot + g.OffsetY + row - baseline;
                        if ((uint)ty >= (uint)canvas.Height) continue;
                        for (int tx = Math.Max(0, (int)from); tx < Math.Min(canvas.Width, to); tx++)
                        {
                            // The share of the glyph's own columns that fall in this pixel.
                            float a = Math.Max(0, (tx - from) / narrow), b = Math.Min(g.Image.Width, (tx + 1 - from) / narrow), sum = 0;
                            for (int column = (int)a; column < b; column++)
                                sum += pixels[row * g.Image.Width + column] / 255f * (Math.Min(b, column + 1) - Math.Max(a, column));
                            ref float target = ref mask[ty * canvas.Width + tx];
                            target = Math.Min(1, target + sum * narrow);
                        }
                    }
                }
                pen += g.AdvanceX;
            }
        }
        finally { Raylib.UnloadFontData(glyphs, codes.Length); }
        return mask;
    }

    private GlyphInfo* Load(int[] codes, int size)
    {
        fixed (byte* data = font)
        fixed (int* wanted = codes)
            return Raylib.LoadFontData(data, font!.Length, size, wanted, codes.Length, FontType.Default);
    }
}
