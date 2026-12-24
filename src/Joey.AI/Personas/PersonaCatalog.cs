namespace Joey.AI;

/// <summary>The personas this build can play: "joey", "kaiba" and "yugi". Whether their pictures and voices are at hand is the
/// presentation's matter.</summary>
public static class PersonaCatalog
{
    public static IDuelPersona? Create(string? id, Func<string, uint> reactionSample, Func<uint> bustSample) =>
        id?.Trim().ToLowerInvariant() switch
        {
            "joey" => new JoeyPersona(reactionSample, bustSample),
            "kaiba" => new KaibaPersona(reactionSample, bustSample),
            "yugi" => new YugiPersona(reactionSample, bustSample),
            _ => null
        };
}
