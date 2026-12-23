using System.Numerics;

namespace Joey.LookAndFeel.Enhanced.Motion;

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

/// <summary>Where the picture of a reaction is, in pixels of the 800x600 screen, and what part of the character's bust it shows.</summary>
public static class ReactionFrame
{
    public const int Width = 176, Height = 132;
    public const int In = 9, Out = 8;

    /// <summary>The face, in pixels of the bust's own picture: four by three, inside the original's slanted outline.</summary>
    public static (int X, int Y, int Width, int Height) Face(int reaction) => reaction switch
    {
        1 => (88, 0, 320, 240),
        2 => (18, 8, 280, 210),
        4 => (54, 84, 404, 303),
        5 => (104, 0, 436, 327),
        6 => (106, 70, 440, 330),
        7 => (0, 32, 324, 243),
        8 => (240, 0, 376, 282),
        10 => (0, 66, 288, 216),
        12 => (128, 8, 256, 192),
        13 => (34, 48, 272, 204),
        _ => throw new ArgumentOutOfRangeException(nameof(reaction)),
    };

    /// <summary>1 out of sight, 0 in place. It overshoots a little when it comes.</summary>
    /// <param name="left">Updates to the end, or null while the end is not known.</param>
    public static float Outside(float update, float? left)
    {
        if (left is { } remaining && remaining < Out) return MathF.Pow(1 - Math.Clamp(remaining / Out, 0, 1), 2);
        float t = Math.Clamp(update / In, 0, 1) - 1;
        const float over = 1.4f;
        return -(t * t * ((over + 1) * t + over));
    }

    /// <summary>The four corners of the panel, slanted as in a comic: top left, top right, bottom right, bottom left.</summary>
    public static Vector2[] Corners(Vector2 topLeft) =>
        [topLeft + new Vector2(10, 5), topLeft + new Vector2(Width, 0), topLeft + new Vector2(Width - 9, Height), topLeft + new Vector2(0, Height - 6)];
}
