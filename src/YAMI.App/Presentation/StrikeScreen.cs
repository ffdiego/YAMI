using System.Numerics;
using YAMI.LookAndFeel.Enhanced.Motion;
using YAMI.LookAndFeel.Enhanced.Motion.Strikes;
using Raylib_cs;

// E15: draws what a BattleStrike says is seen: bands, soft spots and solid shapes. All the strikes share it.
static partial class Game
{
    static void DrawStrike(BattleStrike strike, float update, StrikeField field)
    {
        float time = update - BattleShowcase.Strike;
        if (time is < BattleStrike.Earliest or > BattleStrike.Latest) return;
        var spot = softSpot ??= SoftTexture(32, 32, (x, y) => Bell(MathF.Min(1, MathF.Sqrt(x * x + y * y))));
        var band = softBand ??= SoftTexture(64, 1, (x, _) => Bell(x));
        Rlgl.DrawRenderBatchActive();
        Rlgl.DisableBackfaceCulling(); // a band may turn over itself
        bool light = false;
        foreach (var mark in strike.At(time, field))
        {
            if (mark.Opacity <= 0) continue;
            if (light == mark.Covers)
            {
                if (mark.Covers) Raylib.EndBlendMode(); else Raylib.BeginBlendMode(BlendMode.Additive);
                light = !mark.Covers;
            }
            var tint = new Color(mark.Tint.Red, mark.Tint.Green, mark.Tint.Blue, (byte)(255 * Math.Clamp(mark.Opacity, 0, 1)));
            if (mark is Glow glow)
                Raylib.DrawTexturePro(spot, new Rectangle(0, 0, spot.Width, spot.Height), new Rectangle(glow.At.X, glow.At.Y, glow.Size, glow.Size),
                    new Vector2(glow.Size / 2, glow.Size / 2), 0, tint);
            else if (mark is Ribbon ribbon) DrawRibbon(band, ribbon.Points, tint);
            else if (mark is Facet facet) DrawFacet(facet.Corners, tint);
        }
        if (light) Raylib.EndBlendMode();
        Rlgl.DrawRenderBatchActive();
        Rlgl.EnableBackfaceCulling();
    }

    static void DrawFacet(Vector2[] corners, Color tint)
    {
        Rlgl.CheckRenderBatchLimit(4 * corners.Length);
        Rlgl.SetTexture(Rlgl.GetTextureIdDefault());
        Rlgl.Begin(DrawMode.Quads);
        Rlgl.Color4ub(tint.R, tint.G, tint.B, tint.A);
        void Vertex(Vector2 at) { Rlgl.TexCoord2f(0.5f, 0.5f); Rlgl.Vertex2f(at.X, at.Y); }
        for (int i = 1; i + 1 < corners.Length; i++)
        {
            Vertex(corners[0]);
            Vertex(corners[i]);
            Vertex(corners[i + 1]);
            Vertex(corners[i + 1]);
        }
        Rlgl.End();
        Rlgl.SetTexture(0);
    }

    static void DrawRibbon(Texture2D band, (Vector2 At, float Width)[] points, Color tint)
    {
        if (points.Length < 2) return;
        // The side of each point halves the angle of its two stretches, so that they meet without a gap.
        Vector2 Side(int i)
        {
            var way = points[Math.Min(i + 1, points.Length - 1)].At - points[Math.Max(i - 1, 0)].At;
            return way.LengthSquared() < 1e-6f ? default : Vector2.Normalize(new(-way.Y, way.X)) * (points[i].Width / 2);
        }
        Rlgl.CheckRenderBatchLimit(4 * points.Length);
        Rlgl.SetTexture(band.Id);
        Rlgl.Begin(DrawMode.Quads);
        Rlgl.Color4ub(tint.R, tint.G, tint.B, tint.A);
        void Vertex(float across, Vector2 at) { Rlgl.TexCoord2f(across, 0.5f); Rlgl.Vertex2f(at.X, at.Y); }
        for (int i = 0; i + 1 < points.Length; i++)
        {
            Vector2 here = Side(i), next = Side(i + 1);
            Vertex(0, points[i].At - here);
            Vertex(1, points[i].At + here);
            Vertex(1, points[i + 1].At + next);
            Vertex(0, points[i + 1].At - next);
        }
        Rlgl.End();
        Rlgl.SetTexture(0);
    }
}
