using System.Globalization;
using System.Text.Json;

namespace Joey.Core;

/// <summary>
/// E24: other names and descriptions for the cards, from the packs (<see cref="ResourcePack.CardText"/>), such as a translation. Only what
/// is shown: decks, replays, the rules and online games keep the names of data.dat, so nobody has to have the same pack.
/// <code>{ "language": "pt", "cards": { "34": { "name": "Mago Negro", "description": "..." } } }</code>
/// The numbers are the resource IDs of data.dat. A card, a name or a description that is not there stays as it is.
/// </summary>
public sealed class CardTexts
{
    public static readonly CardTexts None = new([]);

    private readonly Dictionary<ushort, (string? Name, string? Description)> cards;
    private CardTexts(Dictionary<ushort, (string?, string?)> cards) => this.cards = cards;

    public int Count => cards.Count;
    public string Name(Card card) => Translated(card) ?? card.Name;
    public string Description(Card card) => cards.TryGetValue(card.Id, out var text) && text.Description is { } other ? other : card.Description;
    /// <summary>The other name of a card, if it has one.</summary>
    public string? Translated(Card card) => cards.TryGetValue(card.Id, out var text) ? text.Name : null;

    /// <summary>The first pack that has something for a card gives it.</summary>
    public static CardTexts From(IEnumerable<ResourcePack> packs)
    {
        var cards = new Dictionary<ushort, (string? Name, string? Description)>();
        foreach (var pack in packs)
        {
            if (pack.Find(ResourcePack.CardText) is not { } file) continue;
            try
            {
                foreach (var (id, text) in Parse(file.Read()))
                    cards[id] = cards.TryGetValue(id, out var above) ? (above.Name ?? text.Name, above.Description ?? text.Description) : text;
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException)
            { Console.Error.WriteLine($"[packs] {pack.Name}, {ResourcePack.CardText}: {ex.Message}"); }
        }
        return cards.Count == 0 ? None : new(cards);
    }

    /// <exception cref="InvalidDataException">It is not such a file.</exception>
    public static Dictionary<ushort, (string? Name, string? Description)> Parse(byte[] json)
    {
        try
        {
            using var document = JsonDocument.Parse(json, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
            var cards = new Dictionary<ushort, (string?, string?)>();
            foreach (var card in document.RootElement.GetProperty("cards").EnumerateObject())
            {
                string? Text(string key) => card.Value.TryGetProperty(key, out var value) && value.GetString()?.Trim() is { Length: > 0 } text ? text : null;
                if (!ushort.TryParse(card.Name, NumberStyles.None, CultureInfo.InvariantCulture, out ushort id)) throw new InvalidDataException($"\"{card.Name}\" is not the number of a card.");
                if ((Text("name"), Text("description")) is var text && text is not (null, null)) cards[id] = text;
            }
            return cards;
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException) { throw new InvalidDataException("it is not a list of card texts: " + ex.Message, ex); }
    }
}
