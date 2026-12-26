namespace YAMI.LookAndFeel;

/// <summary>
/// Which of the things that can be pressed on a screen an arrow goes to. Not the original's: its screens outside the duel are not
/// these, and there it only goes through the buttons.
/// </summary>
public static class DirectionalFocus
{
    public readonly record struct Area(float X, float Y, float Width, float Height)
    {
        public float Right => X + Width;
        public float Bottom => Y + Height;
        public bool Contains(float x, float y) => x >= X && x < Right && y >= Y && y < Bottom;
        public Area Sideways => new(Y, X, Height, Width);
    }

    /// <summary>What lies this far to the side of a column still belongs to it.</summary>
    public const float DefaultReach = 45;

    /// <param name="from">What the pointer is on, or the pointer itself as an empty area.</param>
    /// <returns>An index into <paramref name="areas"/>, or -1.</returns>
    public static int Next(IReadOnlyList<Area> areas, Area from, PointerDirection arrow, float reach = DefaultReach)
    {
        bool along = arrow is PointerDirection.Left or PointerDirection.Right, forward = arrow is PointerDirection.Right or PointerDirection.Down;
        var start = along ? from : from.Sideways;
        int best = -1;
        (int Tier, float Cost) lowest = (int.MaxValue, float.MaxValue);
        for (int i = 0; i < areas.Count; i++)
        {
            var area = along ? areas[i] : areas[i].Sideways;
            float ahead = forward ? area.X - start.Right : start.X - area.Right;
            if (areas[i] == from || ahead < -2) continue;
            float aside = Math.Max(0, Math.Max(area.Y - start.Bottom, start.Y - area.Bottom));
            float off = Math.Abs(area.Y + area.Height / 2 - start.Y - start.Height / 2);
            // In a row, only what is level with it; in a column, the next line first, whatever is in it. Then anything on that side.
            bool level = aside <= (along ? 4 : reach);
            var cost = (level ? 0 : 1, !level ? ahead + 4 * aside : along ? ahead + off / 2 : 10 * ahead + aside + off / 100);
            if (cost.CompareTo(lowest) >= 0) continue;
            (lowest, best) = (cost, i);
        }
        return best;
    }

    public static int Nearest(IReadOnlyList<Area> areas, float x, float y)
    {
        int best = -1;
        float shortest = float.MaxValue;
        for (int i = 0; i < areas.Count; i++)
        {
            float dx = Math.Max(0, Math.Max(areas[i].X - x, x - areas[i].Right)), dy = Math.Max(0, Math.Max(areas[i].Y - y, y - areas[i].Bottom));
            if (dx * dx + dy * dy >= shortest) continue;
            (shortest, best) = (dx * dx + dy * dy, i);
        }
        return best;
    }
}
