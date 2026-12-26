namespace YAMI.Core;

/// <summary>How a duel of a Match ended for the player. The values are the original's (<c>005F3258</c>).</summary>
public enum MatchResult { Win = 1, Loss = 2, Draw = 3 }

/// <summary>
/// U2: a Match, by the original's rules (<c>0044BAF0</c>). It has three duels at most and a drawn one counts among
/// them; it ends when one side is two ahead, or after the third, for whoever is ahead.
/// </summary>
public sealed class DuelMatch
{
    public const int MaximumDuels = 3;
    private readonly List<MatchResult> results = [];

    public IReadOnlyList<MatchResult> Results => results;
    /// <summary>The last finished duel. Its loser chooses who starts the next one; after a draw, rock-paper-scissors
    /// decides again (<c>0045E7F0</c>).</summary>
    public MatchResult? Previous => results.Count == 0 ? null : results[^1];

    /// <summary>The Match's own result; null while it goes on.</summary>
    public MatchResult? Outcome
    {
        get
        {
            int lead = results.Sum(result => result switch { MatchResult.Win => 1, MatchResult.Loss => -1, _ => 0 });
            if (Math.Abs(lead) < 2 && results.Count < MaximumDuels) return null;
            return lead > 0 ? MatchResult.Win : lead < 0 ? MatchResult.Loss : MatchResult.Draw;
        }
    }

    public void Add(MatchResult result)
    {
        if (Outcome is not null) throw new InvalidOperationException("The Match is over.");
        results.Add(result);
    }
}
