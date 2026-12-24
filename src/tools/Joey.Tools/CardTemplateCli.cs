using System.Buffers.Binary;
using System.IO.Compression;

namespace Joey.Tools;

/// <summary>
/// Offline preparation for the Enhanced look and feel's printed-card template: the frames, Attribute
/// badges, level star, Spell/Trap icons, ATK/DEF rule and fonts that ygoprodeck-style card makers use,
/// taken from the MIT-licensed kooriookami/yugioh-card renderer at a pinned commit. Like hd-art, the
/// files go to a local cache that is never versioned (the designs belong to their owners). Fonts are
/// published as WOFF; raylib reads only TrueType/OpenType, so <see cref="WoffToSfnt"/> unwraps them.
/// </summary>
public static class CardTemplateCli
{
    /// <summary>The last commit that still ships WOFF 1.0 fonts (2025-07-12), after the ygo-en-race fix.</summary>
    public const string Commit = "085245a3b07dfe939b8bd4107a88896378587024";
    public const string Base = "https://raw.githubusercontent.com/kooriookami/yugioh-card/" + Commit +
        "/src/assets/yugioh-card/yugioh/";

    /// <summary>Same list as Joey.LookAndFeel.Enhanced.CardFaces.CardTemplate.Images.</summary>
    public static readonly string[] Images =
    [
        "card-normal.png", "card-effect.png", "card-fusion.png", "card-ritual.png", "card-token.png",
        "card-spell.png", "card-trap.png", "card-mask.png", "level.png", "atk-def.svg",
        "icon-counter.png", "icon-field.png", "icon-equip.png", "icon-continuous.png", "icon-quick-play.png",
        "icon-ritual.png",
        "attribute-light-en.png", "attribute-dark-en.png", "attribute-water-en.png", "attribute-fire-en.png",
        "attribute-earth-en.png", "attribute-wind-en.png", "attribute-spell-en.png", "attribute-trap-en.png",
    ];

    /// <summary>The Western card back, scanned by Yugipedia (927x1353; the game's has 200x290). Same name as CardTemplate.Back.</summary>
    public const string Back = "card-back.png", BackSource = "https://img.yugipedia.com/e/e5/Back-EN.png";

    /// <summary>Same list as CardTemplate.Fonts; each is stored as <c>name.otf</c> or <c>name.ttf</c> by its flavour.</summary>
    public static readonly string[] Fonts = ["ygo-en-name", "ygo-en", "ygo-en-italic", "ygo-en-race", "ygo-atk-def"];

    public const string Usage = """
          card-template fetch [--cache DIR]

        card-template fetch downloads the printed-card frames, icons and fonts (kooriookami/yugioh-card,
        pinned commit) and the back of a card (Yugipedia) into the Enhanced look and feel's cache (default <LocalApplicationData>/YugiRE/card-template),
        skipping files already present; WOFF fonts are unwrapped to OpenType/TrueType for raylib.
        Without a complete cache the HD card faces keep their procedural frame.
        """;

