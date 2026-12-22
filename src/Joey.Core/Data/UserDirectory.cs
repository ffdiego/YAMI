namespace Joey.Core;

/// <summary>Where the player's files live (options, decks, online settings): <c>user/</c> beside the executable, or
/// the profile's application data folder when that place cannot be written, as under Program Files.</summary>
public static class UserDirectory
{
    public static string Resolve(string executableDirectory, string applicationData)
    {
        string beside = Path.Combine(executableDirectory, "user");
        return CanWrite(beside) ? beside : Path.Combine(applicationData, "YugiRE");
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
