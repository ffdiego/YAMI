namespace YAMI.LookAndFeel;

/// <summary>Where a listed card is and what is known of it, bit by bit as 0040CB50 gives them; the icons follow the bits.</summary>
[Flags]
public enum NativeListCardNote
{
    None = 0,
    Hand = 1, Deck = 2, Graveyard = 4, FusionDeck = 8, Banished = 0x10,
    /// <summary>A monster that must first be Special Summoned its own way: it cannot be revived.</summary>
    CannotBeRevived = 0x40,
    FusionMaterial = 0x80,
    FusionGate = 0x100,
    /// <summary>Kept outside the game until it comes back.</summary>
    HeldByDimensionhole = 0x200,
    HeldByLightforceSword = 0x400,
}

/// <summary>
/// What 0043B280 draws around each card of a list (0043B57C..0043B940), from the middle of the card's slot: a band over it, blue for an own
/// card and red for one of the opponent's, with the icons of <see cref="NativeListCardNote"/> in a row on it (list_icon.txt); ATK/DEF under a
/// monster, in the small digits of number.txt; and, in a list of several picks, the number of each pick.
/// </summary>
public static class NativeListCardMarks
{
    const string Icons = @"j\duel\list_icon\";
    public const string OwnBand = Icons + "list_myself.bmp", OpponentBand = Icons + "list_oppo.bmp";
    public const string PickFont = @"j\duel\font\damage01.bmp";
    public const int PickColumns = 12;
    public const int CardHeight = 72, IconSize = 16, SeparatorGlyph = 10;
    // The middle of the band and its icons, over the card's edge.
    const int BandY = -CardHeight / 2 - 8;
    const int NumbersY = CardHeight / 2 + 4, AttackRight = -3, SeparatorRight = 3, DefenseRight = 0x1B;

    static readonly string[] sprites = [.. new[] { "hand", "deck", "grave", "fusion", "exception", "board", "summon", "material", "gate", "hole", "fusatu" }
        .Select(name => $"{Icons}list_{name}.bmp")];

    public static IEnumerable<string> Resources => sprites.Append(OwnBand).Append(OpponentBand);

    public static CardPoint BandCenter(CardPoint slot) => new(slot.X, slot.Y + BandY);

    /// <summary>The icons and their top left corners, centred over the card.</summary>
    public static IEnumerable<(string Sprite, int X, int Y)> IconsOf(NativeListCardNote note, CardPoint slot)
    {
        int x = slot.X - int.PopCount((int)note) * IconSize / 2;
        for (int bit = 0; bit < sprites.Length; bit++)
        {
            if (((int)note & 1 << bit) == 0) continue;
            yield return (sprites[bit], x, slot.Y + BandY - IconSize / 2);
            x += IconSize;
        }
    }

    /// <summary>The glyphs of "ATK/DEF" and their top left corners (00480280, 004803C0: from the right edge of each number).</summary>
    public static IEnumerable<(int Glyph, int X, int Y)> Numbers(int attack, int defense, CardPoint slot, int glyphWidth)
    {
        int y = slot.Y + NumbersY;
        yield return (SeparatorGlyph, slot.X + SeparatorRight - glyphWidth, y);
        foreach (var (value, right) in new[] { (attack, AttackRight), (defense, DefenseRight) })
        {
            int x = slot.X + right, rest = value;
            do
            {
                x -= glyphWidth;
                yield return (rest % 10, x, y);
                rest /= 10;
            } while (rest != 0);
        }
    }
}