    /// <summary>Same default as Joey.LookAndFeel.Enhanced.CardFaces.CardTemplate.DefaultDirectory.</summary>
    public static string DefaultCache => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "YugiRE", "card-template");

    public static int Run(string[] args, TextWriter output, TextWriter error)
    {
        if (args is not ["fetch", ..])
            throw new ArgumentException("Expected card-template fetch [--cache DIR].");
        int index = Array.IndexOf(args, "--cache");
        string cache = index >= 0 && index + 1 < args.Length ? args[index + 1] : DefaultCache;
        return Fetch(cache, output, error);
    }

    static int Fetch(string cache, TextWriter output, TextWriter error)
    {
        Directory.CreateDirectory(cache);
        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("YugiRE-card-template/1.0");
        int fetched = 0, present = 0, failed = 0;
        foreach (string image in Images.Append(Back))
        {
            string path = Path.Combine(cache, image);
            if (File.Exists(path)) { present++; continue; }
            if (Download(client, image == Back ? BackSource : Base + "image/" + image, error) is byte[] bytes)
            {
                File.WriteAllBytes(path, bytes);
                fetched++;
            }
            else failed++;
        }
        foreach (string font in Fonts)
        {
            if (File.Exists(Path.Combine(cache, font + ".otf")) || File.Exists(Path.Combine(cache, font + ".ttf")))
            {
                present++;
                continue;
            }
            if (Download(client, Base + "font/" + font + ".woff", error) is not byte[] woff) { failed++; continue; }
            try
            {
                byte[] sfnt = WoffToSfnt(woff);
                string extension = sfnt.AsSpan(0, 4).SequenceEqual("OTTO"u8) ? ".otf" : ".ttf";
                File.WriteAllBytes(Path.Combine(cache, font + extension), sfnt);
                fetched++;
            }
            catch (InvalidDataException ex)
            {
                error.WriteLine($"[card-template] {font}.woff: {ex.Message}");
                failed++;
            }
        }
        output.WriteLine($"[card-template] {fetched} fetched, {present} already present, {failed} failed -> " +
            Path.GetFullPath(cache));
        return failed == 0 ? 0 : 1;
    }

    static byte[]? Download(HttpClient client, string url, TextWriter error)
    {
        try
        {
            using var response = client.GetAsync(url).GetAwaiter().GetResult();
            if (response.IsSuccessStatusCode) return response.Content.ReadAsByteArrayAsync().GetAwaiter().GetResult();
            error.WriteLine($"[card-template] {url}: HTTP {(int)response.StatusCode}");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            error.WriteLine($"[card-template] {url}: {ex.Message}");
        }
        return null;
    }

    /// <summary>
    /// WOFF 1.0 → sfnt: zlib-inflates each table (stored when compLength == origLength), then rebuilds the
    /// offset table and the 4-byte aligned table directory. Checksums are carried over from the WOFF directory.
    /// </summary>
    public static byte[] WoffToSfnt(ReadOnlySpan<byte> woff)
    {
        if (woff.Length < 44 || !woff[..4].SequenceEqual("wOFF"u8))
            throw new InvalidDataException("Not a WOFF 1.0 font.");
        uint flavor = BinaryPrimitives.ReadUInt32BigEndian(woff[4..]);
        int numTables = BinaryPrimitives.ReadUInt16BigEndian(woff[12..]);
        if (numTables == 0 || 44 + numTables * 20 > woff.Length) throw new InvalidDataException("Bad WOFF table count.");
        var tables = new List<(uint Tag, uint Checksum, byte[] Data)>(numTables);
        for (int i = 0; i < numTables; i++)
        {
            var entry = woff.Slice(44 + i * 20, 20);
            uint tag = BinaryPrimitives.ReadUInt32BigEndian(entry);
            int offset = checked((int)BinaryPrimitives.ReadUInt32BigEndian(entry[4..]));
            int compressed = checked((int)BinaryPrimitives.ReadUInt32BigEndian(entry[8..]));
            int original = checked((int)BinaryPrimitives.ReadUInt32BigEndian(entry[12..]));
            uint checksum = BinaryPrimitives.ReadUInt32BigEndian(entry[16..]);
            if (offset < 0 || compressed < 0 || offset + compressed > woff.Length || compressed > original)
                throw new InvalidDataException("Bad WOFF table entry.");
            byte[] data;
            if (compressed == original) data = woff.Slice(offset, compressed).ToArray();
            else
            {
                data = new byte[original];
                using var zlib = new ZLibStream(new MemoryStream(woff.Slice(offset, compressed).ToArray()),
                    CompressionMode.Decompress);
                zlib.ReadExactly(data);
            }
            tables.Add((tag, checksum, data));
        }
        tables.Sort((a, b) => a.Tag.CompareTo(b.Tag));
        int pow = 1, log = 0;
        while (pow * 2 <= numTables) { pow *= 2; log++; }
        int headerSize = 12 + numTables * 16;
        int size = headerSize + tables.Sum(t => (t.Data.Length + 3) & ~3);
        var sfnt = new byte[size];
        var span = sfnt.AsSpan();
        BinaryPrimitives.WriteUInt32BigEndian(span, flavor);
        BinaryPrimitives.WriteUInt16BigEndian(span[4..], (ushort)numTables);
        BinaryPrimitives.WriteUInt16BigEndian(span[6..], (ushort)(pow * 16));
        BinaryPrimitives.WriteUInt16BigEndian(span[8..], (ushort)log);
        BinaryPrimitives.WriteUInt16BigEndian(span[10..], (ushort)(numTables * 16 - pow * 16));
        int at = headerSize;
        for (int i = 0; i < tables.Count; i++)
        {
            var (tag, checksum, data) = tables[i];
            var record = span.Slice(12 + i * 16, 16);
            BinaryPrimitives.WriteUInt32BigEndian(record, tag);
            BinaryPrimitives.WriteUInt32BigEndian(record[4..], checksum);
            BinaryPrimitives.WriteUInt32BigEndian(record[8..], (uint)at);
            BinaryPrimitives.WriteUInt32BigEndian(record[12..], (uint)data.Length);
            data.CopyTo(span[at..]);
            at += (data.Length + 3) & ~3;
        }
        return sfnt;
    }
}
