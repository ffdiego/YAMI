using System.Runtime.InteropServices;
using Joey.LookAndFeel.Enhanced.CardFaces;
using Raylib_cs;

namespace Joey.LookAndFeel.Enhanced.Text;

/// <summary>The faces of the game's text under --enhanced.</summary>
public enum TextFace
{
    /// <summary>A card's description: windows, menus, descriptions.</summary>
    Description,
    /// <summary>The bold small capitals of a card's Type line: names and ATK/DEF.</summary>
    Title,
    /// <summary>A plain bold face, for labels.</summary>
    Label,
    /// <summary>The name at the top of a card.</summary>
    Name,
}

/// <summary>
/// E18: text drawn pixel for pixel. Every size is rasterized for the pixels it takes on the screen now, smoothed, never
/// enlarged. A font reports the line height it was asked for and keeps the baseline of the Arial it replaces, so the callers' layout
/// does not change. The card fonts come from the player's card template; without it, a font of the system.
/// </summary>
public sealed unsafe class FineFonts(CardTemplate template) : IDisposable
{
    private const int MostFonts = 48;
    private readonly record struct Key(TextFace Face, int Size, int Zoom);
    private readonly Dictionary<Key, Font?> fonts = [];
    private readonly Dictionary<uint, TextFace> faces = [];
    private readonly Dictionary<string, (byte[] File, float LineEms)?> files = [];

    /// <param name="size">The height of a line, in pixels of the 800x600 screen.</param>
    /// <param name="zoom">Screen pixels for each of those.</param>
    public Font? Get(TextFace face, int size, float zoom)
    {
        var key = new Key(face, size, (int)MathF.Round(zoom * 1000));
        if (fonts.TryGetValue(key, out var found)) return found;
        var font = Load(face, size * zoom);
        if (font is { } loaded) faces[loaded.Texture.Id] = face;
        return fonts[key] = font;
    }

    /// <summary>The face of a font that came from here.</summary>
    public TextFace? FaceOf(Font font) => faces.TryGetValue(font.Texture.Id, out var face) ? face : null;

    /// <summary>Between frames, when nothing waits to be drawn: a window that changed size many times leaves nothing behind.</summary>
    public void Trim() { if (fonts.Count > MostFonts) Clear(); }

    private void Clear()
    {
        foreach (var font in fonts.Values) if (font is { } loaded) Raylib.UnloadFont(loaded);
        fonts.Clear();
        faces.Clear();
    }

    public void Dispose() => Clear();

    /// <summary>A font file, read once, with its height in ems.</summary>
    private (byte[] File, float LineEms)? File(string? name, Func<string, byte[]?> read)
    {
        if (name is null) return null;
        if (files.TryGetValue(name, out var known)) return known;
        try
        {
            if (read(name) is not { } bytes) return files[name] = null;
            var (ascent, descent) = TemplateFont.Metrics(bytes);
            return files[name] = (bytes, ascent - descent);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentOutOfRangeException) { return files[name] = null; }
    }

    private (byte[] File, float LineEms)? CardFont(string? name) => File(name, font => template.Font(font)?.Read());

    private Font? Load(TextFace face, float line)
    {
        // How large the letters are for a line this high. The original's Arial has 0.9 em in it.
        var (name, em) = face switch { TextFace.Description => ("ygo-en", 1.04f), TextFace.Title => ("ygo-en-race", 0.88f), TextFace.Name => ("ygo-en-name", 1f), _ => (null, 0.9f) };
        if (CardFont(name) is { } card)
            // The description's own figures are old-style, with a 1 like an I; those of the card names line up and weigh the same.
            return Build(card, face == TextFace.Description ? CardFont("ygo-en-name") : null, line, em);
        string[] system = face == TextFace.Description ? ["LiberationSans-Regular.ttf", "arial.ttf", "Arial.ttf", "DejaVuSans.ttf"]
            : ["LiberationSans-Bold.ttf", "arialbd.ttf", "Arial Bold.ttf", "DejaVuSans-Bold.ttf"];
        return File(SystemFonts.Find(system), System.IO.File.ReadAllBytes) is { } plain ? Build(plain, null, line, 0.9f) : null;
    }

    private static Font? Build((byte[] File, float LineEms) face, (byte[] File, float LineEms)? figures, float line, float ems)
    {
        const int padding = 2;
        int[] codes = SystemFonts.Latin;
        float em = line * ems;
        int pixels = Math.Max(4, (int)MathF.Round(em * face.LineEms));
        GlyphInfo* glyphs = Glyphs(face.File, pixels);
        if (glyphs is null) return null;
        if (figures is { } other)
        {
            // As high as the capitals they stand among.
            int size = Math.Max(4, (int)MathF.Round(em * other.LineEms)), wanted = Height(glyphs, 'H');
            GlyphInfo* digits = Glyphs(other.File, size);
            if (digits is not null && Height(digits, '0') is > 0 and var drawn && Math.Max(4, (int)MathF.Round(size * (float)wanted / drawn)) is var better && better != size)
            {
                Raylib.UnloadFontData(digits, codes.Length);
                digits = Glyphs(other.File, better);
            }
            if (digits is not null)
            {
                int lower = Bottom(glyphs, 'H') - Bottom(digits, 'H');
                for (int i = 0; i < codes.Length; i++)
                    if (codes[i] is >= '0' and <= '9')
                    {
                        (glyphs[i], digits[i]) = (digits[i], glyphs[i]);
                        glyphs[i].OffsetY += lower;
                    }
                Raylib.UnloadFontData(digits, codes.Length);
            }
        }
        int shift = (int)MathF.Round(line * 0.81f) - Bottom(glyphs, 'H');
        for (int i = 0; i < codes.Length; i++) glyphs[i].OffsetY += shift;

        Rectangle* places = null;
        var atlas = Raylib.GenImageFontAtlas(glyphs, &places, codes.Length, pixels, padding, 0);
        var texture = Raylib.LoadTextureFromImage(atlas);
        Raylib.UnloadImage(atlas);
        if (texture.Id == 0) { Raylib.UnloadFontData(glyphs, codes.Length); return null; }
        Raylib.SetTextureFilter(texture, TextureFilter.Bilinear);
        return new Font { BaseSize = Math.Max(1, (int)MathF.Round(line)), GlyphCount = codes.Length, GlyphPadding = padding, Texture = texture, Recs = places, Glyphs = glyphs };
    }

    private static GlyphInfo* Glyphs(byte[] file, int pixels)
    {
        int[] codes = SystemFonts.Latin;
        fixed (byte* data = file)
        fixed (int* wanted = codes)
            return Raylib.LoadFontData(data, file.Length, pixels, wanted, codes.Length, FontType.Default);
    }

    private static int Height(GlyphInfo* glyphs, int letter)
    {
        for (int i = 0; i < SystemFonts.Latin.Length; i++)
            if (glyphs[i].Value == letter) return glyphs[i].Image.Height;
        return 0;
    }

    /// <summary>Where a letter that stands on the baseline ends.</summary>
    private static int Bottom(GlyphInfo* glyphs, int letter)
    {
        for (int i = 0; i < SystemFonts.Latin.Length; i++)
            if (glyphs[i].Value == letter) return glyphs[i].OffsetY + glyphs[i].Image.Height;
        return 0;
    }
}
