using System.Text.RegularExpressions;

namespace YAMI.Core;

/// <summary>
/// A deck as text, by card name: the player's deck files, and the source of a .ydc. Format:
/// <code>
/// # comment
/// [main]            ([fusion] and [side] are the other lists)
/// 3 Blue-Eyes White Dragon     ("3 Name", "3x Name" or "Name x3"; no count = 1)
/// Kuriboh 2                    (the second card of that name: the same card with another artwork)
/// #812                         (resource ID, as stored in the .ydc)
/// </code>
/// Order inside [main] is preserved; the demo duel can draw it in that order.
/// </summary>
public static class DeckSpec
{
    private static readonly string[] Sections = ["main", "fusion", "side"];

    public static (ushort[] Main, ushort[] Fusion, ushort[] Side) Parse(string text, IReadOnlyList<Card> catalog)
    {
        var lists = Sections.Select(_ => new List<ushort>()).ToArray();
        int current = 0, lineNo = 0;
        foreach (string raw in text.Split('\n'))
        {
            lineNo++;
            string line = raw.Trim();
            int hash = line.IndexOf(" # ", StringComparison.Ordinal); if (hash >= 0) line = line[..hash].Trim();
            if (line == "#" || line.StartsWith("# ", StringComparison.Ordinal)) continue; // "#812" is an ID, "# text" a comment
            if (line.Length == 0) continue;
            var header = Regex.Match(line, @"^\[(\w+)\]$");
            if (header.Success)
            {
                current = Array.IndexOf(Sections, header.Groups[1].Value.ToLowerInvariant());
                if (current < 0) throw new InvalidDataException($"Line {lineNo}: unknown section {line}");
                continue;
            }
            int count = 1; string name = line;
            // A whole line that is a name wins over a count: "7 Colored Fish".
            if (Named(line, catalog) is { } whole) { lists[current].Add(whole.Id); continue; }
            var lead = Regex.Match(name, @"^(\d+)\s*x?\s+(.+)$", RegexOptions.IgnoreCase);
            var trail = Regex.Match(name, @"^(.+?)\s+x\s*(\d+)$", RegexOptions.IgnoreCase);
            if (lead.Success) { count = int.Parse(lead.Groups[1].Value); name = lead.Groups[2].Value.Trim(); }
            else if (trail.Success) { count = int.Parse(trail.Groups[2].Value); name = trail.Groups[1].Value.Trim(); }
            for (int i = 0; i < count; i++) lists[current].Add(Find(name, catalog, lineNo).Id);
        }
        return (lists[0].ToArray(), lists[1].ToArray(), lists[2].ToArray());
    }

    /// <summary>The card of that exact name; a number after the name picks among the cards that share it.</summary>
    private static Card? Named(string name, IReadOnlyList<Card> catalog)
    {
        if (catalog.Where(c => c.Name.Equals(name, StringComparison.OrdinalIgnoreCase)).MinBy(c => c.Index) is { } first) return first;
        var numbered = Regex.Match(name, @"^(.+) (\d)$");
        if (!numbered.Success) return null;
        var same = catalog.Where(c => c.Name.Equals(numbered.Groups[1].Value, StringComparison.OrdinalIgnoreCase)).OrderBy(c => c.Index).ToArray();
        int variant = int.Parse(numbered.Groups[2].Value);
        return variant >= 2 && variant <= same.Length ? same[variant - 1] : null;
    }

    /// <summary>The card's name, numbered when it is not the first one with that name.</summary>
    public static string NameOf(Card card, IReadOnlyList<Card> catalog)
    {
        int variant = 1 + catalog.Count(c => c.Index < card.Index && c.Name.Equals(card.Name, StringComparison.OrdinalIgnoreCase));
        return variant == 1 ? card.Name : $"{card.Name} {variant}";
    }

    /// <summary>Writes a deck that <see cref="Parse"/> reads back; copies are counted where the card first appears.</summary>
    public static string Write(DeckFile deck, IReadOnlyList<Card> catalog, string? comment = null)
    {
        var text = new System.Text.StringBuilder();
        if (comment is not null) text.Append("# ").Append(comment.ReplaceLineEndings(" ")).Append("\n\n");
        for (int list = 0; list < Sections.Length; list++)
        {
            if (list > 0 && deck.Groups[list].Count == 0) continue;
            text.Append('[').Append(Sections[list]).Append("]\n");
            foreach (var copies in deck.Resolve(list, catalog).GroupBy(c => c.Id))
                text.Append(copies.Count()).Append(' ').Append(NameOf(copies.First(), catalog)).Append('\n');
            text.Append('\n');
        }
        return text.ToString().TrimEnd() + "\n";
    }

    public static DeckFile ReadDeck(string text, IReadOnlyList<Card> catalog)
    {
        var (main, fusion, side) = Parse(text, catalog);
        return DeckFile.Create(DeckFile.DefaultHeaderHex, main, fusion, side);
    }

    public static Card Find(string name, IReadOnlyList<Card> catalog, int lineNo = 0)
    {
        string where = lineNo > 0 ? $"Line {lineNo}: " : "";
        if (name.StartsWith('#') && ushort.TryParse(name[1..], out ushort id))
            return catalog.FirstOrDefault(c => c.Id == id) ?? throw new InvalidDataException($"{where}no card with resource ID {id}");
        if (Named(name, catalog) is { } exact) return exact;
        var partial = catalog.Where(c => c.Name.Contains(name, StringComparison.OrdinalIgnoreCase)).ToArray();
        if (partial.Length == 1) return partial[0];
        throw new InvalidDataException(partial.Length == 0
            ? $"{where}no card named \"{name}\""
            : $"{where}\"{name}\" is ambiguous: " + string.Join("; ", partial.Take(8).Select(c => $"{c.Name} (#{c.Id})")));
    }
}
