using System.Numerics;
using YAMI.LookAndFeel;

namespace YAMI.LookAndFeel.Enhanced.Sprites;

/// <summary>
/// E19: the original's pointer and its balloons redrawn as shapes, for any window size. The coordinates are the pixels of
/// the original images, so the pointing finger and everything around it stay where they were.
/// </summary>
public static class CursorArt
{
    private static Vector2 P(float x, float y) => new(x, y);

    /// <summary>Room around the original's image, for a shadow and a thumb it cut short.</summary>
    public const int Margin = 5;

    /// <summary>The side of the original's image.</summary>
    public static int Size(NativeCursorAction? action) => action is NativeCursorAction.SpecialSummonAttack or NativeCursorAction.SpecialSummonDefense ? 80 : 64;

    public static VectorCanvas Draw(NativeCursorAction? action, bool pressed, float scale, NarrowLettering letters)
    {
        int size = Size(action);
        var canvas = new VectorCanvas(size, size, scale, Margin);
        // Over is drawn with the pressed hand in the original.
        pressed = action is NativeCursorAction.Over || action is null && pressed;
        var hand = action is NativeCursorAction.Surrender ? P(36, 1) : size == 80 ? P(0, 16) : pressed ? P(-2, -3) : P(0, 0);
        Hand(canvas, hand, cold: action is NativeCursorAction.Surrender, pressed);
        void Words(string text, float x, float y, float width, float height, uint ink, uint edge, float thick = 1.1f, bool shadow = false)
        {
            var mask = letters.Mask(canvas, text, x, y, width, height);
            var outline = canvas.Grow(mask, thick);
            if (shadow) Shadow(canvas, outline, 1.6f, 1.6f);
            canvas.Paint(outline, edge);
            canvas.Paint(mask, ink);
        }
        switch (action)
        {
            case NativeCursorAction.Activate: Burst(canvas, 0x4FEDB0, 0x9BFFD8); Words("Activate!", 17.5f, 14.5f, 37, 10.5f, 0xFFF08A, 0x0A5A2C); break;
            case NativeCursorAction.Attack: Burst(canvas, 0xF3C638, 0xFFEE9A); Words("Attack!", 18, 14.5f, 35, 10.5f, 0x3A22F2, 0xFF5A22); break;
            case NativeCursorAction.Fusion: Burst(canvas, 0x4FDDF0, 0xB6F7FF); Words("Fusion!", 19, 15, 32, 10, 0xA6FF8E, 0x124E10); break;
            case NativeCursorAction.Revive: Burst(canvas, 0xEE4C8A, 0xFF9CC0); Words("Reverse!", 17.5f, 15, 37, 10, 0x8EF4FF, 0x0A2A8E); break;
            case NativeCursorAction.Flip:
                Burst(canvas, 0xEE4C8A, 0xFF9CC0);
                Words("Flip", 22, 6.5f, 19, 9.5f, 0x8EF4FF, 0x0A2A8E);
                Words("Summon!", 18.5f, 20, 40, 9.5f, 0x8EF4FF, 0x0A2A8E);
                break;
            case NativeCursorAction.Summon: Thought(canvas); Words("Summon!", 20, 7.5f, 37, 9.5f, 0x101010, 0xFFFFFF, 0.3f); break;
            case NativeCursorAction.Set: Thought(canvas); Words("Set!!", 25, 7, 26, 10, 0x101010, 0xFFFFFF, 0.3f); break;
            case NativeCursorAction.Draw: Thought(canvas); Words("Draw!!", 22, 7, 33, 10, 0x101010, 0xFFFFFF, 0.3f); break;
            case NativeCursorAction.SetAttack:
                Words("Attack", 19, 2.8f, 23.5f, 10, 0xB01010, 0xFFFFFF, 1.5f, shadow: true);
                Words("Position", 29.5f, 17, 29, 10, 0xB01010, 0xFFFFFF, 1.5f, shadow: true);
                break;
            case NativeCursorAction.SetDefense:
                Words("Defense", 19, 2.8f, 27, 10, 0x5B3FE0, 0xFFFFFF, 1.5f, shadow: true);
                Words("Position", 29.5f, 17, 29, 10, 0x5B3FE0, 0xFFFFFF, 1.5f, shadow: true);
                break;
            case NativeCursorAction.Surrender: Words("Surrender", 2, 2.5f, 43, 9.5f, 0xFFFFFF, 0x101010, 1.4f, shadow: true); break;
            case NativeCursorAction.Over: Forbidden(canvas); break;
            case NativeCursorAction.SpecialSummonAttack: Circle(canvas, upright: true); break;
            case NativeCursorAction.SpecialSummonDefense: Circle(canvas, upright: false); break;
        }
        return canvas;
    }

