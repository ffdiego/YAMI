namespace YAMI.Core;

/// <summary>
/// Picks the Deck each side plays in the duel against the CPU.
/// <list type="bullet">
/// <item><b>CPU</b>: one of Joey's own CPU decks, read from <c>data.dat</c> (<c>j\file\cpu_*.ydc</c> and
/// <c>j\file\ful_*.ydc</c>, the files listed by <see cref="CpuDeckSelection"/>, selector VA 0044BBE0).
/// The player's stars choose the row (<see cref="JoeyDecks.At"/>). Kaiba and Yugi bring their own (<see cref="OpponentDecks"/>).</item>
/// <item><b>Player</b>: the deck set up in Deck Construction, or a random one (<c>.txt</c> by card name, or the original's <c>.ydc</c>) from the user's deck
/// folder (<c>user/decks/</c>); when it has none, one of the preset decks in <c>user/decks/Preset/</c>, which are
/// Joey's decks written there the first time.</item>
/// <item><b>Overrides</b>: <c>--player-deck=</c> and <c>--cpu-deck=</c> force a deck. The value is either a
/// path to a <c>.ydc</c> file or the name of a CPU deck, such as <c>cpu_013</c> or <c>ful_3exo</c>.</item>
/// </list>
/// Decks whose main list is not 40-80 cards, or that reference a card absent from the catalog, are skipped
/// (and reported) when picked at random; a forced deck that is invalid is an error.
/// </summary>
public sealed class DuelDeckChooser
{
    public sealed record Choice(string Source, IReadOnlyList<Card> Deck, IReadOnlyList<Card> FusionDeck, IReadOnlyList<Card> SideDeck);

    public const string PlayerDeckOption = "--player-deck=", CpuDeckOption = "--cpu-deck=";

    private readonly Dictionary<string, byte[]> cpuDecks; // key: short name, e.g. "cpu_013"
    private readonly IReadOnlyList<Card> catalog;
    private readonly string? forcedPlayer, forcedCpu;

    /// <summary>Every deck file the native CPU selector can return, as archive entry names.</summary>
    public static IReadOnlyList<string> CpuDeckEntries { get; } = Array.AsReadOnly(
        Enumerable.Range(1, 7).SelectMany(level => CpuDeckSelection.Options((byte)level, 0))
            .Concat(Enumerable.Range(1, 7).SelectMany(level => CpuDeckSelection.Options((byte)level, 1)))
            .Select(ToArchiveEntry).Distinct(StringComparer.OrdinalIgnoreCase).ToArray());

    /// <param name="archive">Open <c>data.dat</c>; the CPU decks are read once, here.</param>
    /// <param name="catalog">Cards the decks resolve against (IDs are resource IDs).</param>
    /// <param name="userDirectory">The user folder; its <c>decks/</c> subfolder is created if missing.</param>
    public DuelDeckChooser(Archive archive, IReadOnlyList<Card> catalog, string userDirectory,
        string? forcedPlayer = null, string? forcedCpu = null)
    {
        this.catalog = catalog;
        cpuDecks = CpuDeckEntries.ToDictionary(ShortName, archive.Read, StringComparer.OrdinalIgnoreCase);
        string userDeckDirectory = Path.Combine(userDirectory, "decks");
        Library = new(userDeckDirectory, catalog);
        try { Directory.CreateDirectory(userDeckDirectory); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        this.forcedPlayer = forcedPlayer;
        this.forcedCpu = forcedCpu;
    }

    /// <summary>Reads the overrides from command-line arguments.</summary>
    public static DuelDeckChooser FromArgs(Archive archive, IReadOnlyList<Card> catalog, string userDirectory,
        IEnumerable<string> args)
    {
        string? Value(string prefix) => args.FirstOrDefault(a => a.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))?[prefix.Length..];
        return new(archive, catalog, userDirectory, Value(PlayerDeckOption), Value(CpuDeckOption));
    }

    /// <summary>Joey's deck was chosen on the command line: the duel does not count for the stars.</summary>
    public bool CpuDeckForced => forcedCpu is not null;

    /// <summary>Reads the decks of Kaiba or Yugi from his own game (<see cref="OpponentDecks"/>).</summary>
    public void AddOpponent(string opponent, Archive archive)
    {
        foreach (string deck in OpponentDecks.All(opponent))
            if (archive.Contains(OpponentDecks.Entry(opponent, deck))) cpuDecks[deck] = archive.Read(OpponentDecks.Entry(opponent, deck));
    }

