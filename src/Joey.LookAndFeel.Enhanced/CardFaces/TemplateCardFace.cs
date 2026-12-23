using System.Buffers.Binary;
using System.Numerics;
using Raylib_cs;

namespace Joey.LookAndFeel.Enhanced.CardFaces;

/// <summary>
/// A template font with its vertical metrics in ems. raylib sizes a font so that ascent − descent equals the
/// requested size, while the card makers' canvas sizes it by the em: <see cref="EmRatio"/> converts.
/// </summary>
public readonly record struct TemplateFont(Font Font, float Ascent, float Descent)
{
    /// <summary>(ascent − descent) / unitsPerEm, from the hhea and head tables.</summary>
    public float EmRatio => Ascent - Descent;

    /// <summary>Reads hhea ascender/descender and head unitsPerEm of a TrueType/OpenType file.</summary>
    public static (float Ascent, float Descent) Metrics(ReadOnlySpan<byte> sfnt)
    {
        int tables = BinaryPrimitives.ReadUInt16BigEndian(sfnt[4..]);
        int head = -1, hhea = -1;
        for (int i = 0; i < tables; i++)
        {
            var record = sfnt.Slice(12 + i * 16, 16);
            if (record[..4].SequenceEqual("head"u8)) head = (int)BinaryPrimitives.ReadUInt32BigEndian(record[8..]);
            if (record[..4].SequenceEqual("hhea"u8)) hhea = (int)BinaryPrimitives.ReadUInt32BigEndian(record[8..]);
        }
        if (head < 0 || hhea < 0) throw new InvalidDataException("Font has no head/hhea table.");
        float em = BinaryPrimitives.ReadUInt16BigEndian(sfnt[(head + 18)..]);
        return (BinaryPrimitives.ReadInt16BigEndian(sfnt[(hhea + 4)..]) / em,
            BinaryPrimitives.ReadInt16BigEndian(sfnt[(hhea + 6)..]) / em);
    }
}

/// <summary>
/// GPU resources of a <see cref="CardTemplate"/>, loaded on the first composition and owned by the
/// <see cref="CardFaceRenderer"/>. Fonts are rasterized at about twice their size on the face.
/// </summary>
public sealed class TemplateAssets : IDisposable
{
    readonly Dictionary<string, Texture2D> textures = [];
    readonly List<Font> fonts = [];

    public required TemplateFont Name { get; init; }
    public required TemplateFont Body { get; init; }
    public required TemplateFont Italic { get; init; }
    public required TemplateFont Race { get; init; }
    public required TemplateFont Stats { get; init; }

    public Texture2D Texture(string name) => textures[name];

    public static TemplateAssets? Load(CardTemplate template, float scale)
    {
        if (!template.IsComplete) return null;
        var loaded = new List<Font>();
        TemplateFont? Load(string name, float drawnSize)
        {
            string path = template.FontPath(name)!;
            (float ascent, float descent) metrics;
            try { metrics = TemplateFont.Metrics(File.ReadAllBytes(path)); }
            catch (Exception ex) when (ex is IOException or InvalidDataException or ArgumentOutOfRangeException) { return null; }
            int size = Math.Clamp((int)MathF.Ceiling(drawnSize * (metrics.ascent - metrics.descent) * scale * 2.2f), 32, 192);
            var font = Raylib.LoadFontEx(path, size, SystemFonts.Latin, SystemFonts.Latin.Length);
            if (!Raylib.IsFontValid(font) || font.Texture.Id == Raylib.GetFontDefault().Texture.Id) return null;
            Raylib.GenTextureMipmaps(ref font.Texture);
            Raylib.SetTextureFilter(font.Texture, TextureFilter.Trilinear);
            loaded.Add(font);
            return new TemplateFont(font, metrics.ascent, metrics.descent);
        }
        TemplateFont? name = Load("ygo-en-name", 158), body = Load("ygo-en", 42), italic = Load("ygo-en-italic", 42),
            race = Load("ygo-en-race", 74), stats = Load("ygo-atk-def", 62);
        if (name is not { } n || body is not { } b || italic is not { } i || race is not { } r || stats is not { } s)
        {
            Console.Error.WriteLine("[enhanced] card template fonts did not load; keeping the procedural card frame.");
            foreach (var font in loaded) Raylib.UnloadFont(font);
            return null;
        }
        var assets = new TemplateAssets { Name = n, Body = b, Italic = i, Race = r, Stats = s };
        assets.fonts.AddRange(loaded);
        foreach (string image in CardTemplate.Images)
        {
            Texture2D texture;
            if (image.EndsWith(".svg", StringComparison.Ordinal))
                texture = SvgPathRaster.Load(template.ImagePath(image), scale * 2, Color.Black);
            else
            {
                texture = Raylib.LoadTexture(template.ImagePath(image));
                Raylib.GenTextureMipmaps(ref texture);
                Raylib.SetTextureFilter(texture, TextureFilter.Trilinear);
            }
            if (!Raylib.IsTextureValid(texture))
            {
                Console.Error.WriteLine($"[enhanced] card template image {image} did not load; keeping the procedural card frame.");
                assets.Dispose();
                return null;
            }
            assets.textures[image] = texture;
        }
        return assets;
    }

    public void Dispose()
    {
        foreach (var texture in textures.Values) Raylib.UnloadTexture(texture);
        textures.Clear();
        foreach (var font in fonts) Raylib.UnloadFont(font);
        fonts.Clear();
    }
}

