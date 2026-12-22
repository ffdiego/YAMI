namespace Joey.Core;

/// <summary>A replay file of the player.</summary>
/// <param name="Original">A <c>.ydr</c> of the original game, which is only read.</param>
public sealed record SavedReplay(string Name, DateTime Saved, bool Original = false);

/// <summary>The player's replays, one file each, named after the replay.</summary>
public sealed class ReplayLibrary(string directory)
{
    private const string Extension = ".replay", OriginalExtension = ".ydr";

    private static bool IsKind(string file, string extension) => Path.GetExtension(file).Equals(extension, StringComparison.OrdinalIgnoreCase);

    /// <summary>The newest first.</summary>
    public IReadOnlyList<SavedReplay> List()
    {
        try
        {
            return !Directory.Exists(directory) ? []
                : [.. Directory.GetFiles(directory).Where(file => IsKind(file, Extension) || IsKind(file, OriginalExtension))
                    .Select(file => new SavedReplay(Path.GetFileNameWithoutExtension(file), File.GetLastWriteTime(file), IsKind(file, OriginalExtension)))
                    .OrderByDescending(replay => replay.Saved).ThenBy(replay => replay.Name, StringComparer.OrdinalIgnoreCase)];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return []; }
    }

    public DuelRecording Load(string name) => DuelRecording.Read(File.ReadAllText(PathOf(name)));

    /// <summary>Where an original replay is; its format is not the Core's.</summary>
    public string OriginalPath(SavedReplay replay) => Directory.GetFiles(directory)
        .First(file => IsKind(file, OriginalExtension) && Path.GetFileNameWithoutExtension(file) == replay.Name);

    /// <summary>Saves it, replacing one of the same name.</summary>
    public void Save(string name, DuelRecording recording)
    {
        string path = PathOf(name), draft = path + ".new";
        Directory.CreateDirectory(directory);
        File.WriteAllText(draft, recording.Write());
        File.Move(draft, path, overwrite: true);
    }

    private string PathOf(string name) => DeckLibrary.NameProblem(name) is { } problem ? throw new InvalidDataException(problem)
        : Path.Combine(directory, name.Trim() + Extension);
}
