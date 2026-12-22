namespace Joey.LookAndFeel;

/// <summary>
/// The large card of Deck Construction turning to another one: it closes on its vertical axis in eight updates, and the
/// new one opens in eight more. Measured on the original (21/12/2026, three changes): the width is the cosine of steps
/// of 1/16 of a half turn, 200, 196, 184, 166, 141, 111, 76, 39, 0, and back; the card fades with it, and
/// <see cref="Opacity"/> is a fit of that fade, within 0.03 of the average.
/// </summary>
public sealed class CardPreviewSpin<T> where T : class
{
    public const int HalfTurnUpdates = 8;
    // 0 at rest; up to 8 closing the shown card; from 8 to 16 opening it as the next one.
    private double position;
    private T? next;
    private bool turning;

    /// <summary>The card on the side facing the player now; null is the card back shown before any card.</summary>
    public T? Shown { get; private set; }

    /// <summary>Asks for a card. While one opens, it closes again from where it is.</summary>
    public void Show(T? card)
    {
        if (ReferenceEquals(card, turning && position < HalfTurnUpdates ? next : Shown)) return;
        next = card;
        if (!turning) position = 0;
        else if (position >= HalfTurnUpdates) position = 2 * HalfTurnUpdates - position;
        turning = true;
    }

    public void Jump(T? card) => (Shown, next, turning, position) = (card, null, false, 0);

    public void Advance(double updates)
    {
        if (!turning) return;
        double before = position;
        position += updates;
        if (before < HalfTurnUpdates && position >= HalfTurnUpdates) Shown = next;
        if (position < 2 * HalfTurnUpdates) return;
        (turning, position) = (false, 0);
    }

    /// <param name="smooth">False shows whole updates only, as the original.</param>
    public double Width(bool smooth)
    {
        if (!turning) return 1;
        double at = smooth ? position : Math.Floor(position);
        return Math.Abs(Math.Cos(at * Math.PI / (2 * HalfTurnUpdates)));
    }

    public double Opacity(bool smooth) => Math.Pow(Width(smooth), 0.8);
}
