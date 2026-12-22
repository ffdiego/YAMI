namespace Joey.Core;

/// <summary>A deck file of the player. <paramref name="Id"/> is its path inside the decks folder.</summary>
public sealed record SavedDeck(string Name, string Id, bool Preset);

/// <summary>The player's deck files: <c>decks/</c> has the player's own, <c>decks/Preset/</c> the ones that come with the
/// game. The file name is the deck's name. The original's <c>.ydc</c> files are read as well, never written.</summary>
public sealed class DeckLibrary(string directory, IReadOnlyList<Card> catalog)
{
    public const int MaximumNameLength = 40;
    private const string PresetFolder = "Preset";

    public string PresetDirectory => Path.Combine(directory, PresetFolder);

    /// <summary>The player's decks, then the presets, each by name.</summary>
    public IReadOnlyList<SavedDeck> List() => [.. Files(directory, preset: false), .. Files(PresetDirectory, preset: true)];

    public DeckFile Load(string id)
    {
        string path = Path.GetFullPath(Path.Combine(directory, id)), root = Path.GetFullPath(directory) + Path.DirectorySeparatorChar;
        if (!path.StartsWith(root, StringComparison.Ordinal)) throw new InvalidDataException("The deck is outside the decks folder.");
        return Read(path, catalog);
    }

    public static DeckFile Read(string path, IReadOnlyList<Card> catalog) =>
        Path.GetExtension(path).Equals(".txt", StringComparison.OrdinalIgnoreCase)
            ? DeckSpec.ReadDeck(File.ReadAllText(path), catalog) : DeckFile.Load(path);

    /// <summary>Whether the player already has a deck of that name. Presets are never overwritten.</summary>
    public bool Exists(string name) => File.Exists(Path.Combine(directory, name.Trim() + ".txt"));

    /// <summary>Saves among the player's own decks, replacing one of the same name.</summary>
    public SavedDeck Save(string name, DeckFile deck)
    {
        if (NameProblem(name) is { } problem) throw new InvalidDataException(problem);
        name = name.Trim();
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, name + ".txt"), draft = path + ".new";
        File.WriteAllText(draft, DeckSpec.Write(deck, catalog));
        File.Move(draft, path, overwrite: true); // a failed write never costs the deck that was there
        return new(name, name + ".txt", false);
    }

    /// <summary>Why a deck cannot have that name, on any system; null when it can.</summary>
    public static string? NameProblem(string name)
    {
        name = name.Trim();
        if (name.Length == 0) return "Give the deck a name.";
        if (name.Length > MaximumNameLength) return $"The name can have {MaximumNameLength} characters.";
        if (name.IndexOfAny(['/', '\\', ':', '*', '?', '"', '<', '>', '|']) >= 0 || name.Any(char.IsControl))
            return "The name cannot have / \\ : * ? \" < > |";
        string stem = name.Split('.')[0].ToUpperInvariant();
        if (name.StartsWith('.') || name.EndsWith('.') || stem is "CON" or "PRN" or "AUX" or "NUL" ||
            stem.Length == 4 && (stem.StartsWith("COM") || stem.StartsWith("LPT")) && char.IsDigit(stem[3]))
            return "That name is not allowed for a file.";
        return null;
    }

    private static IEnumerable<SavedDeck> Files(string folder, bool preset)
    {
        string[] files;
        try
        {
            files = Directory.Exists(folder)
                ? [.. Directory.GetFiles(folder).Where(f => Path.GetExtension(f).ToLowerInvariant() is ".txt" or ".ydc")] : [];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { files = []; }
        return files.Select(f => new SavedDeck(Path.GetFileNameWithoutExtension(f),
                preset ? PresetFolder + "/" + Path.GetFileName(f) : Path.GetFileName(f), preset))
            .OrderBy(deck => deck.Name, StringComparer.OrdinalIgnoreCase);
    }
}
