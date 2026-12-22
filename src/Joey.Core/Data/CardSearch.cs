namespace Joey.Core;

/// <summary>Finds cards by name as people type it: case, hyphens and other punctuation do not matter, and the words may
/// come in any order ("eyes blue" finds Blue-Eyes White Dragon).</summary>
public static class CardSearch
{
    public static List<Card> ByName(IEnumerable<Card> cards, string query)
    {
        string[] words = Words(query);
        return [.. cards.Where(card => words.Length == 0 || Matches(card.Name, words))];
    }

    public static bool Matches(string name, string query) => Matches(name, Words(query));

    private static bool Matches(string name, string[] words)
    {
        // "eyes" and "blueeyes" both find Blue-Eyes; a joined spelling must start at a word, or "red" would find
        // Fire Dragon.
        string[] parts = Words(name);
        var joined = parts.Select((_, at) => string.Concat(parts[at..])).ToArray();
        return words.All(word => parts.Any(part => part.Contains(word)) || joined.Any(rest => rest.StartsWith(word)));
    }

    private static string[] Words(string text) =>
        new string([.. text.Replace("'", "").ToLowerInvariant().Select(c => char.IsLetterOrDigit(c) ? c : ' ')])
            .Split(' ', StringSplitOptions.RemoveEmptyEntries);
}
