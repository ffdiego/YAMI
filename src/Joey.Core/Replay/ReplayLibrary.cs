namespace Joey.Core;

/// <summary>A replay file of the player.</summary>
public sealed record SavedReplay(string Name, DateTime Saved);

/// <summary>The player's replays, one file each, named after the replay.</summary>
public sealed class ReplayLibrary(string directory)
{
    private const string Extension = ".replay";

    /// <summary>The newest first.</summary>
    public IReadOnlyList<SavedReplay> List()
    {
        try
        {
            return !Directory.Exists(directory) ? []
                : [.. Directory.GetFiles(directory, "*" + Extension).Select(file => new SavedReplay(Path.GetFileNameWithoutExtension(file), File.GetLastWriteTime(file)))
                    .OrderByDescending(replay => replay.Saved).ThenBy(replay => replay.Name, StringComparer.OrdinalIgnoreCase)];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return []; }
    }

    public DuelRecording Load(string name) => DuelRecording.Read(File.ReadAllText(PathOf(name)));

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
