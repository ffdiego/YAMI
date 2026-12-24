namespace Joey.Core;

/// <summary>
/// The decks Kaiba and Yugi bring, from their own games' <c>data.dat</c>. Those games have no stars: they look at how the player has been
/// doing against them (kaiba_pc.exe 00438230, yugi_pc.exe 00434D50), so that a player who loses meets the weaker decks, one who wins
/// the stronger ones, and the others in between. Which stars meet which of those groups is this project's choice.
/// </summary>
public static class OpponentDecks
{
    private static readonly (int To, string[] Decks)[] Kaiba =
    [
        (2, ["kaiba_j", "kaiba_jj"]),
        (5, ["kaiba_gensaku", "kaiba_equip", "kaiba_hand", "kaiba_fusion", "kaiba_deck", "kaiba_blueeyes", "kaiba_inifu", "kaiba_dragon"]),
        (7, ["kaiba_k", "kaiba_kk", "kaiba_kkk", "yk_bokori", "yk_kongo", "yk_counter"]),
        (9, ["yk_k", "yk_kk", "yk_kkk"]),
    ];

    private static readonly (int To, string[] Decks)[] Yugi =
    [
        (2, ["cpuj", "cpujj"]),
        (6, ["cpu01", "cpu02", "cpu03", "cpu04"]),
        (9, ["cpuk", "cpukk"]),
    ];

    private static (int To, string[] Decks)[] Of(string opponent) => opponent switch { "kaiba" => Kaiba, "yugi" => Yugi, _ => [] };

    /// <summary>Every deck of that opponent, by its short file name.</summary>
    public static IReadOnlyList<string> All(string opponent) => [.. Of(opponent).SelectMany(group => group.Decks)];

    /// <summary>The decks he may bring at that many stars.</summary>
    public static IReadOnlyList<string> At(string opponent, int stars) =>
        Of(opponent).FirstOrDefault(group => Math.Clamp(stars, JoeyDecks.MinimumStars, JoeyDecks.MaximumStars) <= group.To).Decks ?? [];

    /// <summary>Whose deck it is by its name; Joey's if nobody else's.</summary>
    public static string OwnerOf(string deck) => new[] { "kaiba", "yugi" }.FirstOrDefault(opponent => All(opponent).Contains(deck)) ?? "joey";

    /// <summary>The entry of <c>data.dat</c>.</summary>
    public static string Entry(string opponent, string deck) => $@"{opponent[0]}\file\{deck}.ydc";
}
