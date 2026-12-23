using System.Buffers.Binary;
using System.Numerics;
using Joey.Core;
using Joey.LookAndFeel.Enhanced.Text;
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
/// The images of a <see cref="CardTemplate"/>, read once for every renderer that uses the same packs: the frames alone are
/// some 15 MB each on the graphics card.
/// </summary>
sealed class TemplateImages
{
    static readonly Dictionary<ResourcePacks, TemplateImages> shared = [];
    readonly ResourcePacks packs;
    readonly Dictionary<string, Texture2D> textures = [];
    readonly Task<Queue<(string Name, Image Image)>?> reading;
    int users;

    TemplateImages(CardTemplate template)
    {
        packs = template.Packs;
        reading = Task.Run(() =>
        {
            if (!template.IsComplete) return null;
            var images = new (string, Image)[CardTemplate.Images.Length];
            Parallel.For(0, images.Length, new ParallelOptions { MaxDegreeOfParallelism = 3 }, i =>
            {
                string name = CardTemplate.Images[i];
                // The one drawing among the photographs is rasterized for each size, with the fonts.
                images[i] = (name, name.EndsWith(".svg", StringComparison.Ordinal) ? default : Raylib.LoadImageFromMemory(Path.GetExtension(name), template.Image(name)!.Read()));
            });
            return new Queue<(string, Image)>(images);
        });
    }

    public static TemplateImages Share(CardTemplate template)
    {
        if (!shared.TryGetValue(template.Packs, out var images)) shared[template.Packs] = images = new(template);
        images.users++;
        return images;
    }

    public Texture2D this[string name] => textures[name];

    /// <summary>Uploads one image. True when there is nothing left to do; <paramref name="failed"/> says how it ended.</summary>
    public bool Advance(out bool failed)
    {
        failed = false;
        if (!reading.IsCompleted) return false;
        if (reading.IsFaulted || reading.Result is not { } left) { failed = true; return true; }
        if (left.Count == 0)
        {
            failed = CardTemplate.Images.Any(name => !name.EndsWith(".svg", StringComparison.Ordinal) && !textures.ContainsKey(name));
            return true;
        }
        var (name, image) = left.Dequeue();
        if (image.Width == 0) return false;
        var texture = Raylib.LoadTextureFromImage(image);
        Raylib.UnloadImage(image);
        if (Raylib.IsTextureValid(texture))
        {
            Raylib.GenTextureMipmaps(ref texture);
            Raylib.SetTextureFilter(texture, TextureFilter.Trilinear);
            textures[name] = texture;
        }
        else Console.Error.WriteLine($"[enhanced] card template image {name} did not load; keeping the procedural card frame.");
        return false;
    }

    public void Release()
    {
        if (--users > 0) return;
        shared.Remove(packs);
        reading.ContinueWith(static _ => { }).Wait();
        if (reading.IsCompletedSuccessfully && reading.Result is { } left)
            foreach (var (_, image) in left) if (image.Width > 0) Raylib.UnloadImage(image);
        foreach (var texture in textures.Values) Raylib.UnloadTexture(texture);
        textures.Clear();
    }
}

/// <summary>
/// GPU resources of a <see cref="CardTemplate"/>, owned by the <see cref="CardFaceRenderer"/>. Files are read and fonts rasterized, at
/// about twice their size on the face, on other threads; the drawing thread only uploads, one piece at a time.
/// </summary>
public sealed class TemplateAssets : IDisposable
{
    static readonly (string Name, float Size)[] faces = [("ygo-en-name", 158), ("ygo-en", 42), ("ygo-en-italic", 42), ("ygo-en-race", 74), ("ygo-atk-def", 62)];

    readonly TemplateImages images;
    readonly Task<(List<(RasterFont Font, float Ascent, float Descent)> Fonts, Image Rule)?> reading;
    readonly List<TemplateFont> fonts = [];
    Texture2D? rule;

    public TemplateFont Name => fonts[0];
    public TemplateFont Body => fonts[1];
    public TemplateFont Italic => fonts[2];
    public TemplateFont Race => fonts[3];
    public TemplateFont Stats => fonts[4];

    public Texture2D Texture(string name) => name.EndsWith(".svg", StringComparison.Ordinal) ? rule!.Value : images[name];

    /// <summary>Starts to read the template. Nothing can be drawn with it until <see cref="Advance"/> says so.</summary>
    public TemplateAssets(CardTemplate template, float scale)
    {
        images = TemplateImages.Share(template);
        reading = Task.Run<(List<(RasterFont, float, float)>, Image)?>(() =>
        {
            if (!template.IsComplete) return null;
            var read = new List<(RasterFont, float, float)>();
            foreach (var (name, drawn) in faces)
            {
                byte[] file = template.Font(name)!.Read();
                var (ascent, descent) = TemplateFont.Metrics(file);
                int size = Math.Clamp((int)MathF.Ceiling(drawn * (ascent - descent) * scale * 2.2f), 32, 192);
                read.Add((RasterFont.Read(file, size, SystemFonts.Latin) ?? throw new InvalidDataException("Cannot read font " + name), ascent, descent));
            }
            string drawing = CardTemplate.Images.First(name => name.EndsWith(".svg", StringComparison.Ordinal));
            return (read, SvgPathRaster.LoadImage(System.Text.Encoding.UTF8.GetString(template.Image(drawing)!.Read()), scale * 2, Color.Black));
        });
    }

    /// <summary>Uploads until <paramref name="spent"/> says the time is over, one piece at least. True once it ended, well or not.</summary>
    public bool Advance(Func<bool> spent, out bool failed)
    {
        do
        {
            if (images.Advance(out failed)) break;
            if (spent()) return false;
        } while (true);
        if (failed) return true;
        if (!reading.IsCompleted) return false;
        if (reading.IsFaulted || reading.Result is not { } read) { failed = true; return true; }
        while (fonts.Count < read.Fonts.Count)
        {
            var (font, ascent, descent) = read.Fonts[fonts.Count];
            if (font.Upload() is not { } loaded) { failed = true; return true; }
            font.Dispose();
            fonts.Add(new(loaded, ascent, descent));
            if (spent()) return false;
        }
        if (rule is null)
        {
            var texture = Raylib.LoadTextureFromImage(read.Rule);
            Raylib.UnloadImage(read.Rule);
            Raylib.SetTextureFilter(texture, TextureFilter.Bilinear);
            rule = texture;
        }
        return true;
    }

    public void Dispose()
    {
        reading.ContinueWith(static _ => { }).Wait();
        if (reading.IsCompletedSuccessfully && reading.Result is { } read)
        {
            foreach (var (font, _, _) in read.Fonts.Skip(fonts.Count)) font.Dispose();
            if (rule is null) Raylib.UnloadImage(read.Rule);
        }
        if (rule is { } texture) Raylib.UnloadTexture(texture);
        rule = null;
        foreach (var font in fonts) Raylib.UnloadFont(font.Font);
        fonts.Clear();
        images.Release();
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
