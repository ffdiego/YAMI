using System.Numerics;
using YAMI.Core;
using YAMI.LookAndFeel;
using YAMI.LookAndFeel.Enhanced.CardFaces;
using YAMI.LookAndFeel.Enhanced.Motion;
using Raylib_cs;

// E9: cards turning over in perspective, on the table. Only the drawing changes: the angle at each update is the original's.
// The phase buttons keep the original's own frames, which already show a plate turning in its frame.
static partial class Game
{
    /// <summary>On with --enhanced unless the player says otherwise; F4 shows the original's way.</summary>
    static bool TurnsIn3D => playerOptions.Turns3D ?? enhanced is not null && enhancedView;

    /// <summary>A card part of the way through a turn, over its shadow. False leaves it to the original's drawing.</summary>
    static bool TryDrawTurningCard(Card card, Vector2 center, float width, float height, float faceUp, float upDegrees, float downDegrees,
        bool always = false)
    {
        if (!TurnsIn3D && !always || faceUp is <= 0 or >= 1) return false;
        var turn = new TurningCard(center, width, height, faceUp, upDegrees, downDegrees);
        Texture2D texture;
        bool upsideDown = false;
        if (!turn.ShowsBack && ActiveCardFaces is { } faces)
        {
            if (!faces.TryTexture(card, out texture)) return false;
            upsideDown = true; // as every render target
        }
        else if (!turn.ShowsBack)
        {
            bool mini = NativeCardRaster.IsNativeMiniDestination((int)MathF.Round(width), (int)MathF.Round(height));
            texture = graphics.Texture(DuelArtworkPolicy.Require(card, mini ? graphics.Artwork.MiniFor(card) : graphics.Artwork.For(card), mini));
        }
        else if (duelTheme.CardBack is Texture2D back) texture = back; // the large back: the turn enlarges it
        else return false;

        // Seen from either side, and the shadow may fold over itself.
        Rlgl.DrawRenderBatchActive();
        Rlgl.DisableBackfaceCulling();
        DrawTurningMesh(texture, turn, upsideDown, shadow: true, new Color(0, 0, 0, (int)(110 * Math.Min(1, turn.Steepness * 2))));
        int light = (int)(255 * turn.Light);
        DrawTurningMesh(texture, turn, upsideDown, shadow: false, new Color(light, light, light, 255));
        Rlgl.DrawRenderBatchActive();
        Rlgl.EnableBackfaceCulling();
        return true;
    }

    /// <summary>In small cells: a single quad would bend the image along its diagonal.</summary>
    static void DrawTurningMesh(Texture2D texture, TurningCard turn, bool upsideDown, bool shadow, Color tint)
    {
        const int columns = 8, rows = 10;
        Rlgl.CheckRenderBatchLimit(4 * columns * rows);
        Rlgl.SetTexture(texture.Id);
        Rlgl.Begin(DrawMode.Quads);
        Rlgl.Color4ub(tint.R, tint.G, tint.B, tint.A);
        void Vertex(int column, int row)
        {
            float x = column / (float)columns, y = row / (float)rows;
            var (seen, cast, _) = turn.At(x, y);
            var at = shadow ? cast : seen;
            Rlgl.TexCoord2f(turn.ShowsBack ? 1 - x : x, upsideDown ? 1 - y : y);
            Rlgl.Vertex2f(at.X, at.Y);
        }
        for (int row = 0; row < rows; row++)
            for (int column = 0; column < columns; column++)
            {
                Vertex(column, row);
                Vertex(column, row + 1);
                Vertex(column + 1, row + 1);
                Vertex(column + 1, row);
            }
        Rlgl.End();
        Rlgl.SetTexture(0);
    }
}
