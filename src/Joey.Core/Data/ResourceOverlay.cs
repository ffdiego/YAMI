namespace Joey.Core;

/// <summary>
/// Files of the packs' <c>sprites/</c> that take precedence over DAT entries of the same path (case-insensitive,
/// <c>\</c> or <c>/</c>): <c>j\duel\field\fie_normal.bmp</c> is replaced by
/// <c>sprites/j/duel/field/fie_normal.bmp</c>. A file holds the entry's decoded bytes,
/// exactly as <c>Joey.Tools dat extract</c> writes them, so every native pixel preparation still
/// applies. Only names accepted by the filter are replaced; paths absent from the DAT are ignored.
/// </summary>
public sealed class ResourceOverlay(ResourcePacks packs, Func<string, bool> filter)
{
    readonly Dictionary<string, PackFile> files = packs.Under(ResourcePack.Sprites);

    static string Key(string path) => path.Replace('\\', '/');

    /// <summary>While true, <see cref="Archive.Read(string)"/> returns the DAT bytes (to compare with the originals).</summary>
    public bool Paused { get; set; }

    /// <summary>The file that replaces the DAT entry <paramref name="name"/>, if any.</summary>
    public PackFile? Find(string name, bool ignorePause = false) =>
        (ignorePause || !Paused) && filter(name) ? files.GetValueOrDefault(Key(name)) : null;

    /// <summary>
    /// An upscaled PNG for the BMP entry <paramref name="name"/> (same path, <c>.png</c>), if any. The presentation
    /// decides how it is drawn; <see cref="Archive.Read(string)"/> never returns it.
    /// </summary>
    public PackFile? FindHighResolution(string name, bool ignorePause = false) =>
        (ignorePause || !Paused) && name.EndsWith(".bmp", StringComparison.OrdinalIgnoreCase) && filter(name)
            ? files.GetValueOrDefault(Key(Path.ChangeExtension(name, ".png"))) : null;

    /// <summary>Whether the packs have a replacement or an upscaled PNG for <paramref name="name"/>, paused or not.</summary>
    public bool Replaces(string name) =>
        Find(name, ignorePause: true) is not null || FindHighResolution(name, ignorePause: true) is not null;

    /// <summary>The DAT entries this overlay replaces.</summary>
    public IEnumerable<string> Replaced(Archive archive) =>
        archive.Entries.Select(entry => entry.Name).Where(name => Find(name, ignorePause: true) is not null);
}
