namespace Joey.AI;

/// <summary>The personas this build can play. Kaiba and Yugi ("kaiba", "yugi") have no reaction tables until their
/// games' DATs are available, so they get none: no bust, no voice, no invented values.</summary>
public static class PersonaCatalog
{
    public static IDuelPersona? Create(string? id, Func<string, uint> reactionSample, Func<uint> bustSample) =>
        id?.Trim().ToLowerInvariant() switch
        {
            "joey" => new JoeyPersona(reactionSample, bustSample),
            _ => null
        };
}