    /// <summary>The original's shadow: the shape itself moved, grey 89 at alpha 153, with no blur (cursor00.yga: the hand by (4, 3) gives 183 of its 187 pixels).</summary>
    private static void Shadow(VectorCanvas canvas, float[] shape, float x, float y) => canvas.Paint(canvas.Move(shape, x, y), 0x595959, 153 / 255f);

    /// <summary>The shape with its dark line, which is a whole pixel even in the smallest window.</summary>
    private static float[] Edge(VectorCanvas canvas, float[] shape, float line) => canvas.Grow(shape, MathF.Max(line, 1.4f / canvas.Scale));

    /// <param name="pressed">cursor01.yga: the finger comes down straight and the thumb closes on the hand.</param>
    private static void Hand(VectorCanvas canvas, Vector2 at, bool cold, bool pressed)
    {
        Vector2[] finger = pressed ? [P(7, 16.4f), P(7.9f, 15), P(9, 16), P(9.3f, 18.6f), P(10.2f, 21), P(11, 23.4f), P(11.9f, 25.4f)]
            : [P(8.1f, 16.3f), P(8.9f, 14.9f), P(10.1f, 15.4f), P(11.5f, 18), P(12.7f, 21.4f), P(13.4f, 24.6f)];
        Vector2[] thumb = pressed ? [P(5.6f, 36.4f), P(4.8f, 33.8f), P(3.9f, 31.4f), P(3.1f, 29), P(3, 27.2f), P(3.8f, 26), P(5.1f, 26.6f), P(5.9f, 28.4f), P(6.3f, 30.6f), P(7.2f, 31.8f), P(8, 30.8f), P(8.3f, 28), P(8.1f, 24.6f), P(7.3f, 21.4f), P(7, 18.8f)]
            : [P(6, 36.6f), P(4.9f, 33.8f), P(4, 31), P(2.9f, 29), P(2, 27.3f), P(2.7f, 26), P(4.2f, 26), P(5.5f, 27.4f), P(6.3f, 29.6f), P(7.2f, 31.3f), P(8.4f, 31.7f), P(9.4f, 30.6f), P(9.9f, 28.4f), P(10, 25), P(9.8f, 21.8f), P(9, 18.8f)];
        var skin = canvas.Curve(at, [.. finger, P(13.8f, 26.4f), P(14.3f, 25), P(15.4f, 24),
            P(16.7f, 24.7f), P(17.5f, 26.2f), P(18.6f, 26.1f), P(19.8f, 27.5f), P(20.4f, 29.3f), P(21.4f, 30.2f), P(21.9f, 32.2f), P(21.3f, 34.8f), P(20.5f, 37.3f), P(19.4f, 39.8f),
            P(18.9f, 42.4f), P(18.9f, 47.6f), P(14, 49.4f), P(9.4f, 47.6f), P(9.6f, 44.2f), P(9.2f, 41.4f), P(7.6f, 39.2f), .. thumb]);
        var cuff = canvas.Curve(at, P(6.6f, 45.6f), P(8.4f, 43.6f), P(9.6f, 44.4f), P(14, 45.4f), P(18.6f, 44.2f), P(20.2f, 43.4f), P(21.8f, 45.2f), P(22.1f, 48), P(22.1f, 55.4f), P(20.4f, 57.6f),
            P(14.2f, 59), P(8, 57.6f), P(6.2f, 55.4f), P(6.2f, 48));
        var whole = Edge(canvas, VectorCanvas.Either(skin, cuff), 1);
        Shadow(canvas, whole, pressed ? 3 : 4, 3);
        canvas.Paint(whole, cold ? 0x16382Eu : 0x2C1A14u);

        // The same shades for the warm hand and for the cold one of the surrender.
        uint Tone(uint warm, uint chill) => cold ? chill : warm;
        void Shade(float[] shape, float soft, uint warm, uint chill, float opacity) => canvas.Paint(VectorCanvas.Both(canvas.Blur(shape, soft), skin), Tone(warm, chill), opacity);

        // The inside of the cuff, behind the wrist.
        canvas.Paint(cuff, Tone(0x7C6A20, 0x1E4E86));
        canvas.Paint(skin, p => VectorCanvas.Blend(p.X - at.X, (3, Tone(0xFFB070, 0x62F0DC)), (9, Tone(0xFFC890, 0x8CFBF4)), (14, Tone(0xFFC893, 0x96F6FA)), (18, Tone(0xE09A70, 0x72DCC4)), (21.5f, Tone(0xA8764C, 0x4EA890))));
        Shade(canvas.Curve(at, P(20.6f, 27), P(23, 31), P(21.4f, 37), P(19, 42), P(19.4f, 49), P(16.8f, 48.6f), P(17.4f, 41), P(19.4f, 36), P(19.8f, 31)), 0.8f, 0x8E5636, 0x2E8470, 0.75f);
        Shade(pressed ? canvas.Curve(at, P(6.2f, 15), P(7.7f, 18.4f), P(8.5f, 23), P(9.1f, 30), P(8, 33), P(7.2f, 30), P(6.8f, 22))
            : canvas.Curve(at, P(7.4f, 15), P(9.6f, 18.4f), P(10.4f, 23), P(10.4f, 30), P(9.2f, 33), P(8.4f, 30), P(8.6f, 22)), 0.4f, 0xDC7C50, 0x38C8AC, 0.8f);
        Shade(canvas.Curve(at, P(1.4f, 26), P(3.2f, 28.4f), P(4.6f, 32), P(6.2f, 36.6f), P(8.8f, 41), P(6, 40), P(3, 33)), 0.5f, 0xD2724A, 0x2FBFA2, 0.75f);
        Shade(canvas.Curve(at, P(4, 25), P(6.4f, 27.4f), P(7.2f, 31.6f), P(9, 32.6f), P(7, 33.6f), P(5.6f, 30)), 0.4f, 0xE8693C, 0x28D8A4, 0.6f);
        // Between the fingers.
        Shade(canvas.Stroke(at, 1.9f, P(13.6f, 25), P(14, 28), P(14.5f, 30.6f)), 0.35f, 0x5E2C20, 0x145244, 0.95f);
        Shade(canvas.Stroke(at, 1.3f, P(17.6f, 26.6f), P(17.7f, 29.4f), P(17.2f, 32.4f)), 0.3f, 0x74402A, 0x1C6656, 0.9f);
        Shade(canvas.Stroke(at, 1.2f, P(20.2f, 29), P(20, 31.4f), P(19.4f, 34)), 0.3f, 0x5C3424, 0x185848, 0.85f);
        Shade(canvas.Stroke(at, 1.1f, P(15.4f, 24.8f), P(15.9f, 27.6f), P(16, 31)), 0.35f, 0xFFC078, 0x86FFF0, 0.75f);
        // Light on the finger, the thumb and the palm.
        Shade(pressed ? canvas.Stroke(at, 1.4f, P(8.2f, 16), P(8.5f, 19.6f), P(9.6f, 24), P(10.7f, 29), P(11.4f, 34))
            : canvas.Stroke(at, 1.5f, P(9.6f, 16), P(10.8f, 19.6f), P(11.6f, 24), P(11.9f, 29), P(12, 34)), 0.35f, 0xFFF2B8, 0xC8E8FF, 0.95f);
        Shade(canvas.Stroke(at, 1.2f, pressed ? P(4.3f, 27.2f) : P(3.2f, 27.4f), P(pressed ? 4.8f : 4.4f, 30), P(5.4f, 32.4f), P(6.6f, 35)), 0.35f, 0xFFE0A0, 0xC2FBFF, 0.9f);
        Shade(canvas.Ellipse(at + P(8.6f, 36.6f), 2.6f, 2.2f), 1, 0xFFEAA0, 0xB4E8FF, 0.8f);
        Shade(canvas.Ellipse(at + P(12.4f, 41), 2.4f, 3.4f), 1.2f, 0xFFDB90, 0xA4F0FF, 0.7f);
        Shade(canvas.Stroke(at, 2, P(16.6f, 33), P(16.4f, 38), P(15.8f, 43), P(15.6f, 48)), 0.7f, 0xF0948E, 0xA4F4C4, 0.75f);
        Shade(canvas.Stroke(at, 1.2f, P(13.6f, 40), P(13.4f, 44), P(13.2f, 48)), 0.5f, 0xFFECB4, 0xC0ECFF, 0.7f);

        // The front of the cuff, with the light down its left.
        var front = VectorCanvas.Both(canvas.Curve(at, P(5, 45.4f), P(7.4f, 47.4f), P(14, 49), P(20.6f, 47.4f), P(23, 45), P(24, 52), P(23, 60), P(14, 61), P(5, 60), P(4, 52)), cuff);
        canvas.Paint(VectorCanvas.Both(canvas.Grow(front, 0.7f), VectorCanvas.Either(cuff, skin)), Tone(0xC87A28, 0x1C8C96), 0.8f);
        canvas.Paint(front, p => VectorCanvas.Blend(p.X - at.X, (6.2f, Tone(0xB08A2A, 0x2A72C8)), (7.6f, Tone(0xF6E24A, 0x5CB4FF)), (9.4f, Tone(0xFFFFF4, 0xF4FAFF)), (10.8f, Tone(0xFFFDD0, 0xE0EEFF)), (12, Tone(0xFFE81A, 0x1E8CFF)),
            (14.4f, Tone(0xFFFF50, 0x5CA4FF)), (17, Tone(0xFFFFA0, 0xA0C8FF)), (19, Tone(0xEBCB4C, 0x5CB4F4)), (20.6f, Tone(0xB08430, 0x2E8CB4)), (22.2f, Tone(0x745420, 0x1C5878))));
        canvas.Paint(VectorCanvas.Both(canvas.Blur(canvas.Curve(at, P(5, 56), P(14, 57.8f), P(23, 56), P(23, 61), P(5, 61)), 0.7f), front), Tone(0x9A6A10, 0x104E90), 0.5f);
    }

