namespace YAMI.Core;

/// <summary>The game's folder in a place all programs share. It is <c>YAMI</c>; whoever has one of before the game had this name keeps using it.</summary>
public static class AppFolder
{
    public const string Name = "YAMI", Before = "YugiRE";

    public static string In(string place)
    {
        string now = Path.Combine(place, Name), before = Path.Combine(place, Before);
        return !Directory.Exists(now) && Directory.Exists(before) ? before : now;
    }

    /// <summary>Under the user's local application data, for what every copy of the game shares.</summary>
    public static string Shared(string folder) => Path.Combine(In(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)), folder);
}

/// <summary>Where the player's files live (options, decks, online settings): <c>user/</c> beside the executable, or
/// the profile's application data folder when that place cannot be written, as under Program Files.</summary>
public static class UserDirectory
{
    public static string Resolve(string executableDirectory, string applicationData)
    {
        string beside = Path.Combine(executableDirectory, "user");
        return CanWrite(beside) ? beside : AppFolder.In(applicationData);
    }

    public static string Default() => Resolve(AppContext.BaseDirectory,
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData));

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
