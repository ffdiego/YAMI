using System.Collections.Frozen;
using System.Globalization;
using System.Text.Json;
using Joey.Core;

namespace Joey.LookAndFeel.Enhanced.CardFaces;

/// <summary>
/// Locates the high-definition square artwork of a card: the versioned DAT resource ID →
/// passcode map (docs/cards/hd-art-passcodes.json) and the <c>cards/art/&lt;passcode&gt;.jpg</c> (or <c>.png</c>) of the
/// packs, which <c>Joey.Tools hd-art fetch</c> downloads.
/// </summary>
public class HdArtworkStore(ResourcePacks packs)
{
    /// <summary>Where the artwork is before it is packed. Same default as Joey.Tools HdArtCli.DefaultCache.</summary>
    public static string DefaultDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "YugiRE", "hd-art");

    static readonly FrozenDictionary<ushort, int> passcodes = LoadPasscodes();

    public static int? Passcode(ushort resourceId) =>
        passcodes.TryGetValue(resourceId, out int passcode) ? passcode : null;

    /// <summary>The artwork of the card, or null when unmapped or in no pack.</summary>
    public virtual PackFile? Artwork(Card card)
    {
        if (Passcode(card.Id) is not int passcode) return null;
        string path = ResourcePack.CardArt + passcode.ToString(CultureInfo.InvariantCulture);
        return packs.Find(path + ".jpg") ?? packs.Find(path + ".png");
    }

    static FrozenDictionary<ushort, int> LoadPasscodes()
    {
        using var stream = typeof(HdArtworkStore).Assembly.GetManifestResourceStream(
            "Joey.LookAndFeel.Enhanced.hd-art-passcodes.json")
            ?? throw new InvalidOperationException("The versioned HD artwork passcode map is missing.");
        using var document = JsonDocument.Parse(stream);
        return document.RootElement.GetProperty("cards").EnumerateObject().ToFrozenDictionary(
            property => ushort.Parse(property.Name, CultureInfo.InvariantCulture),
            property => property.Value.GetProperty("passcode").GetInt32());
    }
}
