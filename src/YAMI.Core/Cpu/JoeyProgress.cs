using System.Text.Json;

namespace YAMI.Core;

/// <summary>The player's record against Joey (maintainer's rule, 21/12/2026): a win gives a star, a loss takes one, and
/// the stars choose Joey's decks. Simpler than the original's streaks (<see cref="CpuDifficultyProgression"/>).</summary>
public sealed record JoeyProgress(int Stars = JoeyDecks.MinimumStars, int Wins = 0, int Losses = 0, int Draws = 0)
{
    /// <param name="won">Null for a draw, which leaves the stars alone.</param>
    public JoeyProgress After(bool? won) => won switch
    {
        true => this with { Stars = Math.Min(JoeyDecks.MaximumStars, Stars + 1), Wins = Wins + 1 },
        false => this with { Stars = Math.Max(JoeyDecks.MinimumStars, Stars - 1), Losses = Losses + 1 },
        null => this with { Draws = Draws + 1 },
    };

    public static JoeyProgress Load(string path)
    {
        if (!File.Exists(path)) return new();
        var saved = JsonSerializer.Deserialize<JoeyProgress>(File.ReadAllText(path)) ?? new();
        return saved with { Stars = Math.Clamp(saved.Stars, JoeyDecks.MinimumStars, JoeyDecks.MaximumStars) };
    }

    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        File.WriteAllText(path, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
    }
}
