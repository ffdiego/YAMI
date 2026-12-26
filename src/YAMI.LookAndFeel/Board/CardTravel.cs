namespace YAMI.LookAndFeel;

/// <summary>Position interpolation at 00418B60. Sizes, elapsed time and the cosine implementation are client policy.</summary>
public static class CardTravel
{
    public const int Updates = 8;
    private const int CounterStep = 0x20;
    private const int FixedOne = 0x10000;

    public static CardBounds Sample(CardBounds origin, CardBounds destination, int update)
    {
        if (update is < 0 or > Updates) throw new ArgumentOutOfRangeException(nameof(update));
        int index = (update * CounterStep / 2 - 0x80) & 0x1ff;
        int weight = (int)(Math.Cos(index * (Math.PI / 256)) * FixedOne);
        int Axis(int a, int b) => a + ((b - a) * weight >> 16);
        int width = Axis(origin.Width, destination.Width), height = Axis(origin.Height, destination.Height);
        int centerX = Axis(origin.X + origin.Width / 2, destination.X + destination.Width / 2);
        int centerY = Axis(origin.Y + origin.Height / 2, destination.Y + destination.Height / 2);
        return new(centerX - width / 2, centerY - height / 2, width, height);
    }

    /// <summary>V61, not native: the travel between this update and the next one; 0 is exactly the native sample.</summary>
    public static CardBounds Sample(CardBounds origin, CardBounds destination, int update, double fraction)
    {
        var from = Sample(origin, destination, update);
        return fraction <= 0 || update >= Updates ? from : Between(from, Sample(origin, destination, update + 1), fraction);
    }

    internal static int Between(int from, int to, double fraction) => (int)Math.Round(from + (to - from) * fraction);

    /// <summary>Interpolates the centre and the size, so that rounding does not shake the card.</summary>
    internal static CardBounds Between(CardBounds from, CardBounds to, double fraction)
    {
        int width = Between(from.Width, to.Width, fraction), height = Between(from.Height, to.Height, fraction);
        return new(Between(from.X + from.Width / 2, to.X + to.Width / 2, fraction) - width / 2,
            Between(from.Y + from.Height / 2, to.Y + to.Height / 2, fraction) - height / 2, width, height);
    }
}
