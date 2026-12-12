namespace Joey.Core;

/// <summary>
/// Picks the Deck each side plays in the duel against the CPU.
/// <list type="bullet">
/// <item><b>CPU</b>: one of Joey's own CPU decks, read from <c>data.dat</c> (<c>j\file\cpu_*.ydc</c> and
/// <c>j\file\ful_*.ydc</c>, the files listed by <see cref="CpuDeckSelection"/>, selector VA 0044BBE0).
/// The sandbox has no campaign progression yet, so the pick is uniform over every deck the native table
/// can return, instead of the native level/pool row.</item>
/// <item><b>Player</b>: a random <c>.ydc</c> from the user's deck folder (<c>user/decks/</c>). When that folder
/// has no usable deck, the player falls back to a random CPU deck too.</item>
/// <item><b>Overrides</b>: <c>--player-deck=</c> and <c>--cpu-deck=</c> force a deck. The value is either a
/// path to a <c>.ydc</c> file or the name of a CPU deck, such as <c>cpu_013</c> or <c>ful_3exo</c>.</item>
/// </list>
/// Decks whose main list is not 40-80 cards, or that reference a card absent from the catalog, are skipped
/// (and reported) when picked at random; a forced deck that is invalid is an error.
/// </summary>
public sealed class DuelDeckChooser
{
    public sealed record Choice(string Source, IReadOnlyList<Card> Deck, IReadOnlyList<Card> FusionDeck);

    public const string PlayerDeckOption = "--player-deck=", CpuDeckOption = "--cpu-deck=";

    private readonly Dictionary<string, byte[]> cpuDecks; // key: short name, e.g. "cpu_013"
    private readonly IReadOnlyList<Card> catalog;
    private readonly string userDeckDirectory;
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
        userDeckDirectory = Path.Combine(userDirectory, "decks");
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

    public Choice ChooseCpu(Random random) =>
        forcedCpu is not null ? Forced(forcedCpu) : PickCpu(random) ?? throw new InvalidDataException("No usable CPU deck in data.dat.");

    public Choice ChoosePlayer(Random random)
    {
        if (forcedPlayer is not null) return Forced(forcedPlayer);
        string[] files;
        try { files = Directory.GetFiles(userDeckDirectory, "*.ydc"); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { files = []; }
        foreach (string file in files.OrderBy(_ => random.Next()))
        {
            try { return Resolve(file, DeckFile.Load(file)); }
            catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
            { Console.Error.WriteLine($"[deck] skipping {file}: {ex.Message}"); }
        }
        return PickCpu(random) ?? throw new InvalidDataException("No usable deck in user/decks or data.dat.");
    }

    private Choice? PickCpu(Random random)
    {
        foreach (var (name, bytes) in cpuDecks.OrderBy(_ => random.Next()))
        {
            try { return Resolve(name, DeckFile.Read(bytes)); }
            catch (InvalidDataException ex) { Console.Error.WriteLine($"[deck] skipping {name}: {ex.Message}"); }
        }
        return null;
    }

    private Choice Forced(string value)
    {
        string name = Path.GetFileNameWithoutExtension(value);
        if (!File.Exists(value) && cpuDecks.TryGetValue(name, out var bytes)) return Resolve(name, DeckFile.Read(bytes));
        return Resolve(value, DeckFile.Load(value));
    }

    private Choice Resolve(string source, DeckFile file)
    {
        if (!file.HasDuelSize) throw new InvalidDataException($"{source}: main list must have 40-80 cards");
        return new(source, file.Resolve(0, catalog), file.Resolve(DeckFile.FusionGroup, catalog));
    }

    // "data/J/file/CPU_000.ydc" (native path) -> "j\file\cpu_000.ydc" (archive entry).
    private static string ToArchiveEntry(string nativePath) =>
        (nativePath.StartsWith("data/", StringComparison.OrdinalIgnoreCase) ? nativePath[5..] : nativePath)
            .Replace('/', '\\').ToLowerInvariant();

    private static string ShortName(string entry) => Path.GetFileNameWithoutExtension(entry.Replace('\\', '/'));
}
