using System.Numerics;
using Joey.LookAndFeel.Enhanced.CardFaces;
using Joey.LookAndFeel.Enhanced.Text;
using Raylib_cs;

// E18: under --enhanced the text is as sharp as the window. Everything the App writes goes through here.
static partial class Game
{
    static FineFonts? fineFonts;

    static void LoadFineFonts()
    {
        if (enhanced is null) return;
        fineFonts = new(new CardTemplate(enhanced.CardTemplateDirectory));
        duelTheme.Fine = (face, size) => enhancedView ? fineFonts?.Get(face, size, canvasZoom) : null;
    }

    /// <summary>The font to draw at this size, and the size to ask raylib for so that one of its pixels is one of the screen's.</summary>
    static (Font Font, float Size, bool Fine) Sized(Font font, float size)
    {
        if (fineFonts?.FaceOf(font) is not { } face || fineFonts.Get(face, (int)MathF.Round(size), canvasZoom) is not { } exact) return (font, size, false);
        return (exact, exact.BaseSize / canvasZoom, true);
    }

    static float TextWidth(Font font, string text, float size, float spacing = 0)
    {
        var (sized, height, _) = Sized(font, size);
        return Raylib.MeasureTextEx(sized, text, height, spacing).X;
    }

    static void DrawTextAt(Font font, string text, Vector2 at, float size, float spacing, Color color)
    {
        var (sized, height, fine) = Sized(font, size);
        // On whole pixels of the screen, or the smoothing would blur it again.
        if (fine) at = new(MathF.Round((at.X + canvasShift) * canvasZoom) / canvasZoom - canvasShift, MathF.Round(at.Y * canvasZoom) / canvasZoom);
        Raylib.DrawTextEx(sized, text, at, height, spacing, color);
    }
}
