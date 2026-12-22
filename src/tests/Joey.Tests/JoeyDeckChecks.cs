using Joey.Core;

/// <summary>Deck files by card name, Joey's named decks and the stars.</summary>
static class JoeyDeckChecks
{
    public static void Run(Action<bool, string> check)
    {
        Card[] cards = [.. new[] { "Kuriboh", "7 Colored Fish", "M-Warrior #1", "Baby Dragon", "Kuriboh", "Kuriboh" }
            .Select((name, i) => new Card(i, (ushort)(10 + i), name, "", 0))];
        var (main, fusion, side) = DeckSpec.Parse(
            "# note\n[main]\n3 Kuriboh 2\nkuriboh\n7 Colored Fish\n2 7 colored fish\nM-Warrior #1\nKuriboh 3 x2\n[side]\nBaby Dragon\n", cards);
        check(main.SequenceEqual(new ushort[] { 14, 14, 14, 10, 11, 11, 11, 12, 15, 15 }) && fusion.Length == 0 && side.SequenceEqual(new ushort[] { 13 }),
            "U4 a deck file counts copies, tells the artworks of a name apart and reads names that start with a number");
        check(cards.Select(c => DeckSpec.NameOf(c, cards)).SequenceEqual(["Kuriboh", "7 Colored Fish", "M-Warrior #1", "Baby Dragon", "Kuriboh 2", "Kuriboh 3"]),
            "U4 only the second and later cards of a name are numbered");
        bool rejected = false;
        try { DeckSpec.Parse("[main]\nKuriboh 4\n", cards); } catch (InvalidDataException) { rejected = true; }
        check(rejected, "U4 a variation that does not exist is an error, not another card");
        var deck = DeckFile.Create(DeckFile.DefaultHeaderHex, main, [], side);
        check(Same(DeckSpec.ReadDeck(DeckSpec.Write(deck, cards, "test"), cards), deck), "U4 a written deck reads back the same");

        check(JoeyDecks.All.Count == 58 && JoeyDecks.All.Select(JoeyDecks.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() == 58 &&
            DuelDeckChooser.CpuDeckEntries.Select(e => Path.GetFileNameWithoutExtension(e.Replace('\\', '/'))).Order()
                .SequenceEqual(JoeyDecks.All.Order()), "Each of Joey's 58 decks has its own name");
        check(JoeyDecks.All.All(d => JoeyDecks.Name(d).IndexOfAny(['/', '\\', ':', '*', '?', '"', '<', '>', '|']) < 0),
            "Every deck name is a valid file name");
        check(Enumerable.Range(1, 9).All(stars => JoeyDecks.At(stars).Count >= 5) &&
            JoeyDecks.All.All(d => JoeyDecks.Stars(d).Count > 0) && JoeyDecks.At(1).All(d => d.StartsWith("cpu_")) &&
            JoeyDecks.At(9).Contains("ful_3exo") && !JoeyDecks.At(8).Contains("ful_3exo"),
            "Every number of stars has decks, every deck is reachable and Exodia waits for the ninth star");

        var record = new JoeyProgress();
        check(record.After(false).Stars == 1 && record.After(null) == record with { Draws = 1 }, "Stars never go below one and a draw keeps them");
        for (int i = 0; i < 12; i++) record = record.After(true);
        check(record is { Stars: 9, Wins: 12 } && record.After(false) is { Stars: 8, Losses: 1 }, "A win gives a star up to nine and a loss takes one");
        string folder = Path.Combine(Path.GetTempPath(), "yugire-stars-" + Guid.NewGuid().ToString("N")), path = Path.Combine(folder, "progress.json");
        try
        {
            check(JoeyProgress.Load(path) == new JoeyProgress(), "Without a saved record the player has one star");
            record.Save(path);
            check(JoeyProgress.Load(path) == record, "The record survives a restart");
        }
        finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
    }

    public static void RunWithArchive(Archive archive, IReadOnlyList<Card> cards, Action<bool, string> check)
    {
        string folder = Path.Combine(Path.GetTempPath(), "yugire-presets-" + Guid.NewGuid().ToString("N"));
        try
        {
            check(JoeyDecks.Export(archive, cards, folder) == 58 && JoeyDecks.Export(archive, cards, folder) == 0,
                "Joey's decks are written once");
            check(DuelDeckChooser.CpuDeckEntries.All(entry => Same(DeckFile.Read(archive.Read(entry)), DeckSpec.ReadDeck(File.ReadAllText(
                Path.Combine(folder, JoeyDecks.Name(Path.GetFileNameWithoutExtension(entry.Replace('\\', '/'))) + ".txt")), cards))),
                "Each text deck has exactly the cards of the original file");
            check(cards.Where(c => c.Name.Length > 0).All(c => DeckSpec.Find(DeckSpec.NameOf(c, cards), cards).Id == c.Id),
                "Every card of the game is found again by the name written for it");
        }
        finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
    }

    private static bool Same(DeckFile a, DeckFile b) =>
        a.Groups.Zip(b.Groups).All(pair => pair.First.Order().SequenceEqual(pair.Second.Order()));
}
