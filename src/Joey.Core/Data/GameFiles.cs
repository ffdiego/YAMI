namespace Joey.Core;

/// <summary>
/// The names of the original games' files. The three games call theirs <c>data.dat</c> and <c>Voice.dat</c>. Joey the Passion's keep these
/// names; beside them, Kaiba the Revenge's are <c>dataK.dat</c> and <c>voiceK.dat</c> and Yugi the Destiny's <c>dataY.dat</c> and
/// <c>voiceY.dat</c>. With their own names, they are also found in folders of their own. Upper or lower case is the same.
/// </summary>
public static class GameFiles
{
    private static string? Find(string? folder, string name)
    {
        try
        {
            return folder is null || !Directory.Exists(folder) ? null
                : Directory.EnumerateFiles(folder).FirstOrDefault(path => Path.GetFileName(path).Equals(name, StringComparison.OrdinalIgnoreCase));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
    }

    /// <summary><c>dataK.dat</c> of that folder.</summary>
    /// <param name="game">K or Y.</param>
    public static string? Named(string? folder, char game) => Find(folder, $"data{game}.dat");

    /// <summary><c>data.dat</c>, of whatever game the folder is.</summary>
    public static string? Plain(string? folder) => Find(folder, "data.dat");

    /// <summary>The voices that go with a data file: <c>voiceK.dat</c> with <c>dataK.dat</c>, <c>Voice.dat</c> with any other.</summary>
    public static string? VoiceOf(string dataPath)
    {
        string name = Path.GetFileNameWithoutExtension(dataPath);
        char game = name.Length == 5 ? char.ToUpperInvariant(name[4]) : ' ';
        return Find(Path.GetDirectoryName(Path.GetFullPath(dataPath)), game is 'K' or 'Y' ? $"voice{game}.dat" : "Voice.dat");
    }

    /// <summary>The folders beside the one of this file, where the other games usually are.</summary>
    public static IReadOnlyList<string> FoldersBeside(string dataPath)
    {
        try
        {
            string? own = Path.GetDirectoryName(Path.GetFullPath(dataPath));
            return Path.GetDirectoryName(own) is not { } games ? []
                : [.. Directory.EnumerateDirectories(games).Where(folder => folder != own).Order(StringComparer.OrdinalIgnoreCase)];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return []; }
    }
}
