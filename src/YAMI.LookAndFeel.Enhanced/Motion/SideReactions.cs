using System.Drawing;
using System.Numerics;

namespace YAMI.LookAndFeel.Enhanced.Motion;

/// <summary>
/// E7: which reaction is seen while the duel goes on. The original stops the duel for each one; here they may come faster than they
/// can be told, so one plays, at most one waits, and what waited too long is not said any more.
/// </summary>
public sealed class ReactionTurn<T> where T : class
{
    /// <summary>A reaction later than this would be about something already forgotten.</summary>
    public const double Patience = 2;

    private (T Item, bool Seen, double Asked)? waiting;
    private bool currentSeen;

    public T? Current { get; private set; }

    /// <param name="seen">It has a picture; the others are only a voice.</param>
    /// <returns>True when it plays now, in the place of whatever was playing.</returns>
    public bool Offer(T item, bool seen, double now)
    {
        // A mere voice gives way to a picture; two pictures wait for one another.
        if (Current is null || seen && !currentSeen)
        {
            (Current, currentSeen, waiting) = (item, seen, null);
            return true;
        }
        if (waiting is not { } earlier || seen || !earlier.Seen) waiting = (item, seen, now);
        return false;
    }

    /// <summary>The current one ended. True when another takes its place.</summary>
    public bool Next(double now)
    {
        Current = null;
        if (waiting is not { } next) return false;
        waiting = null;
        if (now - next.Asked > Patience) return false;
        (Current, currentSeen) = (next.Item, next.Seen);
        return true;
    }

    public void Clear() => (Current, waiting) = (null, null);
}

/// <summary>The picture of a reaction, in pixels of the 800x600 screen: its size, its movement and what part of the character's bust it shows.</summary>
public static class ReactionFrame
{
    public const int Width = 176, Height = 132;
    public const int In = 9, Out = 8;

    /// <summary>The face, in pixels of the bust's own picture: four by three, inside the original's slanted outline (Yugi's narrow eyes
    /// leave a corner out).</summary>
    public static (int X, int Y, int Width, int Height) Face(string character, int reaction) => (character, reaction) switch
    {
        ("joey", 1) => (88, 0, 320, 240),
        ("joey", 2) => (18, 8, 280, 210),
        ("joey", 4) => (54, 84, 404, 303),
        ("joey", 5) => (104, 0, 436, 327),
        ("joey", 6) => (106, 70, 440, 330),
        ("joey", 7) => (0, 32, 324, 243),
        ("joey", 8) => (240, 0, 376, 282),
        ("joey", 10) => (0, 66, 288, 216),
        ("joey", 12) => (128, 8, 256, 192),
        ("joey", 13) => (34, 48, 272, 204),
        ("kaiba", 1) => (292, 69, 276, 207),
        ("kaiba", 2) => (2, 130, 272, 204),
        ("kaiba", 3) => (60, 62, 360, 270),
        ("kaiba", 5) => (1, 95, 244, 183),
        ("kaiba", 6) => (174, 60, 264, 198),
        ("kaiba", 7) => (215, 60, 240, 180),
        ("kaiba", 8) => (258, 84, 256, 192),
        ("kaiba", 9) => (112, 120, 304, 228),
        ("kaiba", 10) => (128, 190, 264, 198),
        ("kaiba", 11) => (220, 2, 356, 267),
        ("kaiba", 12) => (76, 86, 356, 267),
        ("yugi", 1) => (400, 60, 248, 186),
        ("yugi", 2) => (18, 305, 248, 186),
        ("yugi", 3) => (38, 200, 260, 195),
        ("yugi", 4) => (250, 104, 384, 288),
        ("yugi", 5) => (400, 104, 232, 174),
        ("yugi", 6) => (88, 190, 312, 234),
        ("yugi", 7) => (20, 250, 118, 88),
        // The scenes for one card (CharacterCutIn), in pixels of the screen.
        ("kaiba", 100) => (444, 78, 240, 180),
        ("yugi", 100 or 101) => (120, 150, 252, 189),
        ("yugi", >= 110 and <= 115) => (90, 150, 240, 180),
        _ => throw new ArgumentOutOfRangeException(nameof(reaction)),
    };

    /// <summary>The size of the panel, 1 in place: it springs up past it, and shrinks away.</summary>
    /// <param name="left">Updates to the end, or null while the end is not known.</param>
    public static float Growth(float update, float? left)
    {
        if (left is { } remaining && remaining < Out) return 1 - MathF.Pow(1 - Math.Clamp(remaining / Out, 0, 1), 2);
        float t = Math.Clamp(update / In, 0, 1) - 1;
        const float over = 1.7f;
        return 1 + t * t * ((over + 1) * t + over);
    }

