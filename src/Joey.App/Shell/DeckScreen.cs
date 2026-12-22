using Joey.Core;
using Raylib_cs;

static partial class Game
{
    static DeckFile? importedDeck;
    static IReadOnlyList<Card>[] deckGroups = [];
    static string deckPath = "", deckError = "";
    static int deckGroup, deckPage, deckSelected;
    static bool useImportedDeck, useTestFixture;

    static void InitializeDeck(string[] args, string archivePath)
    {
        string? option = args.FirstOrDefault(a => a.StartsWith("--deck=", StringComparison.OrdinalIgnoreCase));
        deckPath = option == null ? Path.Combine(Path.GetDirectoryName(Path.GetFullPath(archivePath))!, "deck.ydc") : option[7..];
        LoadDeck();
        // An explicit --deck= makes the debug hotseat duel (--hotseat) use it; --deck-1= is the opponent's deck.
        useImportedDeck = option != null && importedDeck?.HasDuelSize == true;
        string? second = Option(args, "--deck-1=");
        if (second != null)
        {
            try
            {
                var parsed = DeckFile.Load(second);
                if (!parsed.HasDuelSize) throw new InvalidDataException("--deck-1 main list must have 40-80 cards");
                secondDeckGroups = Enumerable.Range(0, 3).Select(g => parsed.Resolve(g, cards)).ToArray();
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
            { deckError = ex.Message; Console.Error.WriteLine(deckError); }
        }
        orderedDebugDeck = args.Contains("--deck-ordered");
        if (int.TryParse(Option(args, "--seed="), out int seed)) debugSeed = seed;
    }
    static IReadOnlyList<Card>[]? secondDeckGroups;
    static bool orderedDebugDeck;
    static int? debugSeed;
    static void LoadDeck()
    {
        try
        {
            var parsed = DeckFile.Load(deckPath);
            var resolved = Enumerable.Range(0, 3).Select(group => parsed.Resolve(group, cards)).ToArray();
            importedDeck = parsed; deckGroups = resolved; deckError = "";
            deckGroup = deckPage = deckSelected = 0;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
        {
            importedDeck = null; deckGroups = []; useImportedDeck = false;
            deckError = ex.Message;
        }
    }
    static int CheckDeck()
    {
        if (error.Length > 0) return 1;
        if (importedDeck == null) { Console.Error.WriteLine(deckError); return 1; }
        Console.WriteLine($"YDC: {deckPath}; header {importedDeck.HeaderHex}; main size accepted: {importedDeck.HasDuelSize}");
        for (int group = 0; group < deckGroups.Length; group++)
        {
            Console.WriteLine($"List {group}: {deckGroups[group].Count}");
            foreach (var card in deckGroups[group]) Console.WriteLine($"  {card.Id}: {card.Name}");
        }
        return 0;
    }
    static Duel NewDebugDuel()
    {
        if (useTestFixture) return new(cards);
        if (useImportedDeck && importedDeck?.HasDuelSize == true)
        {
            var other = secondDeckGroups ?? deckGroups;
            var fusion = deckGroups[DeckFile.FusionGroup].Where(FusionRules.IsFusionMonster).ToArray();
            var otherFusion = other[DeckFile.FusionGroup].Where(FusionRules.IsFusionMonster).ToArray();
            return Duel.FromDecks(deckGroups[0], other[0], debugSeed ?? 1979,
                firstFusionDeck: fusion, secondFusionDeck: otherFusion, shuffle: !orderedDebugDeck);
        }
        // Same playable 40-card pool as the CPU duel, but no CPU controller.
        var deck = StarterDeck.Create(playableCards);
        var extra = StarterDeck.CreateFusionDeck(playableCards);
        return Duel.FromDecks(deck, deck, Random.Shared.Next(), extra, extra);
    }
    static void StartDebugDuel()
    {
        Duel next;
        try { next = NewDebugDuel(); }
        catch (InvalidDataException ex) { duelStartError = ex.Message; return; }
        duelStartError = "";
        cpuOpponent = null;
        cpuBlocked = false;
        duel = next;
        StartDuelPresentation();
        QueueDuelOpening();
        if (!useTestFixture) QueueOpeningDeal();
        QueueInitialExodiaOpening();
        message = useImportedDeck ? secondDeckGroups != null ? "Imported decks: --deck for player 1, --deck-1 for player 2." : "Imported Main and Fusion Deck for both local players." :
            useTestFixture ? "Local test fixture (expanded starting hands)." : "Local two-player duel. Five opening cards per side.";
    }
}
