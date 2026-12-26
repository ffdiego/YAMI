using YAMI.Cards;

namespace YAMI.Core;

/// <summary>What a Deck must respect to be played: the original's sizes and copy limits.</summary>
public static class DeckRules
{
    public const int MinimumMain = 40, MaximumMain = 80, MaximumFusion = 15, MaximumSide = 15;

    /// <summary>Copies allowed over the Deck, the Fusion Deck and the Side Deck together.</summary>
    public static int CopiesAllowed(Card card) => CardLimits.For(card.Id);

    /// <summary>What is wrong with a Deck, in words for the player; empty when it can be played.</summary>
    public static IReadOnlyList<string> Problems(IReadOnlyList<Card> main, IReadOnlyList<Card> fusion, IReadOnlyList<Card> side)
    {
        var problems = new List<string>();
        if (main.Count is < MinimumMain or > MaximumMain)
            problems.Add($"The Deck has {main.Count} cards; it must have between {MinimumMain} and {MaximumMain}.");
        if (fusion.Count > MaximumFusion) problems.Add($"The Fusion Deck has {fusion.Count} cards; it can have {MaximumFusion}.");
        if (side.Count > MaximumSide) problems.Add($"The Side Deck has {side.Count} cards; it can have {MaximumSide}.");
        // Two artworks of a card are the same card: they share its limit.
        foreach (var copies in main.Concat(fusion).Concat(side).GroupBy(card => card.Name, StringComparer.OrdinalIgnoreCase))
            if (copies.Min(CopiesAllowed) is var allowed && copies.Count() > allowed)
                problems.Add($"{copies.Count()} copies of {copies.Key}; {allowed} allowed.");
        return problems;
    }

    public static IReadOnlyList<string> Problems(DeckFile deck, IReadOnlyList<Card> catalog) =>
        Problems(deck.Resolve(0, catalog), deck.Resolve(DeckFile.FusionGroup, catalog), deck.Resolve(DeckFile.SideGroup, catalog));
}