/// <summary>
/// Text helpers of the template faces: like the card makers' CompressText, a line too long for its box is
/// squeezed horizontally instead of shrunk, and the card text is justified.
/// </summary>
public static class TemplateText
{
    /// <summary>Width of <paramref name="text"/> at <paramref name="size"/> without horizontal squeeze.</summary>
    public static float Measure(TemplateFont face, string text, float size, float spacing = 0)
    {
        var font = face.Font;
        float scale = size * face.EmRatio / font.BaseSize, width = 0;
        int count = 0;
        foreach (var rune in text.EnumerateRunes())
        {
            width += Advance(font, rune.Value) * scale + spacing;
            count++;
        }
        return count > 0 ? width - spacing : 0;
    }

    static float Advance(Font font, int codepoint)
    {
        var glyph = Raylib.GetGlyphInfo(font, codepoint);
        return glyph.AdvanceX != 0 ? glyph.AdvanceX : Raylib.GetGlyphAtlasRec(font, codepoint).Width;
    }

    /// <summary>
    /// Draws <paramref name="text"/> in a line box whose top-left is <paramref name="at"/> and whose height is
    /// <paramref name="lineHeight"/> ems (the ascent sits half the leading below the top, as on a canvas),
    /// squeezed horizontally by <paramref name="scaleX"/>.
    /// </summary>
    public static float Draw(TemplateFont face, string text, Vector2 at, float size, float scaleX, float spacing, Color color,
        float lineHeight = 1)
    {
        var font = face.Font;
        float scale = size * face.EmRatio / font.BaseSize, x = at.X;
        at.Y += (lineHeight - face.EmRatio) * size / 2;
        foreach (var rune in text.EnumerateRunes())
        {
            int codepoint = rune.Value;
            if (codepoint != ' ')
            {
                var glyph = Raylib.GetGlyphInfo(font, codepoint);
                var source = Raylib.GetGlyphAtlasRec(font, codepoint);
                float pad = font.GlyphPadding;
                var destination = new Rectangle(
                    x + (glyph.OffsetX - pad) * scale * scaleX, at.Y + (glyph.OffsetY - pad) * scale,
                    (source.Width + 2 * pad) * scale * scaleX, (source.Height + 2 * pad) * scale);
                var padded = new Rectangle(source.X - pad, source.Y - pad, source.Width + 2 * pad, source.Height + 2 * pad);
                Raylib.DrawTexturePro(font.Texture, padded, destination, Vector2.Zero, 0, color);
            }
            x += (Advance(font, codepoint) * scale + spacing) * scaleX;
        }
        return x - at.X;
    }

    /// <summary>From the top of the line box <see cref="Draw"/> takes to the middle of the capitals.</summary>
    public static float CapitalMiddle(TemplateFont face, float size, float lineHeight)
    {
        float scale = size * face.EmRatio / face.Font.BaseSize;
        return (lineHeight - face.EmRatio) * size / 2 + (Raylib.GetGlyphInfo(face.Font, 'H').OffsetY + Raylib.GetGlyphAtlasRec(face.Font, 'H').Height / 2) * scale;
    }

    /// <summary>One line in a box of <paramref name="width"/>: squeezed when it does not fit.</summary>
    public static void Fit(TemplateFont font, string text, Vector2 at, float width, float size, float spacing, Color color,
        bool alignRight = false, float lineHeight = 1)
    {
        float natural = Measure(font, text, size, spacing);
        float scaleX = natural > width ? width / natural : 1;
        if (alignRight) at.X -= natural * scaleX;
        Draw(font, text, at, size, scaleX, spacing, color, lineHeight);
    }

    /// <summary>
    /// Card text in a box: at <paramref name="size"/>, then at <paramref name="small"/>, then squeezed until the
    /// lines fit the height. Lines are justified except the last of each paragraph.
    /// </summary>
    public static void Paragraph(TemplateFont font, string text, Rectangle box, float size, float small, float lineHeight,
        Color color)
    {
        float scaleX = 1;
        List<(string Line, bool Last)> lines = Wrap(font, text, size, box.Width);
        if (lines.Count * size * lineHeight > box.Height)
        {
            size = small;
            lines = Wrap(font, text, size, box.Width);
            while (lines.Count * size * lineHeight > box.Height && scaleX > 0.5f)
            {
                scaleX -= 0.03f;
                lines = Wrap(font, text, size, box.Width / scaleX);
            }
        }
        float y = box.Y;
        float space = Measure(font, " ", size);
        foreach (var (line, last) in lines)
        {
            string[] words = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            float natural = Measure(font, line, size);
            if (last || words.Length < 2) Draw(font, line, new(box.X, y), size, scaleX, 0, color, lineHeight);
            else
            {
                float gap = space + (box.Width / scaleX - natural) / (words.Length - 1);
                float x = box.X;
                foreach (string word in words)
                {
                    Draw(font, word, new(x, y), size, scaleX, 0, color, lineHeight);
                    x += (Measure(font, word, size) + gap) * scaleX;
                }
            }
            y += size * lineHeight;
        }
    }

    static List<(string, bool)> Wrap(TemplateFont font, string text, float size, float width)
    {
        var lines = new List<(string, bool)>();
        foreach (string paragraph in text.Split('\n'))
        {
            string line = "";
            foreach (string word in paragraph.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                string candidate = line.Length == 0 ? word : line + " " + word;
                if (line.Length > 0 && Measure(font, candidate, size) > width)
                {
                    lines.Add((line, false));
                    line = word;
                }
                else line = candidate;
            }
            lines.Add((line, true));
        }
        return lines;
    }
}
