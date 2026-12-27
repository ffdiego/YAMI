using System.IO.Compression;
using System.Text;
using System.Text.Json;
using YAMI.Core;

namespace YAMI.Tools;

/// <summary>E21: makes and describes the packs of the Enhanced look and feel (<see cref="ResourcePack"/>).</summary>
public static class PackCli
{
    public const string Usage = """
          pack cards [--art DIR] [--template DIR] [--output FILE.zip] [--force]
          pack create <FILE.zip> --name NAME [--version V] [--description TEXT]
                      [--art DIR] [--template DIR] [--sprites DIR] [--sounds DIR] [--force]
          pack show <FILE.zip | DIR>

        pack cards puts what hd-art fetch and card-template fetch downloaded into highrescards.zip, in the shared
        packs folder (<LocalApplicationData>/YAMI/packs), where YAMI.App finds it. The downloads are left alone.
        pack create makes any other pack: --sprites is a folder laid out as data.dat, such as the output of tools/upscale.
        """;

    // Already compressed: a second time would only cost time when the game reads them.
    private static readonly string[] stored = [".jpg", ".jpeg", ".png", ".webp", ".ogg", ".mp3"];

    public static int Run(string[] args, TextWriter output, TextWriter error)
    {
        switch (args)
        {
            case ["cards", ..]:
            {
                var options = Parse(args[1..], "--art", "--template", "--output", "--force");
                return Create(options.GetValueOrDefault("--output") ?? Path.Combine(PackLibrary.SharedDirectory, "highrescards.zip"),
                    ("High resolution cards", "1.0", "Card pictures in high definition, with printed frames and fonts."),
                    [(options.GetValueOrDefault("--art") ?? HdArtCli.DefaultCache, ResourcePack.CardArt),
                     (options.GetValueOrDefault("--template") ?? CardTemplateCli.DefaultCache, ResourcePack.CardTemplate)], options.ContainsKey("--force"), output);
            }
            case ["text", ..]: return CardTextCli.Run(Parse(args[1..], "--language", "--database", "--map", "--output", "--force"), output);
            case ["create", var file, ..] when !file.StartsWith("--", StringComparison.Ordinal):
            {
                var options = Parse(args[2..], "--name", "--version", "--description", "--art", "--template", "--sprites", "--sounds", "--force");
                string name = options.GetValueOrDefault("--name") ?? throw new ArgumentException("pack create needs --name.");
                var folders = new[] { ("--art", ResourcePack.CardArt), ("--template", ResourcePack.CardTemplate), ("--sprites", ResourcePack.Sprites), ("--sounds", ResourcePack.Sounds) }
                    .Where(kind => options.ContainsKey(kind.Item1)).Select(kind => (options[kind.Item1], kind.Item2)).ToArray();
                if (folders.Length == 0) throw new ArgumentException("pack create needs at least one of --art, --template, --sprites and --sounds.");
                return Create(file, (name, options.GetValueOrDefault("--version"), options.GetValueOrDefault("--description")), folders, options.ContainsKey("--force"), output);
            }
            case ["show", var place]:
            {
                using var pack = Directory.Exists(place) ? ResourcePack.OpenFolder(place) : ResourcePack.OpenZip(place);
                output.WriteLine($"{pack.Name}{(pack.Version is { } version ? " " + version : "")}  ({pack.Id})");
                if (pack.Description is { } description) output.WriteLine(description);
                foreach (var (folder, files) in pack.Files.GroupBy(file => file.Name.Contains('/') ? file.Name[..file.Name.LastIndexOf('/')] : "").OrderBy(group => group.Key, StringComparer.OrdinalIgnoreCase)
                             .Select(group => (group.Key, group.ToArray())))
                    output.WriteLine($"{files.Length,6} files {files.Sum(file => file.Length) / 1048576.0,8:0.0} MB  {(folder.Length == 0 ? "." : folder)}");
                return 0;
            }
            default: throw new ArgumentException("Expected pack cards, pack text, pack create <FILE.zip> or pack show <FILE.zip>.");
        }
    }

    internal static int Create(string path, (string Name, string? Version, string? Description) about, (string Directory, string Mount)[] folders, bool force, TextWriter output)
    {
        path = Path.GetFullPath(path);
        if (!path.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) throw new ArgumentException("A pack is a .zip file.");
        if (File.Exists(path) && !force) throw new IOException($"{path} exists; --force replaces it.");
        var files = new List<(string Name, FileInfo File)>();
        foreach (var (directory, mount) in folders)
        {
            if (!Directory.Exists(directory)) throw new DirectoryNotFoundException($"Not found: {directory}");
            var found = new DirectoryInfo(directory).EnumerateFiles("*", SearchOption.AllDirectories)
                .Where(file => !file.Name.StartsWith('.') && file.Extension is not ".part").ToArray();
            if (found.Length == 0) throw new InvalidDataException($"Nothing in {directory}");
            files.AddRange(found.Select(file => (mount + Path.GetRelativePath(directory, file.FullName).Replace('\\', '/'), file)));
        }
        if (files.FirstOrDefault(item => item.File.Length > ResourcePack.FileByteLimit) is { File: { } large }) throw new InvalidDataException($"{large.FullName} is too large for a pack.");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string partial = path + ".part";
        try
        {
            using (var zip = new ZipArchive(new FileStream(partial, FileMode.Create, FileAccess.Write), ZipArchiveMode.Create, leaveOpen: false, Encoding.UTF8))
            {
                using (var manifest = zip.CreateEntry(ResourcePack.Manifest).Open())
                using (var json = new Utf8JsonWriter(manifest, new JsonWriterOptions { Indented = true }))
                {
                    json.WriteStartObject();
                    json.WriteString("name", about.Name);
                    if (about.Version is { } version) json.WriteString("version", version);
                    if (about.Description is { } description) json.WriteString("description", description);
                    json.WriteEndObject();
                }
                foreach (var (name, file) in files.OrderBy(item => item.Name, StringComparer.Ordinal))
                    zip.CreateEntryFromFile(file.FullName, name, stored.Contains(file.Extension.ToLowerInvariant()) ? CompressionLevel.NoCompression : CompressionLevel.Optimal);
            }
            File.Move(partial, path, overwrite: force);
        }
        finally { File.Delete(partial); }
        output.WriteLine($"{files.Count} files, {new FileInfo(path).Length / 1048576.0:0.0} MB -> {path}");
        return 0;
    }

    private static Dictionary<string, string> Parse(string[] args, params string[] known)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        for (int i = 0; i < args.Length; i++)
        {
            string flag = args[i];
            if (!known.Contains(flag)) throw new ArgumentException($"Unknown option: {flag}");
            string value = "";
            if (flag != "--force" && (++i >= args.Length || (value = args[i]).StartsWith("--", StringComparison.Ordinal))) throw new ArgumentException($"Missing value for {flag}");
            if (!values.TryAdd(flag, value)) throw new ArgumentException($"Repeated option: {flag}");
        }
        return values;
    }
}
