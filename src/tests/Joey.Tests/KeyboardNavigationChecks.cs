using Joey.LookAndFeel;

/// <summary>The arrows: the duel's table (005AA490) and the screens that are not the original's.</summary>
static class KeyboardNavigationChecks
{
    public static void Run(Action<bool, string> check)
    {
        const int monsters = NativeDuelKeyboard.Monsters, spells = NativeDuelKeyboard.Spells, field = NativeDuelKeyboard.FieldSpell, hand = NativeDuelKeyboard.Hand,
            fusion = NativeDuelKeyboard.FusionDeck, deck = NativeDuelKeyboard.Deck, grave = NativeDuelKeyboard.Graveyard, banished = NativeDuelKeyboard.Banished;
        static DuelSpot? Go(DuelSpot at, PointerDirection arrow, int cards = 5) => NativeDuelKeyboard.Move(at, arrow, cards, (_, _) => 3);
        DuelSpot Near(int region, int index = 0) => new(true, region, index);
        DuelSpot Far(int region, int index = 0) => new(false, region, index);
        void Walk(string name, PointerDirection arrow, params DuelSpot[] path) =>
            check(path.Zip(path.Skip(1)).All(step => Go(step.First, arrow) == step.Second), "Arrows on the table: " + name);

        Walk("along the near monsters", PointerDirection.Right, Near(field), Near(monsters), Near(monsters, 1), Near(monsters, 2), Near(monsters, 3), Near(monsters, 4), Near(grave), Near(field));
        Walk("along the near spells", PointerDirection.Left, Near(spells, 1), Near(spells), Near(fusion), Near(deck), Near(spells, 4));
        Walk("the far side is the near one turned around", PointerDirection.Left, Far(field), Far(monsters), Far(monsters, 1), Far(monsters, 2), Far(monsters, 3), Far(monsters, 4), Far(grave), Far(field));
        Walk("up from the hand", PointerDirection.Up, Near(hand, 1), Near(spells, 3), Near(monsters, 3), Far(monsters, 1), Far(spells, 1), Far(hand, 3), Near(hand, 3));
        Walk("up the piles", PointerDirection.Up, Near(deck), Near(grave), Near(banished), Far(field), Far(fusion), Far(hand, 3));
        Walk("the hand goes around", PointerDirection.Right, Near(hand, 3), Near(hand, 4), Near(hand));
        check(Go(Near(hand), PointerDirection.Left, 0) is null && Go(Near(hand), PointerDirection.Up, 0) == Near(spells, 3), "Arrows on the table: an empty hand is only left up or down");
        check(Enum.GetValues<PointerDirection>().All(arrow => new[] { monsters, spells, field, hand, fusion, deck, grave, banished }.All(region =>
            Go(Near(region), arrow) is not null && Go(Far(region), arrow) is not null)), "Arrows on the table: every place leads somewhere");

        // Two rows of options, the second one further to the left; a list beside them.
        DirectionalFocus.Area[] areas = [new(300, 0, 50, 19), new(360, 0, 50, 19), new(500, 0, 50, 19), new(300, 20, 50, 19), new(360, 20, 50, 19), new(300, 40, 50, 19), new(700, 4, 80, 60)];
        int Next(int from, PointerDirection arrow, float reach = DirectionalFocus.DefaultReach) => DirectionalFocus.Next(areas, areas[from], arrow, reach);
        check(Next(0, PointerDirection.Right) == 1 && Next(1, PointerDirection.Right) == 2 && Next(2, PointerDirection.Right) == 6 && Next(1, PointerDirection.Left) == 0, "Arrows on a screen: along a row");
        check(Next(0, PointerDirection.Down) == 3 && Next(1, PointerDirection.Down) == 4 && Next(4, PointerDirection.Down) == 5 && Next(5, PointerDirection.Up) == 3, "Arrows on a screen: down a column");
        check(Next(2, PointerDirection.Down, 600) == 4 && Next(0, PointerDirection.Up) == -1 && Next(0, PointerDirection.Left) == -1, "Arrows on a screen: the next line, however far aside, and nothing beyond the edge");
        check(DirectionalFocus.Nearest(areas, 330, 90) == 5 && DirectionalFocus.Nearest([], 0, 0) == -1, "Arrows on a screen: the nearest thing when nothing is pointed at");
    }
}
