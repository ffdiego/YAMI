namespace YAMI.LookAndFeel;

/// <summary>Where a player's Life Points go in a <see cref="DuelLayout"/>.</summary>
/// <param name="Number">The digits are fitted in the middle of this box.</param>
/// <param name="Meter">The bar. It empties towards the number.</param>
/// <param name="Marks">Top left corner of the Match Duel's three marks (13×38).</param>
public sealed record DuelLifePlace(CardBounds Number, CardBounds Meter, CardPoint Marks)
{
    public bool Vertical => Meter.Height > Meter.Width;
}

/// <summary>The card's words, apart from its picture: name, type and ATK/DEF in one box, the description in another.</summary>
public sealed record DuelTextPlace(CardBounds Heading, CardBounds Description, int TextSize);

/// <summary>
/// E13: how the duel screen is arranged. The table, with its phase column, piles, hands and windows, is always the
/// original's and only moves sideways; a layout says where it goes and what is around it. All positions are on a screen
/// 600 high and <see cref="Width"/> wide. To make another one, derive from this class and list it in
/// <see cref="DuelLookAndFeel.Layouts"/>: there is nothing else to change.
/// </summary>
public abstract class DuelLayout
{
    public const int Height = NativeDuelLayout.CanvasHeight;
    /// <summary>The table, from the torn edge of the panel to the right border of the original screen.</summary>
    public const int TableWidth = NativeDuelLayout.CanvasWidth - NativeTableLeft;
    public const int NativeTableLeft = 205;
    /// <summary>A 16:9 screen.</summary>
    public const int Wide = 1067;

    /// <summary>What the options file keeps.</summary>
    public abstract string Id { get; }
    public abstract string Name { get; }

    /// <summary>The width of the screen in a window of this shape (width / height). What does not fit gets black bars.</summary>
    public virtual int Width(double windowShape) => Wide;
    public virtual int TableLeft(int width) => width - TableWidth;

    /// <summary>The inspected card. Null: it has no place of its own.</summary>
    public virtual CardBounds? Card(int width) => null;
    /// <summary>The card under the pointer comes up over the table at this height, on the side away from the pointer; 0 never.</summary>
    public virtual int FloatingCardHeight => 0;
    public virtual DuelTextPlace? Text(int width) => null;
    public abstract DuelLifePlace Life(bool near, int width);

    /// <summary>The inspected card in the Card List and in the Deck Construction, on the left under their signs (<see cref="ListSigns"/>); as much
    /// on its right as on its left. Null: the original's small card with the text under it.</summary>
    public virtual CardBounds? CardBesideLists => null;
    public const int ListSigns = 88;
}

/// <summary>The original's screen. The App draws it with the original's own positions, not from here.</summary>
public sealed class ClassicDuelLayout : DuelLayout
{
    public override string Id => "classic";
    public override string Name => "Classic";
    public override int Width(double windowShape) => NativeDuelLayout.CanvasWidth;
    public override CardBounds? Card(int width) => NativeDetailPanel.PreviewBounds;
    public override DuelLifePlace Life(bool near, int width) => new(new(60, near ? 528 : 1, 126, 34), new(14, near ? 571 : 43, 180, 20), new(190, near ? 530 : 2));
}

/// <summary>The card as in the original, with its text beside and below it in a large, plain face. It needs no
/// high-definition cards.</summary>
public class LargeTextDuelLayout : DuelLayout
{
    private const int Band = 44;
    public override string Id => "large-text";
    public override string Name => "Large text";
    public override CardBounds? Card(int width) => new(12, Band + 10, 200, 290);
    public override DuelTextPlace? Text(int width) => new(new(226, Band + 12, 232, 286), new(14, Band + 310, 444, Height - 2 * Band - 318), 19);
    public override DuelLifePlace Life(bool near, int width)
    {
        int top = near ? Height - Band : 0;
        return new(new(62, top + 4, 130, 36), new(204, top + 11, 236, 24), new(446, top + 3));
    }
}
