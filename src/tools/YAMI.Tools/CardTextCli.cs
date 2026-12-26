using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using YAMI.Core;

namespace YAMI.Tools;

/// <summary>E24: a pack with the names and descriptions of the cards in another language, from the public API of ygoprodeck.</summary>
public static class CardTextCli
{
    public const string Api = "https://db.ygoprodeck.com/api/v7/cardinfo.php?language=";
    private static readonly Dictionary<string, string> languages = new() { ["pt"] = "Português", ["fr"] = "Français", ["de"] = "Deutsch", ["it"] = "Italiano" };

    public const string Usage = """
          pack text [--language pt|fr|de|it] [--database FILE] [--map FILE] [--output FILE.zip] [--force]

        pack text makes cards-<language>.zip (pt by default), in the shared packs folder: the card names and descriptions in that
        language, from one download of ygoprodeck's cardinfo.php. --database uses a copy of that download instead. Cards without a
        translation keep the game's own text.
        """;

    public static int Run(Dictionary<string, string> options, TextWriter output)
    {
        string language = options.GetValueOrDefault("--language") ?? "pt";
        if (!languages.TryGetValue(language, out string? called)) throw new ArgumentException($"--language is one of {string.Join(", ", languages.Keys)}.");
        string target = options.GetValueOrDefault("--output") ?? Path.Combine(PackLibrary.SharedDirectory, $"cards-{language}.zip");
        if (File.Exists(target) && !options.ContainsKey("--force")) throw new IOException($"{Path.GetFullPath(target)} exists; --force replaces it.");
        byte[] database = options.GetValueOrDefault("--database") is { } copy ? File.ReadAllBytes(copy) : Download(Api + language, output);
        var (json, translated, missing) = Convert(language, database, File.ReadAllBytes(options.GetValueOrDefault("--map") ?? HdArtCli.DefaultMap));

        string folder = Directory.CreateTempSubdirectory("card-text-").FullName;
        try
        {
            File.WriteAllText(Path.Combine(folder, "cards.json"), json, new UTF8Encoding(false));
            PackCli.Create(target, ($"Card texts: {called}", "1.0", "Card names and descriptions."), [(folder, ResourcePack.CardText[..^"cards.json".Length])], options.ContainsKey("--force"), output);
        }
        finally { Directory.Delete(folder, recursive: true); }
        output.WriteLine($"{translated} cards in {called}; {missing.Count} without a translation stay in English{(missing.Count == 0 ? "." : ":")}");
        if (missing.Count > 0) output.WriteLine("  " + string.Join(", ", missing));
        return 0;
    }

    /// <param name="database">What cardinfo.php answers.</param>
    /// <param name="map">The passcodes of the cards of data.dat (hd-art map).</param>
    public static (string Json, int Translated, IReadOnlyList<string> Missing) Convert(string language, byte[] database, byte[] map)
    {
        var byPasscode = new Dictionary<int, JsonNode>();
        var alternates = new Dictionary<int, JsonNode>();
        foreach (var card in JsonNode.Parse(database)?["data"]?.AsArray() ?? throw new InvalidDataException("The database has no \"data\"."))
        {
            byPasscode[card!["id"]!.GetValue<int>()] = card;
            foreach (var image in card["card_images"]?.AsArray() ?? []) alternates.TryAdd(image!["id"]!.GetValue<int>(), card);
        }
        var cards = new JsonObject();
        var missing = new List<string>();
        foreach (var (id, card) in JsonNode.Parse(map)!["cards"]!.AsObject())
        {
            int[] passcodes = [card!["passcode"]!.GetValue<int>(), .. (card["images"]?.AsArray() ?? []).Select(image => image!.GetValue<int>())];
            var found = passcodes.Select(code => byPasscode.GetValueOrDefault(code) ?? alternates.GetValueOrDefault(code)).FirstOrDefault(entry => entry is not null);
            string name = Clean(found?["name"]?.GetValue<string>()), description = Clean(found?["desc"]?.GetValue<string>());
            if (name.Length == 0 || description.Length == 0) { missing.Add(card["name"]!.GetValue<string>()); continue; }
            cards[id] = new JsonObject { ["name"] = name, ["description"] = description };
        }
        var file = new JsonObject { ["language"] = language, ["cards"] = cards };
        return (file.ToJsonString(new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }), cards.Count, missing);
    }

    /// <summary>A line of its own, in parentheses, about a name in quotes: "(This card is always treated as an "Archfiend" card.)"</summary>
    private static readonly Regex archetypeNote = new("""^\([^()\n]*"[^"\n]+"[^()\n]*\)[ ]*$""", RegexOptions.Multiline | RegexOptions.CultureInvariant);

    /// <summary>With the letters the game's fonts have, and without what later rules say about archetypes: this game has none.</summary>
    private static string Clean(string? text)
    {
        if (text is null) return "";
        text = text.Replace("\r", "");
        // A card that is nothing but such a note keeps it: Cyber Harpie's name counts as Harpie Lady here too.
        if (archetypeNote.Replace(text, "") is var plain && !string.IsNullOrWhiteSpace(plain)) text = plain;
        var clean = new StringBuilder(text.Length);
        foreach (char c in text)
            clean.Append(c switch { '●' or '・' => "•", '★' or '☆' => "*", '＜' => "<", '＞' => ">", '／' => "/", ' ' => " ", _ => c.ToString() });
        return clean.ToString().Trim();
    }

    private static byte[] Download(string address, TextWriter output)
    {
        output.WriteLine("Downloading " + address);
        using var client = new HttpClient { Timeout = TimeSpan.FromMinutes(3) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("card-text/1.0");
        try { return client.GetByteArrayAsync(address).GetAwaiter().GetResult(); }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException) { throw new IOException("Not downloaded: " + ex.Message, ex); }
    }
}
