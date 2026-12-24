namespace Joey.LookAndFeel;

/// <summary>
/// The pointer moved by the game itself (object at 005F33E4): 0047FCB0 keeps where it is and how far it must go, and each Update
/// (0047FD20) puts it at sin of 6 equal steps to a quarter turn. A pointer the player moves meanwhile is left alone.
/// </summary>
public sealed class NativePointerGlide
{
    public const int Steps = 6, QuarterTurn = 0x80;
    private (int X, int Y) from, distance;
    private int step;

    public bool Active { get; private set; }
    /// <summary>Where the pointer was last put.</summary>
    public (int X, int Y) Position { get; private set; }

    public (int X, int Y) Target => (from.X + distance.X, from.Y + distance.Y);

    public void Start((int X, int Y) pointer, (int X, int Y) target)
    {
        (from, distance, step, Active, Position) = (pointer, (target.X - pointer.X, target.Y - pointer.Y), 0, true, pointer);
    }

    /// <summary>The player moved the pointer: the glide ends where it is.</summary>
    public void Cancel() => Active = false;

    public (int X, int Y) Update()
    {
        if (!Active) return Position;
        step++;
        int sine = (int)(Math.Sin(QuarterTurn * step / Steps * Math.PI / (2 * QuarterTurn)) * 0x10000);
        Position = (from.X + (int)((long)distance.X * sine >> 16), from.Y + (int)((long)distance.Y * sine >> 16));
        if (step == Steps) Active = false;
        return Position;
    }
}
