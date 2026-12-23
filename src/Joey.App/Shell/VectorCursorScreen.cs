using System.Collections.Concurrent;
using System.Numerics;
using Joey.LookAndFeel;
using Joey.LookAndFeel.Enhanced.Sprites;
using Raylib_cs;

// E19: under --enhanced the pointer is drawn from shapes at the exact size of the window. The shapes are made beside the game; until
// they are ready, and in the F4 view, the original's image is used.
static partial class Game
{
    sealed record CursorImage(NativeCursorAction? Action, bool Pressed, float Scale, int Width, int Height, byte[] Rgba);

    static readonly Dictionary<(NativeCursorAction?, bool), (Texture2D Texture, float Scale)> cursorTextures = [];
    static readonly ConcurrentQueue<CursorImage> cursorsMade = new();
    static float cursorScaleWanted, cursorScaleMade;
    static double cursorScaleSince;
    static Task? cursorMaker;

    /// <summary>Asks for the pointers at this size once the window has kept it for a moment, and takes the ones that are ready.</summary>
    static unsafe void PrepareVectorCursors(float scale)
    {
        scale = Math.Clamp(scale, 0.5f, 6);
        if (scale != cursorScaleWanted) (cursorScaleWanted, cursorScaleSince) = (scale, Raylib.GetTime());
        if (cursorScaleWanted != cursorScaleMade && cursorMaker is not { IsCompleted: false } && (cursorScaleMade == 0 || Raylib.GetTime() - cursorScaleSince > 0.3))
        {
            float wanted = cursorScaleMade = cursorScaleWanted;
            cursorMaker = Task.Run(() =>
            {
                try
                {
                    var letters = new NarrowLettering();
                    if (!letters.Available) return;
                    // The plain pointer first: it is the one on the screen.
                    foreach (var (action, pressed) in Enum.GetValues<NativeCursorAction>().Select(action => ((NativeCursorAction?)action, false)).Prepend((null, true)).Prepend((null, false)))
                    {
                        var canvas = CursorArt.Draw(action, pressed, wanted, letters);
                        cursorsMade.Enqueue(new(action, pressed, wanted, canvas.Width, canvas.Height, canvas.Rgba()));
                    }
                }
                catch (Exception ex) { Console.Error.WriteLine("[cursor] keeping the original's pointer: " + ex.Message); }
            });
        }
        if (!cursorsMade.TryDequeue(out var made)) return;
        Texture2D texture;
        fixed (byte* pixels = made.Rgba)
            texture = Raylib.LoadTextureFromImage(new Image { Data = pixels, Width = made.Width, Height = made.Height, Mipmaps = 1, Format = PixelFormat.UncompressedR8G8B8A8 });
        if (texture.Id == 0) return;
        Raylib.SetTextureFilter(texture, TextureFilter.Bilinear);
        if (cursorTextures.Remove((made.Action, made.Pressed), out var old)) Raylib.UnloadTexture(old.Texture);
        cursorTextures[(made.Action, made.Pressed)] = (texture, made.Scale);
    }

    static bool TryDrawVectorCursor(string sprite, float scale)
    {
        if (enhanced is null || !enhancedView) return false;
        PrepareVectorCursors(scale);
        if (!cursorTextures.TryGetValue((NativeDuelCursor.ActionForSprite(sprite), sprite == NativeDuelCursor.AlternatePointer), out var cursor)) return false;
        var hotspot = NativeCursorManifest.Hotspot(sprite);
        var at = Raylib.GetMousePosition() - new Vector2(hotspot.X + CursorArt.Margin, hotspot.Y + CursorArt.Margin) * scale;
        Raylib.DrawTextureEx(cursor.Texture, new(MathF.Round(at.X), MathF.Round(at.Y)), 0, scale / cursor.Scale, Color.White);
        return true;
    }

    static void UnloadVectorCursors()
    {
        foreach (var (texture, _) in cursorTextures.Values) Raylib.UnloadTexture(texture);
        cursorTextures.Clear();
    }
}