    private static readonly Vector2[] burst = [P(32, 1.6f), P(34, 7.8f), P(38.5f, 7), P(47.4f, 2.6f), P(46.2f, 10), P(54.4f, 8.4f), P(51.6f, 13), P(55.6f, 17.2f), P(63.4f, 20), P(56, 22.6f), P(50.8f, 25.2f),
        P(57, 29.8f), P(51, 29.4f), P(51, 33.4f), P(44.4f, 31.8f), P(41.8f, 36.2f), P(40.4f, 34), P(39.4f, 41), P(33.8f, 33.8f), P(30, 38), P(28, 34.6f), P(24.4f, 33.6f), P(16.6f, 41.4f), P(20.6f, 33.4f), P(18.4f, 30.4f),
        P(20.8f, 27.2f), P(13.4f, 21.2f), P(18.4f, 17.8f), P(14.2f, 12.4f), P(21, 12.8f), P(18.2f, 4.6f), P(26.6f, 8.8f), P(30.6f, 7.8f)];

    private static void Burst(VectorCanvas canvas, uint color, uint light)
    {
        var shape = canvas.Polygon(default, burst);
        var outline = Edge(canvas, shape, 0.8f);
        Shadow(canvas, outline, 4, 4);
        canvas.Paint(outline, 0x0C1410);
        canvas.Paint(shape, color);
        canvas.Paint(VectorCanvas.Both(canvas.Blur(canvas.Ellipse(P(35, 19), 15, 9), 3), shape), light, 0.55f);
        foreach (var (from, to) in new[] { (P(18.4f, 38.6f), P(23.6f, 31.4f)), (P(20, 37.2f), P(26.4f, 31.8f)) })
            canvas.Paint(VectorCanvas.Both(canvas.Stroke(default, 0.7f, from, (from + to) / 2, to), shape), 0x0C1410);
    }

