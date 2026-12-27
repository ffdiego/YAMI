using YAMI.LookAndFeel;
using YAMI.LookAndFeel.Enhanced.Board;
using YAMI.LookAndFeel.Enhanced.Sprites;

/// <summary>E19: the redrawn pointers point where the original's did; E18: the digits keep their cells.</summary>
static class CursorArtChecks
{
    public static void Run(Action<bool, string> check)
    {
        var letters = new NarrowLettering();
        // The plain hand bends its finger to the right; the pressed one, moved by (-2, -3), does not.
        VectorCanvas open = CursorArt.Draw(null, false, 2, letters), closed = CursorArt.Draw(null, true, 2, letters);
        byte[] openPixels = open.Rgba(), closedPixels = closed.Rgba();
        int Solid(byte[] pixels, float x, float y) => pixels[((int)((y + CursorArt.Margin) * 2) * open.Width + (int)((x + CursorArt.Margin) * 2)) * 4 + 3];
        check(Solid(openPixels, 11.5f, 17.5f) == 255 && Solid(closedPixels, 9.5f, 14.5f) < 255 && Solid(closedPixels, 6, 14) == 255,
            "E19 the pressed pointer has its own hand, with the finger straight");
        foreach (var action in Enum.GetValues<NativeCursorAction>().Cast<NativeCursorAction?>().Prepend(null))
        {
            const float scale = 2;
            var canvas = CursorArt.Draw(action, false, scale, letters);
            var pixels = canvas.Rgba();
            int Alpha(float x, float y) => pixels[((int)((y + CursorArt.Margin) * scale) * canvas.Width + (int)((x + CursorArt.Margin) * scale)) * 4 + 3];
            var hotspot = NativeCursorManifest.Hotspot(NativeDuelCursor.CursorSprite(action));
            // The tip is a pixel or two inside the hotspot, as in the original images; over it there is nothing of the hand.
            // The English manifest has no Reverse pointer: it is drawn with the others' hand.
            if (action is NativeCursorAction.Revive) hotspot = NativeCursorManifest.Hotspot(NativeDuelCursor.DefaultPointer);
            bool tip = Enumerable.Range(0, 5).Any(x => Alpha(hotspot.X + x, hotspot.Y + 3) == 255);
            int side = CursorArt.Size(action);
            bool cut = Enumerable.Range(0, canvas.Width).Any(x => pixels[x * 4 + 3] != 0 || pixels[((canvas.Height - 1) * canvas.Width + x) * 4 + 3] != 0) ||
                Enumerable.Range(0, canvas.Height).Any(y => pixels[y * canvas.Width * 4 + 3] != 0);
            check(tip && !cut && canvas.Width == (side + 2 * CursorArt.Margin) * scale, $"E19 the {action?.ToString() ?? "plain"} pointer points with its finger and is whole");
        }

        foreach (var (strip, width, height) in new[] { (NativeFieldAttributeFonts.Normal, 77, 10), (NativeFieldAttributeFonts.Increased, 70, 10), (NativePileCount.FontResource, 66, 8) })
        {
            var canvas = DigitArt.Draw(strip, width, height, 6, 1, letters);
            check(DigitArt.Has(strip) && canvas.Width == width * 6 && canvas.Height == height * 6, $"E18 {strip} keeps the cells of the original");
        }
        check(!DigitArt.Has(@"j\duel\font\life.bmp"), "E18 only the small digits are redrawn");

        var tall = new TallCardDuelLayout();
        check(tall.TableLeft(DuelLayout.Wide) == tall.TableLeft(tall.Width(1.6)) &&
            Math.Abs(tall.TableLeft(DuelLayout.Wide) + DuelLayout.TableWidth / 2 - DuelLayout.Wide / 2) < 140, "E13 Tall card: the panel is as wide as the card, and the table is near the middle");
    }
}
