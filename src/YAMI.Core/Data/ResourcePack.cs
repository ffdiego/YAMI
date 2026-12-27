using System.IO.Compression;
using System.Text.Json;

namespace YAMI.Core;

/// <summary>One file of a <see cref="ResourcePack"/>. It is read on demand, from any thread.</summary>
public sealed class PackFile(string name, long length, Func<byte[]> read)
{
    /// <summary>Its path in the pack, with <c>/</c>.</summary>
    public string Name { get; } = name;
    public long Length { get; } = length;
    public string Extension => Path.GetExtension(Name).ToLowerInvariant();

    /// <exception cref="IOException">The pack cannot be read any more.</exception>
    /// <exception cref="InvalidDataException">The pack is damaged, or the file is too large.</exception>
    public byte[] Read() => Length <= ResourcePack.FileByteLimit ? read()
        : throw new InvalidDataException($"{Name}: larger than {ResourcePack.FileByteLimit >> 20} MB.");
}

/// <summary>
/// E21: images, fonts and other data that improve the presentation, in a <c>.zip</c> read as it is, or in a folder with the same
/// contents. Never code. The first folder says what a file is for:
/// <c>cards/art/&lt;passcode&gt;.jpg</c>, <c>cards/template/</c>, <c>sprites/&lt;path in data.dat&gt;</c>, <c>sounds/&lt;name in Voice.dat&gt;</c> and
/// <c>text/cards.json</c> (<see cref="CardTexts"/>).
/// <c>pack.json</c> (<c>name</c>, <c>version</c>, <c>description</c>) is optional. A pack zipped together with its own folder works too.
/// </summary>
public sealed class ResourcePack : IDisposable
{
    public const string CardArt = "cards/art/", CardTemplate = "cards/template/", Sprites = "sprites/", CardText = "text/cards.json", Sounds = "sounds/", Manifest = "pack.json";
    public const int FileByteLimit = 64 * 1024 * 1024;
    private const int MostFiles = 100_000;
    private static readonly string[] roots = ["cards", "sprites", "sounds", "text"];

    private readonly Dictionary<string, PackFile> files;
    private readonly ZipArchive? zip;

    private ResourcePack(string id, string location, Dictionary<string, PackFile> files, ZipArchive? zip)
    {
        (Id, Name, Location, this.files, this.zip) = (id, id, location, files, zip);
        if (!files.TryGetValue(Manifest, out var manifest)) return;
        try
        {
            using var document = JsonDocument.Parse(manifest.Read());
            string? Text(string key) => document.RootElement.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.String &&
                value.GetString()?.Trim() is { Length: > 0 } text ? text : null;
            Name = Text("name") ?? id;
            Version = Text("version");
            Description = Text("description");
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException) { throw new InvalidDataException($"{Manifest} is not valid: {ex.Message}", ex); }
    }

    /// <summary>The name of its file or folder: what the options remember.</summary>
    public string Id { get; }
    public string Name { get; }
    public string? Version { get; }
    public string? Description { get; }
    public string Location { get; }
    public IReadOnlyCollection<PackFile> Files => files.Values;

    /// <param name="path">With <c>/</c> or <c>\</c>, in any case.</param>
    public PackFile? Find(string path) => files.GetValueOrDefault(Key(path));
    /// <summary>Whether it has anything the game knows how to use.</summary>
    public bool HasContents => files.Keys.Any(name => new[] { CardArt, CardTemplate, Sprites, Sounds, CardText }.Any(kind => name.StartsWith(kind, StringComparison.OrdinalIgnoreCase)));
    public int Count(string folder) => files.Keys.Count(name => name.StartsWith(folder, StringComparison.OrdinalIgnoreCase));

    /// <exception cref="InvalidDataException">It is not a zip, or its manifest is not valid.</exception>
    public static ResourcePack OpenZip(string path)
    {
        ZipArchive zip;
        try { zip = ZipFile.OpenRead(path); }
        catch (InvalidDataException ex) { throw new InvalidDataException("it is not a .zip file, or it is damaged.", ex); }
        try
        {
            if (zip.Entries.Count > MostFiles) throw new InvalidDataException($"More than {MostFiles} files.");
            var entries = zip.Entries.Where(entry => entry.Name.Length > 0).Select(entry => (Name: Key(entry.FullName), Entry: entry))
                .Where(item => !item.Name.StartsWith("__MACOSX/", StringComparison.Ordinal)).ToList();
            string wrapper = Wrapper([.. entries.Select(item => item.Name)]);
            var files = new Dictionary<string, PackFile>(StringComparer.OrdinalIgnoreCase);
            foreach (var (full, entry) in entries)
            {
                if (!full.StartsWith(wrapper, StringComparison.OrdinalIgnoreCase)) continue;
                string name = full[wrapper.Length..];
                files.TryAdd(name, new(name, entry.Length, () => Read(zip, entry)));
            }
            return new(Path.GetFileNameWithoutExtension(path), path, files, zip);
        }
        catch { zip.Dispose(); throw; }
    }

    /// <param name="mount">Where the folder's contents go in the pack: <c>""</c> for a pack in a folder, or <see cref="CardArt"/> and the
    /// like for a folder that holds only that.</param>
    public static ResourcePack OpenFolder(string directory, string mount = "", string? id = null)
    {
        directory = Path.GetFullPath(directory);
        var files = new Dictionary<string, PackFile>(StringComparer.OrdinalIgnoreCase);
        if (Directory.Exists(directory))
            foreach (var file in new DirectoryInfo(directory).EnumerateFiles("*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true }))
            {
                string name = mount + Key(Path.GetRelativePath(directory, file.FullName)), path = file.FullName;
                files.TryAdd(name, new(name, file.Length, () => File.ReadAllBytes(path)));
            }
        return new(id ?? Path.GetFileName(directory), directory, files, null);
    }

    private static string Key(string path) => path.Replace('\\', '/').TrimStart('/');

    /// <summary>The folder everything is in, when a whole folder was zipped.</summary>
    private static string Wrapper(string[] names)
    {
        if (names.Where(name => name.EndsWith("/" + Manifest, StringComparison.OrdinalIgnoreCase) && name.Count(c => c == '/') == 1).ToArray() is [var inside] &&
            !names.Contains(Manifest, StringComparer.OrdinalIgnoreCase)) return inside[..^Manifest.Length];
        if (names.Length == 0 || names.Any(name => !name.Contains('/'))) return "";
        string top = names[0][..(names[0].IndexOf('/') + 1)];
        return !roots.Contains(top[..^1], StringComparer.OrdinalIgnoreCase) && names.All(name => name.StartsWith(top, StringComparison.OrdinalIgnoreCase)) ? top : "";
    }

    /// <summary>A zip is one stream: its files are read one at a time, whoever asks.</summary>
    private static byte[] Read(ZipArchive zip, ZipArchiveEntry entry)
    {
        lock (zip)
        {
            using var stream = entry.Open();
            var bytes = new byte[entry.Length];
            stream.ReadExactly(bytes);
            return bytes;
        }
    }

    public void Dispose()
    {
        if (zip is null) return;
        lock (zip) zip.Dispose();
    }
}
