using YAMI.Core;

/// <summary>The player's folder: beside the executable, or application data when that place cannot be written.</summary>
static class UserDirectoryChecks
{
    public static void Run(Action<bool, string> check)
    {
        string root = Path.Combine(Path.GetTempPath(), "yugire-user-" + Guid.NewGuid().ToString("N"));
        string open = Path.Combine(root, "open"), blocked = Path.Combine(root, "blocked"), data = Path.Combine(root, "data");
        try
        {
            Directory.CreateDirectory(open);
            Directory.CreateDirectory(blocked);
            File.WriteAllText(Path.Combine(blocked, "user"), ""); // a file in the folder's place: it cannot be created
            string beside = Path.Combine(open, "user");
            check(UserDirectory.Resolve(open, data) == beside && !Directory.EnumerateFileSystemEntries(beside).Any(),
                "The user folder sits beside the executable and the write probe leaves nothing behind");
            check(UserDirectory.Resolve(blocked, data) == data,
                "Without write access beside the executable, the user folder goes to application data");
            UserDirectory.Prepare(Path.Combine(blocked, "user", "packs"), Path.Combine(open, "user", "packs"));
            check(Directory.Exists(Path.Combine(open, "user", "packs")), "The folders for the player's files are made, and one that cannot be does not stop the others");
        }
        finally { Directory.Delete(root, true); }
    }
}
