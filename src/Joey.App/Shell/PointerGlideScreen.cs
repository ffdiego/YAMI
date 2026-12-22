using System.Numerics;
using Joey.LookAndFeel;
using Raylib_cs;

static partial class Game
{
    // The arrows of the native windows take the pointer to the next button (0047FC80), which then answers as if pointed at.
    static readonly NativePointerGlide pointerGlide = new();
    static readonly PresentationTickClock pointerGlideClock = new();

    /// <summary>Starts taking the pointer to a logical pixel of the window; at once when animations are off.</summary>
    static void GlidePointer(int x, int y, NativeWindowDrag? drag = null)
    {
        if (drag is not null) (x, y) = (x + drag.OffsetX, y + drag.OffsetY);
        if (!presentation.Style.PlayAnimations) { WarpLogicalMouse(x, y); return; }
        // The glide is kept in pixels of the whole canvas: the duel may be drawn shifted inside it.
        var pointer = CanvasPointer();
        pointerGlide.Start(((int)MathF.Floor(pointer.X), (int)MathF.Floor(pointer.Y)), (x + canvasShift, y));
        pointerGlideClock.Reset();
    }

    /// <summary>Once per frame, after the pointer was read.</summary>
    static void AdvancePointerGlide()
    {
        if (!pointerGlide.Active) return;
        var (x, y) = pointerGlide.Position;
        // Whole window pixels: up to two canvas pixels away it is still where the glide put it.
        if (Vector2.Distance(CanvasPointer(), new(x, y)) > 2) { pointerGlide.Cancel(); return; }
        int updates = pointerGlideClock.Advance(TimeSpan.FromSeconds(Raylib.GetFrameTime()), presentation.Style);
        for (int i = 0; i < updates && pointerGlide.Active; i++) pointerGlide.Update();
        if (updates > 0) WarpLogicalMouse(pointerGlide.Position.X, pointerGlide.Position.Y);
    }

    static (float Scale, Vector2 Origin) CanvasInWindow()
    {
        float scale = Math.Min(Raylib.GetScreenWidth() / (float)logicalWidth, Raylib.GetScreenHeight() / 600f);
        return (scale, new((Raylib.GetScreenWidth() - logicalWidth * scale) / 2, (Raylib.GetScreenHeight() - 600 * scale) / 2));
    }

    static Vector2 CanvasPointer()
    {
        var (scale, origin) = CanvasInWindow();
        return (Raylib.GetMousePosition() - origin) / scale;
    }

    static void WarpLogicalMouse(int x, int y)
    {
        var (scale, origin) = CanvasInWindow();
        Raylib.SetMousePosition((int)MathF.Ceiling(origin.X + (x + canvasShift) * scale), (int)MathF.Ceiling(origin.Y + y * scale));
        mouse = new(x, y);
    }
}
