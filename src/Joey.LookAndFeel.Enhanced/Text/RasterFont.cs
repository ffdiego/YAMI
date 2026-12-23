using Raylib_cs;

namespace Joey.LookAndFeel.Enhanced.Text;

/// <summary>A font turned into images away from the graphics card, as raylib's LoadFontEx does in one go: the slow part can run beside the game.</summary>
public sealed unsafe class RasterFont : IDisposable
{
    private const int Padding = 4;
    private readonly int size, count;
    private GlyphInfo* glyphs;
    private Rectangle* places;
    private Image atlas;

    private RasterFont(int size, int count) => (this.size, this.count) = (size, count);

    public static RasterFont? Read(byte[] file, int size, int[] codes)
    {
        var font = new RasterFont(size, codes.Length);
        fixed (byte* data = file)
        fixed (int* wanted = codes)
            font.glyphs = Raylib.LoadFontData(data, file.Length, size, wanted, codes.Length, FontType.Default);
        if (font.glyphs is null) return null;
        fixed (Rectangle** places = &font.places)
            font.atlas = Raylib.GenImageFontAtlas(font.glyphs, places, codes.Length, size, Padding, 0);
        return font;
    }

    /// <summary>The font on the graphics card, smooth at any size; what was read now belongs to it.</summary>
    public Font? Upload()
    {
        var texture = Raylib.LoadTextureFromImage(atlas);
        if (texture.Id == 0) return null;
        Raylib.GenTextureMipmaps(ref texture);
        Raylib.SetTextureFilter(texture, TextureFilter.Trilinear);
        var font = new Font { BaseSize = size, GlyphCount = count, GlyphPadding = Padding, Texture = texture, Recs = places, Glyphs = glyphs };
        glyphs = null;
        places = null;
        return font;
    }

    public void Dispose()
    {
        if (atlas.Data != null) Raylib.UnloadImage(atlas);
        atlas = default;
        if (glyphs != null) Raylib.UnloadFontData(glyphs, count);
        if (places != null) Raylib.MemFree(places);
        glyphs = null;
        places = null;
    }
}
