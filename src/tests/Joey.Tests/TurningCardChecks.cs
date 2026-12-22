using System.Numerics;
using Joey.LookAndFeel;
using Joey.LookAndFeel.Enhanced.Motion;

/// <summary>E9: a card turning over on a solid table.</summary>
static class TurningCardChecks
{
    // Set card, monster attacked in Defense Position, Flip Summon, and the same for the far side; then turned face-down.
    private static readonly (float Up, float Down)[] Turns = [(0, 0), (90, 90), (0, 90), (180, 180), (270, 270), (180, 270), (90, 0)];
    private static readonly (float X, float Y)[] Corners = [(0, 0), (1, 0), (1, 1), (0, 1)];

    public static void Run(Action<bool, string> check)
    {
        var center = new Vector2(300, 200);
        TurningCard At(float faceUp, (float Up, float Down) turn) => new(center, 50, 72, faceUp, turn.Up, turn.Down);
        // A corner of a flat card of the original: its image turned around its middle.
        Vector2 Flat(float x, float y, float degrees)
        {
            var (sine, cosine) = MathF.SinCos(degrees * MathF.PI / 180);
            var from = new Vector2((x - 0.5f) * 50, (y - 0.5f) * 72);
            return center + new Vector2(from.X * cosine - from.Y * sine, from.X * sine + from.Y * cosine);
        }

        bool lands = true, resting = true, touching = true;
        foreach (var turn in Turns)
        {
            foreach (var (x, y) in Corners)
            {
                lands &= Vector2.Distance(At(1, turn).At(x, y).Seen, Flat(x, y, turn.Up)) < 0.05f;
                // The back's image runs the other way across the card.
                lands &= Vector2.Distance(At(0, turn).At(x, y).Seen, Flat(1 - x, y, turn.Down)) < 0.05f;
            }
            for (int step = 1; step < 40; step++)
            {
                var card = At(step / 40f, turn);
                var corners = Corners.Select(corner => card.At(corner.X, corner.Y)).OrderBy(corner => corner.Height).ToArray();
                resting &= corners[0].Height is >= 0 and < 0.01f && corners[^1].Height > 1;
                touching &= Vector2.Distance(corners[0].Seen, corners[0].Shadow) < 0.02f;
            }
        }
        check(lands, "E9 every turn starts and ends exactly where the original leaves the card, both faces the right way round");
        check(resting, "E9 no part of the card goes under the table, and its lowest point always rests on it");
        check(touching, "E9 the shadow meets the card where it touches the table");

        float[] Heights(float faceUp, (float, float) turn) => [.. Corners.Select(c => At(faceUp, turn).At(c.X, c.Y).Height).Order()];
        var edge = Heights(0.5f, (0, 0));
        var sideways = Heights(0.5f, (90, 90));
        var corner = Heights(0.5f, (0, 90));
        check(edge[1] < 0.01f && MathF.Abs(edge[3] - 50) < 0.01f && sideways[1] < 0.01f && MathF.Abs(sideways[3] - 50) < 0.01f,
            "E9 a card that keeps its position stands on a long edge half way");
        check(corner[0] < 0.01f && corner[1] > 5 && corner[3] > 80, "E9 a Flip Summon tips it over a corner, around the diagonal");

        var flip = new NativeFieldPoseTransition(nearSide: true, fromDefense: true, fromFaceDown: true, toDefense: false, toFaceDown: false);
        var hide = new NativeFieldPoseTransition(nearSide: false, fromDefense: false, fromFaceDown: false, toDefense: true, toFaceDown: true);
        var rotate = new NativeFieldPoseTransition(nearSide: true, fromDefense: true, fromFaceDown: false, toDefense: false, toFaceDown: false);
        check(flip is { TurnsOver: true, EndDegrees: (0, 90) } && hide is { TurnsOver: true, EndDegrees: (180, 270) } && !rotate.TurnsOver,
            "E9 a change of position alone stays the original's flat rotation");
    }
}
