namespace Joey.LookAndFeel;

public enum PointerDirection { Up, Down, Left, Right }

/// <summary>A place of the table the arrows stop at: whose it is, its region (<see cref="NativeDuelKeyboard"/>) and the card in it.</summary>
public readonly record struct DuelSpot(bool Near, int Region, int Index);

/// <summary>
/// 005AA490: where each arrow takes the pointer in a duel. The regions are the original's own. The far side is the near one turned
/// around, so its arrows are the near side's opposite ones. Rows of different widths are crossed to the card nearest across (005BF330).
/// </summary>
public static class NativeDuelKeyboard
{
    public const int Monsters = 0, Spells = 5, FieldSpell = 10, Hand = 11, FusionDeck = 12, Deck = 13, Graveyard = 14, Banished = 15;
    public const int LastSlot = 4;

    /// <param name="handCount">Cards in the hand of the spot's own side.</param>
    /// <param name="nearest">The index, in a row given by side and region, of the card nearest across to the spot.</param>
    /// <returns>Null: the arrow does nothing there (a hand without cards).</returns>
    public static DuelSpot? Move(DuelSpot at, PointerDirection arrow, int handCount, Func<bool, int, int> nearest)
    {
        DuelSpot Own(int region, int index = 0) => at with { Region = region, Index = index };
        DuelSpot Other(int region, int index = 0) => new(!at.Near, region, index);
        DuelSpot Across(bool near, int region) => new(near, region, nearest(near, region));
        var turned = at.Near ? arrow : arrow switch
        {
            PointerDirection.Up => PointerDirection.Down,
            PointerDirection.Down => PointerDirection.Up,
            PointerDirection.Left => PointerDirection.Right,
            _ => PointerDirection.Left,
        };
        return (turned, at.Region) switch
        {
            (PointerDirection.Left or PointerDirection.Right, Hand) when handCount == 0 => null,
            (PointerDirection.Left, Monsters) => at.Index < 1 ? Own(FieldSpell) : Own(Monsters, at.Index - 1),
            (PointerDirection.Left, Spells) => at.Index < 1 ? Own(FusionDeck) : Own(Spells, at.Index - 1),
            (PointerDirection.Left, FieldSpell) => Own(Graveyard),
            (PointerDirection.Left, Hand) => Own(Hand, at.Index < 1 ? handCount - 1 : at.Index - 1),
            (PointerDirection.Left, FusionDeck) => Own(Deck),
            (PointerDirection.Left, Deck) => Own(Spells, LastSlot),
            (PointerDirection.Left, Graveyard or Banished) => Own(Monsters, LastSlot),

            (PointerDirection.Right, Monsters) => at.Index < LastSlot ? Own(Monsters, at.Index + 1) : Own(Graveyard),
            (PointerDirection.Right, Spells) => at.Index < LastSlot ? Own(Spells, at.Index + 1) : Own(Deck),
            (PointerDirection.Right, FieldSpell) => Own(Monsters),
            (PointerDirection.Right, Hand) => Own(Hand, at.Index < handCount - 1 ? at.Index + 1 : 0),
            (PointerDirection.Right, FusionDeck) => Own(Spells),
            (PointerDirection.Right, Deck) => Own(FusionDeck),
            (PointerDirection.Right, Graveyard or Banished) => Own(FieldSpell),

            (PointerDirection.Up, Monsters) => Other(Monsters, LastSlot - at.Index),
            (PointerDirection.Up, Spells) => Own(Monsters, at.Index),
            (PointerDirection.Up, FieldSpell) => Other(Banished),
            (PointerDirection.Up, Hand) => Across(at.Near, Spells),
            (PointerDirection.Up, FusionDeck) => Own(FieldSpell),
            (PointerDirection.Up, Deck) => Own(Graveyard),
            (PointerDirection.Up, Graveyard) => Own(Banished),
            (PointerDirection.Up, Banished) => Other(FieldSpell),

            (PointerDirection.Down, Monsters) => Own(Spells, at.Index),
            (PointerDirection.Down, Spells or FusionDeck or Deck) => Across(at.Near, Hand),
            (PointerDirection.Down, FieldSpell) => Own(FusionDeck),
            (PointerDirection.Down, Hand) => Across(!at.Near, Hand),
            (PointerDirection.Down, Graveyard) => Own(Deck),
            (PointerDirection.Down, Banished) => Own(Graveyard),
            _ => null,
        };
    }
}
