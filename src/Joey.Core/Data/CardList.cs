using System.Buffers.Binary;

namespace Joey.Core;

// Native hit testing: 0x0047DE80; drawing loop: 0x0047E750.
public readonly record struct CardGrid(int X, int Y, int Columns = 10)
{
    public const int Rows = 5;
    public int PageSize => Columns * Rows;
    public const int PitchX = 55, PitchY = 87, CardWidth = 50, CardHeight = 72;
    public (int X, int Y) Cell(int slot)
    {
        if (slot < 0 || slot >= PageSize) throw new ArgumentOutOfRangeException(nameof(slot));
        return (X + slot % Columns * PitchX, Y + slot / Columns * PitchY);
    }
    /// <summary>The grid with as many columns as fit in <paramref name="extra"/> more pixels, centred in them.</summary>
    public CardGrid Widened(int extra) => this with { X = X + extra % PitchX / 2, Columns = Columns + extra / PitchX };
    public int Hit(float x, float y)
    {
        x -= X; y -= Y;
        if (x < 0 || y < 0 || x >= Columns * PitchX || y >= Rows * PitchY ||
            x % PitchX >= CardWidth || y % PitchY >= CardHeight) return -1;
        return (int)(x / PitchX) + (int)(y / PitchY) * Columns;
    }
    public int LastPage(int count) => Math.Max(0, (count - 1) / PageSize);
}

public sealed record CardListResources(CardGrid Grid, SceneSprite Previous, SceneSprite Next,
    SceneSprite CurrentPage, SceneSprite TotalPages)
{
    public const string Frame = @"j\list\card_waku_s.bmp", Left = @"j\list\pe_yaji_l.bmp",
        Right = @"j\list\pe_yaji_r.bmp", Digits = @"j\list\page_font.bmp",
        CountDigits = @"j\list\get_font.bmp", CountSymbols = @"j\list\get_symbol.bmp";
    /// <summary>get_symbol.bmp holds "/", "." and "%", 13, 9 and 16 pixels wide (list_scene.txt).</summary>
    public const int SlashWidth = 13;
    public const string All = @"j\list\e_allcards1.bmp", AllSelected = @"j\list\e_allcards2.bmp",
        Joey = @"j\list\joey_only1.bmp", JoeySelected = @"j\list\joey_only2.bmp";
    public SceneSprite AllPosition { get; init; }
    public SceneSprite JoeyPosition { get; init; }
    /// <summary>Top right corner of the card count on the plaque ("collection rate" in the original).</summary>
    public SceneSprite CountPosition { get; init; }
    public static CardListResources Load(Archive archive)
    {
        byte[] scene = archive.Read(@"j\list\list_scene.txt");
        var grid = SceneSprite.Find(scene, "card_waku_s.bmp");
        return new(new(grid.X, grid.Y), SceneSprite.Find(scene, "pe_yaji_l.bmp"),
            SceneSprite.Find(scene, "pe_yaji_r.bmp"), SceneSprite.Find(scene, "page_font.bmp"),
            SceneSprite.Find(scene, "page_font.bmp", 1))
        {
            AllPosition = SceneSprite.Find(scene, "?_allcards1.bmp"),
            JoeyPosition = SceneSprite.Find(scene, "joey_only1.bmp"),
            CountPosition = SceneSprite.Find(scene, "get_font.bmp")
        };
    }
    public static List<Card> Sort(IEnumerable<Card> cards, byte[] ranks)
    {
        if (ranks.Length % 2 != 0) throw new InvalidDataException("Truncated card sort table");
        var ranked = cards.Select(card =>
        {
            if (card.Index < 0 || card.Index >= ranks.Length / 2) throw new InvalidDataException("Card index outside sort table");
            return (Card: card, Rank: BinaryPrimitives.ReadUInt16LittleEndian(ranks.AsSpan(card.Index * 2)));
        }).ToList();
        // Unnamed resource records stay available, after named cards in this unrestricted demo.
        return ranked.OrderBy(c => c.Card.Name.Length == 0).ThenBy(c => c.Rank).ThenBy(c => c.Card.Index)
            .Select(c => c.Card).ToList();
    }
    // 0x004024E0 reads CARD_Pack.bin; 0x0047DBB0 tests membership against a version mask.
    // A mask of 7 includes all three releases and does not check save/unlock state.
    public static List<Card> ForPacks(IEnumerable<Card> cards, byte[] packs, ushort mask = 7)
    {
        if (packs.Length % 2 != 0) throw new InvalidDataException("Truncated card pack table");
        return cards.Where(card =>
        {
            if (card.Index < 0 || card.Index >= packs.Length / 2) throw new InvalidDataException("Card index outside pack table");
            return (BinaryPrimitives.ReadUInt16LittleEndian(packs.AsSpan(card.Index * 2)) & mask) != 0;
        }).ToList();
    }
}
