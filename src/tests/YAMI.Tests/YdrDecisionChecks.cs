using YAMI.Core;
using YAMI.Lab;

/// <summary>I03: the comparer's command line refuses what it cannot read. The replays are private, so the score itself is
/// checked by hand with <c>ydr-decisions</c>.</summary>
static class YdrDecisionChecks
{
    public static void Run(Action<bool, string> check)
    {
        var (output, error) = (new StringWriter(), new StringWriter());
        check(YdrDecisionComparer.Run([], output, error) == 2 && error.ToString().Contains("Usage") &&
            YdrDecisionComparer.Run(["--dat", "missing.dat", "missing.ydr"], output, error) == 2, "I03 the decision comparer refuses missing files");
    }
}
