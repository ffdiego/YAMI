using System.Numerics;
using YAMI.LookAndFeel.Enhanced.CardFaces;

namespace YAMI.LookAndFeel.Enhanced.Sprites;

/// <summary>
/// A small drawing made of smooth shapes, at any size. Shapes are masks (how much of each pixel they cover) that can be
/// grown into an outline, blurred into a shade and cut by one another, then painted in order. Only the processor is used, so it can
/// run beside the game.
/// </summary>
/// <param name="margin">Room around the drawing, whose coordinates start inside it.</param>
public sealed class VectorCanvas(float width, float height, float scale, float margin = 0)
{
    public int Width { get; } = (int)MathF.Ceiling((width + 2 * margin) * scale);
    public int Height { get; } = (int)MathF.Ceiling((height + 2 * margin) * scale);
    public float Margin { get; } = margin;
    public float Scale { get; } = scale;
    private Vector4[]? pixels; // premultiplied

    public float[] Polygon(Vector2 move, params Vector2[] points) =>
        [.. SvgPathRaster.Coverage([[.. points.Select(p => (p.X + move.X + Margin, p.Y + move.Y + Margin))]], Width, Height, Scale).Select(c => c / 255f)];

    /// <summary>A closed curve through the points.</summary>
    public float[] Curve(Vector2 move, params Vector2[] points)
    {
        const int steps = 8;
        var smooth = new Vector2[points.Length * steps];
        for (int i = 0; i < points.Length; i++)
            for (int s = 0; s < steps; s++)
                smooth[i * steps + s] = Between(points[(i + points.Length - 1) % points.Length], points[i], points[(i + 1) % points.Length], points[(i + 2) % points.Length], s / (float)steps);
        return Polygon(move, smooth);
    }

