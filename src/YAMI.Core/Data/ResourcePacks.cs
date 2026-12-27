namespace YAMI.Core;

/// <summary>What the player chose for a pack; the first of the list wins over the ones below it.</summary>
public sealed record PackChoice(string Id, bool On);

/// <summary>The packs in use, the first with a file being the one that gives it.</summary>
public sealed class ResourcePacks(IEnumerable<ResourcePack> packs) : IDisposable
{
    private readonly ResourcePack[] packs = [.. packs];

    public IReadOnlyList<ResourcePack> InUse => packs;

    public PackFile? Find(string path)
    {
        foreach (var pack in packs)
            if (pack.Find(path) is { } file) return file;
        return null;
    }

    private static readonly string[] soundTypes = [".wav", ".ogg", ".mp3"];

    /// <summary>E25: what plays instead of a sound of Voice.dat, by its file name alone and in any of the formats.</summary>
    public PackFile? Sound(string path)
    {
        string name = ResourcePack.Sounds + Path.GetFileNameWithoutExtension(path.Replace('\\', '/'));
        foreach (var pack in packs)
            foreach (string type in soundTypes)
                if (pack.Find(name + type) is { } file) return file;
        return null;
    }

    /// <summary>The files under a folder, each from the pack that wins it, by their name from that folder on.</summary>
    public Dictionary<string, PackFile> Under(string folder)
    {
        var found = new Dictionary<string, PackFile>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in packs.SelectMany(pack => pack.Files))
            if (file.Name.StartsWith(folder, StringComparison.OrdinalIgnoreCase)) found.TryAdd(file.Name[folder.Length..], file);
        return found;
    }

    public void Dispose()
    {
        foreach (var pack in packs) pack.Dispose();
    }
}

/// <summary>A pack found on the disk; one that cannot be opened says why.</summary>
public sealed record InstalledPack(string Id, string Location, ResourcePack? Pack, string? Problem);

/// <summary>Finds the packs: every <c>.zip</c>, and every folder with a <c>pack.json</c>, of the packs folders.</summary>
public static class PackLibrary
{
    /// <summary>Shared by every copy of the game, where the downloads of YAMI.Tools go too.</summary>
    public static string SharedDirectory => AppFolder.Shared("packs");

    /// <summary>The same in the application data folder, the first one many people look for.</summary>
    public static string RoamingDirectory => Path.Combine(AppFolder.Roaming, "packs");

    /// <summary>Takes the packs left in a folder (beside the executable, where who has just unzipped the game drops them) to where they belong. A
    /// <c>.zip</c> that is not a pack, such as the game's own, stays. One with the name of a pack already there takes its place.</summary>
    /// <returns>The names of the files moved.</returns>
    public static List<string> TakeIn(string from, string packs)
    {
        var moved = new List<string>();
        if (!Directory.Exists(from) || Path.GetFullPath(from) == Path.GetFullPath(packs)) return moved;
        foreach (string file in Directory.GetFiles(from, "*.zip"))
        {
            try
            {
                using (var pack = ResourcePack.OpenZip(file))
                    if (!pack.HasContents) continue;
                Directory.CreateDirectory(packs);
                File.Move(file, Path.Combine(packs, Path.GetFileName(file)), overwrite: true);
                moved.Add(Path.GetFileName(file));
            }
            catch (InvalidDataException) { } // some other .zip
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException) { Console.Error.WriteLine($"[packs] cannot take {file} in: {ex.Message}"); }
        }
        return moved;
    }

    /// <param name="directories">The first wins when two have a pack of the same name.</param>
    public static List<InstalledPack> Discover(params string[] directories)
    {
        var found = new List<InstalledPack>();
        foreach (string directory in directories.Select(Path.GetFullPath).Distinct())
        {
            if (!Directory.Exists(directory)) continue;
            IEnumerable<string> places;
            try
            {
                places = [.. Directory.EnumerateFiles(directory, "*.zip").Concat(Directory.EnumerateDirectories(directory)
                    .Where(folder => File.Exists(Path.Combine(folder, ResourcePack.Manifest)))).Order(StringComparer.OrdinalIgnoreCase)];
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            { Console.Error.WriteLine($"[packs] cannot read {directory}: {ex.Message}"); continue; }
            foreach (string place in places)
            {
                bool folder = Directory.Exists(place);
                string id = folder ? Path.GetFileName(place) : Path.GetFileNameWithoutExtension(place);
                if (found.Any(pack => pack.Id.Equals(id, StringComparison.OrdinalIgnoreCase))) continue;
                try { found.Add(new(id, place, folder ? ResourcePack.OpenFolder(place) : ResourcePack.OpenZip(place), null)); }
                catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or NotSupportedException)
                {
                    Console.Error.WriteLine($"[packs] {place}: {ex.Message}");
                    found.Add(new(id, place, null, ex.Message));
                }
            }
        }
        return found;
    }

    /// <summary>The player's order and choices for what is installed. A pack never seen before comes first, on: it was just put there.
    /// The choice for a pack that is gone is forgotten.</summary>
    public static List<PackChoice> Arrange(IReadOnlyList<InstalledPack> installed, IReadOnlyList<PackChoice>? chosen)
    {
        chosen ??= [];
        bool Same(string a, string b) => a.Equals(b, StringComparison.OrdinalIgnoreCase);
        return [.. installed.Where(pack => !chosen.Any(choice => Same(choice.Id, pack.Id))).Select(pack => new PackChoice(pack.Id, true)),
            .. chosen.Where(choice => installed.Any(pack => Same(pack.Id, choice.Id))).DistinctBy(choice => choice.Id, StringComparer.OrdinalIgnoreCase)];
    }

    /// <summary>The packs that are on, in order.</summary>
    public static IEnumerable<ResourcePack> On(IReadOnlyList<InstalledPack> installed, IEnumerable<PackChoice> arranged) => arranged.Where(choice => choice.On)
        .Select(choice => installed.First(pack => pack.Id.Equals(choice.Id, StringComparison.OrdinalIgnoreCase)).Pack).OfType<ResourcePack>();
}
