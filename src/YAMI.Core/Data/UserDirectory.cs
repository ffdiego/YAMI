namespace YAMI.Core;

/// <summary>The game's folder, <c>YAMI</c>, in a place all programs share.</summary>
public static class AppFolder
{
    public static string In(string place) => Path.Combine(place, "YAMI");

    /// <summary>Under the user's local application data, for what every copy of the game shares.</summary>
    public static string Shared(string folder) => Path.Combine(In(Place(Environment.SpecialFolder.LocalApplicationData)), folder);

    /// <summary>Under the user's application data: the player's files when there is no writing beside the executable.</summary>
    public static string Roaming => In(Place(Environment.SpecialFolder.ApplicationData));

    // Not verified: a system folder that does not exist yet would come back empty, and the game's would go to the current one.
    private static string Place(Environment.SpecialFolder folder) => Environment.GetFolderPath(folder, Environment.SpecialFolderOption.DoNotVerify);
}

/// <summary>Where the player's files live (options, decks, online settings): <c>user/</c> beside the executable, or
/// the profile's application data folder when that place cannot be written, as under Program Files.</summary>
public static class UserDirectory
{
    /// <param name="fallback">The folder used without write access beside the executable.</param>
    public static string Resolve(string executableDirectory, string fallback)
    {
        string beside = Path.Combine(executableDirectory, "user");
        return CanWrite(beside) ? beside : fallback;
    }

    public static string Default() => Resolve(AppContext.BaseDirectory, AppFolder.Roaming);

    /// <summary>Makes the folders the player may put files in, so that there is a place to drop them.</summary>
    public static void Prepare(params IEnumerable<string> folders)
    {
        foreach (string folder in folders)
            try { Directory.CreateDirectory(folder); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Console.Error.WriteLine($"[folders] cannot make {folder}: {ex.Message}"); }
    }

    private static bool CanWrite(string directory)
    {
        try
        {
            Directory.CreateDirectory(directory);
            using var probe = new FileStream(Path.Combine(directory, $".write-{Guid.NewGuid():N}"), FileMode.CreateNew,
                FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return false; }
    }
}