    /// <summary>A Catmull-Rom curve from b to c.</summary>
    private static Vector2 Between(Vector2 a, Vector2 b, Vector2 c, Vector2 d, float t) =>
        0.5f * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * (t * t) + (3 * b - a - 3 * c + d) * (t * t * t));

    public float[] Ellipse(Vector2 middle, float across, float down) =>
        Polygon(middle, [.. Enumerable.Range(0, 72).Select(i => i * MathF.Tau / 72).Select(a => new Vector2(MathF.Cos(a) * across, MathF.Sin(a) * down))]);

    /// <summary>A band along a line, thinner towards its ends.</summary>
    public float[] Stroke(Vector2 move, float thickness, params Vector2[] line)
    {
        var left = new List<Vector2>();
        var right = new List<Vector2>();
        for (int i = 0; i < line.Length; i++)
        {
            var along = Vector2.Normalize(line[Math.Min(i + 1, line.Length - 1)] - line[Math.Max(i - 1, 0)]);
            float half = thickness / 2 * (i == 0 || i == line.Length - 1 ? 0.35f : 1);
            left.Add(line[i] + new Vector2(-along.Y, along.X) * half);
            right.Insert(0, line[i] - new Vector2(-along.Y, along.X) * half);
        }
        return Polygon(move, [.. left, .. right]);
    }

    /// <summary>The shape and what is within this distance of it.</summary>
    public float[] Grow(float[] mask, float by)
    {
        float radius = by * Scale;
        int reach = (int)MathF.Ceiling(radius);
        var near = new List<(int X, int Y, float Weight)>();
        for (int y = -reach; y <= reach; y++)
            for (int x = -reach; x <= reach; x++)
                if (Math.Clamp(radius + 0.5f - MathF.Sqrt(x * x + y * y), 0, 1) is > 0 and var weight) near.Add((x, y, weight));
        var grown = new float[mask.Length];
        for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
            {
                float cover = mask[y * Width + x];
                if (cover <= 0) continue;
                foreach (var (dx, dy, weight) in near)
                {
                    int tx = x + dx, ty = y + dy;
                    if ((uint)tx >= (uint)Width || (uint)ty >= (uint)Height) continue;
                    ref float target = ref grown[ty * Width + tx];
                    target = MathF.Max(target, cover * weight);
                }
            }
        return grown;
    }

    public float[] Blur(float[] mask, float by)
    {
        int radius = Math.Max(1, (int)MathF.Round(by * Scale));
        for (int pass = 0; pass < 2; pass++) mask = Slide(Slide(mask, 1, Width, Height, Width, radius), Width, Height, Width, 1, radius);
        return mask;
    }

    private static float[] Slide(float[] mask, int step, int length, int lines, int lineStep, int radius)
    {
        var result = new float[mask.Length];
        for (int line = 0; line < lines; line++)
        {
            int start = line * lineStep;
            float sum = 0;
            for (int i = -radius; i < length + radius; i++)
            {
                if (i + radius < length) sum += mask[start + (i + radius) * step];
                if (i - radius - 1 >= 0 && i - radius - 1 < length) sum -= mask[start + (i - radius - 1) * step];
                if (i >= 0 && i < length) result[start + i * step] = sum / (2 * radius + 1);
            }
        }
        return result;
    }

    public float[] Move(float[] mask, float x, float y)
    {
        int dx = (int)MathF.Round(x * Scale), dy = (int)MathF.Round(y * Scale);
        var moved = new float[mask.Length];
        for (int row = Math.Max(0, dy); row < Math.Min(Height, Height + dy); row++)
            for (int column = Math.Max(0, dx); column < Math.Min(Width, Width + dx); column++)
                moved[row * Width + column] = mask[(row - dy) * Width + column - dx];
        return moved;
    }

    public static float[] Both(float[] a, float[] b) => [.. a.Zip(b, (x, y) => x * y)];
    public static float[] Either(float[] a, float[] b) => [.. a.Zip(b, MathF.Max)];
    public static float[] Without(float[] a, float[] b) => [.. a.Zip(b, (x, y) => x * (1 - y))];

    public void Paint(float[] mask, uint color, float opacity = 1) => Paint(mask, _ => color, opacity);

    /// <param name="color">0xRRGGBB at a point of the drawing.</param>
    public void Paint(float[] mask, Func<Vector2, uint> color, float opacity = 1)
    {
        pixels ??= new Vector4[Width * Height];
        for (int i = 0; i < mask.Length; i++)
        {
            float cover = mask[i] * opacity;
            if (cover <= 0) continue;
            uint c = color(new Vector2(i % Width + 0.5f, i / Width + 0.5f) / Scale - new Vector2(Margin));
            pixels[i] = pixels[i] * (1 - cover) + new Vector4((c >> 16 & 255) / 255f, (c >> 8 & 255) / 255f, (c & 255) / 255f, 1) * cover;
        }
    }

    /// <summary>Colours between stops, by the position along one axis.</summary>
    public static uint Blend(float at, params (float At, uint Color)[] stops)
    {
        if (at <= stops[0].At) return stops[0].Color;
        for (int i = 1; i < stops.Length; i++)
            if (at <= stops[i].At)
            {
                float t = (at - stops[i - 1].At) / (stops[i].At - stops[i - 1].At);
                uint a = stops[i - 1].Color, b = stops[i].Color;
                uint Channel(int shift) => (uint)float.Lerp(a >> shift & 255, b >> shift & 255, t) << shift;
                return Channel(16) | Channel(8) | Channel(0);
            }
        return stops[^1].Color;
    }

    public byte[] Rgba()
    {
        var bytes = new byte[Width * Height * 4];
        if (pixels is null) return bytes;
        for (int i = 0; i < pixels.Length; i++)
        {
            var p = pixels[i];
            if (p.W <= 0) continue;
            bytes[i * 4] = (byte)MathF.Round(Math.Min(255, p.X / p.W * 255));
            bytes[i * 4 + 1] = (byte)MathF.Round(Math.Min(255, p.Y / p.W * 255));
            bytes[i * 4 + 2] = (byte)MathF.Round(Math.Min(255, p.Z / p.W * 255));
            bytes[i * 4 + 3] = (byte)MathF.Round(Math.Min(255, p.W * 255));
        }
        return bytes;
    }
}
