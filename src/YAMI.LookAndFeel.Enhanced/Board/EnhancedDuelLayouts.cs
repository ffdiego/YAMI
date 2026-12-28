namespace YAMI.LookAndFeel.Enhanced.Board;

/// <summary>The inspected card as tall as the screen, to be read on the card itself.</summary>
public class FullCardDuelLayout : DuelLayout
{
    public override string Id => "full-card";
    public override string Name => "Full card";
    public override CardBounds? Card(int width) => new(0, 0, 412, Height);
    // A column between the card and the table: the opponent's bar comes down from the top, the player's up from the bottom.
    public override DuelLifePlace Life(bool near, int width) => near
        ? new(new(414, 570, 58, 24), new(431, 336, 24, 228), new(446, 281))
        : new(new(414, 6, 58, 24), new(431, 36, 24, 228), new(426, 281));
}

/// <summary>The Life Points above and below as in the original, and between them the card as large as it fits. The panel is no
/// wider than the card: what a wide screen has left goes to the other side of the table, which stays near the middle.</summary>
public class TallCardDuelLayout : DuelLayout
{
    private const int Band = 44, CardHeight = Height - 2 * Band - 8, CardWidth = CardHeight * 59 / 86, Panel = CardWidth + 20;
    public override string Id => "tall-card";
    public override string Name => "Tall card";
    public override CardBounds? CardBesideLists => new((Panel - CardWidth) / 2, ListSigns + 2, CardWidth, CardHeight);
    public override int Width(double windowShape) => Math.Clamp((int)Math.Round(Height * windowShape), Panel + TableWidth, Wide);
    public override int TableLeft(int width) => Panel;
    public override CardBounds? Card(int width) => new((Panel - CardWidth) / 2, (Height - CardHeight) / 2, CardWidth, CardHeight);
    public override DuelLifePlace Life(bool near, int width)
    {
        int top = near ? Height - Band : 0, marks = Panel - 26;
        return new(new(62, top + 4, 130, 36), new(204, top + 11, marks - 10 - 204, 24), new(marks, top + 3));
    }
}

/// <summary>Nothing beside the table but the Life Points, the player's on the left and the opponent's on the right. The
/// card under the pointer comes up over the table.</summary>
public class FloatingCardDuelLayout : DuelLayout
{
    private const int RightEdge = 25;
    public override string Id => "floating-card";
    public override string Name => "Floating card";
    public override int Width(double windowShape) => Math.Clamp((int)Math.Round(Height * windowShape), NativeDuelLayout.CanvasWidth, Wide);
    public override int TableLeft(int width) => (width - TableWidth - RightEdge) / 2;
    public override int FloatingCardHeight => 560;
    public override DuelLifePlace Life(bool near, int width)
    {
        int margin = TableLeft(width), middle = near ? margin / 2 : width - margin / 2;
        int number = Math.Min(margin - 8, 120);
        return near
            ? new(new(middle - number / 2, 556, number, 36), new(middle - 13, 60, 26, 488), new(middle - 6, 12))
            : new(new(middle - number / 2, 8, number, 36), new(middle - 13, 52, 26, 488), new(middle - 6, 550));
    }
}
