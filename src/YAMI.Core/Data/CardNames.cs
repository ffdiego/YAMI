namespace YAMI.Core;

/// <summary>Names of cards as names of players.</summary>
public static class CardNames
{
    /// <summary>The name of some monster, in one word: "Bubonic Vermin" is BubonicVermin.</summary>
    /// <returns>Null when no name fits.</returns>
    public static string? Lend(IEnumerable<Card> cards, Random random, int longest)
    {
        string[] names = [.. cards.Where(card => card.IsMonster).Select(card => InOneWord(card.Name)).Where(name => name.Length > 0 && name.Length <= longest)];
        return names.Length > 0 ? names[random.Next(names.Length)] : null;
    }

    public static string InOneWord(string name)
    {
        var word = new System.Text.StringBuilder();
        bool starts = true;
        foreach (char c in name)
        {
            if (char.IsAsciiLetterOrDigit(c)) { word.Append(starts ? char.ToUpperInvariant(c) : c); starts = false; }
            else if (c is not '\'') starts = true; // "Gaia's" is one word
        }
        return word.ToString();
    }
}