    private static void Thought(VectorCanvas canvas)
    {
        var shape = VectorCanvas.Either(canvas.Ellipse(P(38.5f, 12.6f), 23, 10.8f), VectorCanvas.Either(canvas.Ellipse(P(35.8f, 29.4f), 5.4f, 2.6f), canvas.Ellipse(P(26.6f, 34), 3.4f, 2)));
        var outline = Edge(canvas, shape, 0.85f);
        Shadow(canvas, outline, 3.4f, 3);
        canvas.Paint(outline, 0x101010);
        canvas.Paint(shape, p => VectorCanvas.Blend(p.Y, (14, 0xFFFFFF), (24, 0xE4EAF2)));
    }

    private static void Forbidden(VectorCanvas canvas)
    {
        var frame = VectorCanvas.Without(canvas.Polygon(default, P(15, 5), P(37, 5), P(37, 24), P(15, 24)), canvas.Polygon(default, P(18, 8), P(34, 8), P(34, 21), P(18, 21)));
        var sign = VectorCanvas.Either(frame, canvas.Polygon(default, P(17, 20), P(33, 7), P(35, 9), P(19, 22)));
        canvas.Paint(sign, 0xFF1010);
    }

    private static void Circle(VectorCanvas canvas, bool upright)
    {
        var middle = P(44, 32);
        const uint line = 0x2A18E8;
        float[] Ring(float radius, float thick) => VectorCanvas.Without(canvas.Ellipse(middle, radius, radius), canvas.Ellipse(middle, radius - thick, radius - thick));
        var disc = canvas.Ellipse(middle, 25.6f, 25.6f);
        Shadow(canvas, disc, 1.6f, 1.6f);
        canvas.Paint(disc, 0xA89CF4, 0.8f);
        canvas.Paint(Ring(25.8f, 1.5f), line);
        canvas.Paint(Ring(23.2f, 0.7f), line);
        canvas.Paint(Ring(18, 0.8f), line);
        // Runes between the rings, and a star of two triangles.
        for (int i = 0; i < 28; i++)
        {
            var out1 = P(MathF.Cos(i * MathF.Tau / 28), MathF.Sin(i * MathF.Tau / 28));
            var side = P(-out1.Y, out1.X);
            canvas.Paint(canvas.Stroke(middle, 1, out1 * 19.2f - side * (i % 3 - 1), out1 * 20.6f + side * 0.9f, out1 * 22 - side * (i % 2 * 1.4f - 0.7f)), line);
        }
        for (int t = 0; t < 2; t++)
            for (int i = 0; i < 3; i++)
            {
                Vector2 Corner(int k) => P(MathF.Sin((k * 2 + t) * MathF.PI / 3), -MathF.Cos((k * 2 + t) * MathF.PI / 3)) * 17.6f;
                canvas.Paint(canvas.Stroke(middle, 0.7f, Corner(i), (Corner(i) + Corner(i + 1)) / 2, Corner(i + 1)), line);
            }

        // The card: a corner at (left, top) of the upright one, turned for the defense.
        float[] Part(float left, float top, float right, float bottom)
        {
            Vector2[] corners = [P(left, top), P(right, top), P(right, bottom), P(left, bottom)];
            return canvas.Polygon(middle, upright ? corners : [.. corners.Select(c => P(c.Y, -c.X))]);
        }
        var card = Part(-13, -20, 13, 20);
        Shadow(canvas, canvas.Grow(card, 0.6f), 1.8f, 1.8f);
        canvas.Paint(canvas.Grow(card, 0.6f), 0x3A1A08);
        canvas.Paint(card, 0xE8711C);
        canvas.Paint(Part(-11.6f, -18.6f, 11.6f, -15.2f), 0xF6B27A);
        canvas.Paint(canvas.Ellipse(middle + (upright ? P(9.6f, -16.9f) : P(-16.9f, -9.6f)), 1.3f, 1.3f), 0x3C2A28);
        canvas.Paint(Part(-10.4f, -13, 10.4f, 8), 0xF9C79A);
        canvas.Paint(Part(-9.6f, -12.2f, 9.6f, 7.2f), 0x2E2220);
        canvas.Paint(Part(-11.6f, 10, 11.6f, 18.6f), 0xFBD9B4);
        for (int i = 0; i < 3; i++) canvas.Paint(Part(-10.4f, 11.8f + i * 2, i == 2 ? 3 : 10.4f, 12.5f + i * 2), 0xB98A66);
    }
}