    /// <summary>The four corners of the panel about its middle, slanted as in a comic: top left, top right, bottom right, bottom left.</summary>
    /// <param name="tilt">In degrees, clockwise.</param>
    public static Vector2[] Corners(Vector2 middle, float size, float tilt)
    {
        var turn = Matrix3x2.CreateScale(size) * Matrix3x2.CreateRotation(tilt * MathF.PI / 180) * Matrix3x2.CreateTranslation(middle);
        var half = new Vector2(Width / 2f, Height / 2f);
        return [.. new[] { new Vector2(10, 5), new Vector2(Width, 0), new Vector2(Width - 9, Height), new Vector2(0, Height - 6) }.Select(corner => Vector2.Transform(corner - half, turn))];
    }
}

/// <summary>Where on the table a reaction shows: anywhere on the side of who reacts, but not over a card while there is room.</summary>
public readonly record struct ReactionPlace(Vector2 Middle, float Size, float Tilt)
{
    /// <summary>Tried in this order: a smaller picture is better than a covered card.</summary>
    public static readonly float[] Sizes = [1, 0.85f, 0.7f];
    private const int Step = 8;
    /// <summary>The picture is slanted and may be tilted: room for its corners.</summary>
    private const float Room = 4;

    /// <summary>The half of the table of one side: the lower one is the player's. A picture never leaves it, so that it is plain whose it is.</summary>
    public static RectangleF Half(RectangleF table, bool near) => new(table.X, near ? table.Y + table.Height / 2 : table.Y, table.Width, table.Height / 2);

    /// <param name="table">Left, top, width and height of where it may be.</param>
    /// <param name="covered">The cards.</param>
    /// <param name="last">Where the one before was; the next is somewhere else if it can.</param>
    /// <param name="better">What is better left in sight as well, but matters less than a card.</param>
    public static ReactionPlace Choose(RectangleF table, IReadOnlyList<RectangleF> covered, Vector2? last, Random random, IReadOnlyList<RectangleF>? better = null)
    {
        ReactionPlace At((Vector2 Middle, float Cost) spot, float size) => new(spot.Middle, size, (float)(random.NextDouble() * 12 - 6));
        IReadOnlyList<RectangleF> everything = better is null ? covered : [.. covered, .. better];
        foreach (var (hidden, size) in Sizes.Select(size => (everything, size)).Concat(better is null ? [] : Sizes.Select(size => (covered, size))))
        {
            var free = Spots(table, hidden, size).Where(spot => spot.Cost <= 0).ToArray();
            if (free.Length == 0) continue;
            var elsewhere = free.Where(spot => last is not { } before || Vector2.Distance(before, spot.Middle) > ReactionFrame.Width).ToArray();
            return At(random.GetItems(elsewhere.Length > 0 ? elsewhere : free, 1)[0], size);
        }
        // A full side: the places that hide the least.
        var all = Spots(table, covered, Sizes[^1]).OrderBy(spot => spot.Cost).ToArray();
        return At(random.GetItems(all[..Math.Max(1, all.Length / 50)], 1)[0], Sizes[^1]);
    }

    /// <summary>How much of what should stay in sight is under the picture there, in pixels.</summary>
    public float Cost(IReadOnlyList<RectangleF> covered) => Cost(Middle, Size, covered);

    private static float Cost(Vector2 middle, float size, IReadOnlyList<RectangleF> covered)
    {
        float width = ReactionFrame.Width * size + 2 * Room, height = ReactionFrame.Height * size + 2 * Room, cost = 0;
        var picture = new RectangleF(middle.X - width / 2, middle.Y - height / 2, width, height);
        foreach (var card in covered)
        {
            var under = RectangleF.Intersect(picture, card);
            cost += Math.Max(0, under.Width) * Math.Max(0, under.Height);
        }
        return cost;
    }

    private static IEnumerable<(Vector2 Middle, float Cost)> Spots(RectangleF table, IReadOnlyList<RectangleF> covered, float size)
    {
        float width = ReactionFrame.Width * size / 2 + Room, height = ReactionFrame.Height * size / 2 + Room;
        for (float y = table.Top + height; y <= table.Bottom - height; y += Step)
            for (float x = table.Left + width; x <= table.Right - width; x += Step)
                yield return (new(x, y), Cost(new(x, y), size, covered));
    }
}