    /// <param name="opponent">Whose decks: "joey", or one added with <see cref="AddOpponent"/>.</param>
    public Choice ChooseCpu(Random random, int stars, string opponent = "joey") =>
        forcedCpu is not null ? Forced(forcedCpu)
            : PickCpu(random, OpponentDecks.At(opponent, stars).Where(cpuDecks.ContainsKey)) ?? PickCpu(random, JoeyDecks.At(stars)) ?? throw new InvalidDataException("No usable CPU deck in data.dat.");

    /// <summary>The player's decks, for the Deck Construction screen.</summary>
    public DeckLibrary Library { get; }

    /// <param name="chosen">The deck the player set up (<see cref="SavedDeck.Id"/>); null picks one at random.</param>
    /// <exception cref="InvalidDataException">The chosen deck cannot be played: the message says why.</exception>
    public Choice ChoosePlayer(Random random, string? chosen = null)
    {
        if (forcedPlayer is not null) return Forced(forcedPlayer);
        var decks = Library.List();
        if (decks.FirstOrDefault(deck => deck.Id == chosen) is { } own)
        {
            DeckFile file;
            try { file = Library.Load(own.Id); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { throw new InvalidDataException($"{own.Name}: {ex.Message}"); }
            if (DeckRules.Problems(file, catalog) is { Count: > 0 } problems) throw new InvalidDataException($"{own.Name}: {problems[0]}");
            return Resolve(own.Name, file);
        }
        // Without a choice, one of the player's own; without any, a preset.
        foreach (var deck in decks.OrderBy(deck => deck.Preset).ThenBy(_ => random.Next()))
        {
            try
            {
                var file = Library.Load(deck.Id);
                if (DeckRules.Problems(file, catalog) is not { Count: > 0 } problems) return Resolve(deck.Name, file);
                Console.Error.WriteLine($"[deck] skipping {deck.Id}: {problems[0]}");
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
            { Console.Error.WriteLine($"[deck] skipping {deck.Id}: {ex.Message}"); }
        }
        return PickCpu(random, JoeyDecks.All) ?? throw new InvalidDataException("No usable deck in user/decks or data.dat.");
    }

    /// <summary>Writes Joey's decks to the preset folder the first time; a folder the player emptied stays empty.</summary>
    public void WritePresets(Archive archive)
    {
        if (Directory.Exists(Library.PresetDirectory)) return;
        try { JoeyDecks.Export(archive, catalog, Library.PresetDirectory); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        { Console.Error.WriteLine($"[deck] cannot write the preset decks to {Library.PresetDirectory}: {ex.Message}"); }
    }

    private Choice? PickCpu(Random random, IEnumerable<string> among)
    {
        foreach (string name in among.OrderBy(_ => random.Next()))
        {
            try { return Resolve(name, DeckFile.Read(cpuDecks[name])); }
            catch (InvalidDataException ex) { Console.Error.WriteLine($"[deck] skipping {name}: {ex.Message}"); }
        }
        return null;
    }

    private Choice Forced(string value)
    {
        string name = Path.GetFileNameWithoutExtension(value);
        if (!File.Exists(value) && cpuDecks.TryGetValue(name, out var bytes)) return Resolve(name, DeckFile.Read(bytes));
        return Resolve(value, DeckLibrary.Read(value, catalog));
    }

    private Choice Resolve(string source, DeckFile file)
    {
        if (!file.HasDuelSize) throw new InvalidDataException($"{source}: main list must have 40-80 cards");
        return new(source, file.Resolve(0, catalog), file.Resolve(DeckFile.FusionGroup, catalog), file.Resolve(DeckFile.SideGroup, catalog));
    }

    // "data/J/file/CPU_000.ydc" (native path) -> "j\file\cpu_000.ydc" (archive entry).
    private static string ToArchiveEntry(string nativePath) =>
        (nativePath.StartsWith("data/", StringComparison.OrdinalIgnoreCase) ? nativePath[5..] : nativePath)
            .Replace('/', '\\').ToLowerInvariant();

    private static string ShortName(string entry) => Path.GetFileNameWithoutExtension(entry.Replace('\\', '/'));
}
