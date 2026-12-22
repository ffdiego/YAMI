using Joey.Core;
using Joey.Lab;
using Joey.LookAndFeel;

// U2: watching a replay of the original game (.ydr). Joey.Lab's runner reads its records on a worker thread and moves the
// duel through the console session, one step of the duel at a time (ReplayDriver), as in the timing harness; here the
// steps follow the clock, so that the speed, the pause and the smooth motion are those of any duel.
static partial class Game
{
    sealed class OriginalReplay
    {
        public ReplayDriver Driver { get; } = new();
        /// <summary>Set once the runner is done: what to say when the duel itself did not end.</summary>
        public string? Ended { get; set; }
        /// <summary>The runner's own words, written by its thread before it finishes.</summary>
        public string Report { get; set; } = "";
    }

    static OriginalReplay? originalReplay;

    static void WatchOriginalReplay(SavedReplay saved)
    {
        YdrFile file;
        try { file = YdrFile.Read(Replays.OriginalPath(saved)); }
        catch (Exception ex) when (ex is IOException or InvalidDataException or InvalidOperationException or UnauthorizedAccessException)
        { DeckNotice($"{saved.Name}: {ex.Message}"); return; }
        PlayDuelSound(DuelSoundCue.Decide);
        LeaveDuel("duel-menu");
        var replay = new OriginalReplay();
        var driver = replay.Driver;
        var host = new YdrReplayRunner.Host
        {
            CreateSession = (replayDuel, catalog, nearSide) =>
            {
                DuelConsoleSession? created = null;
                driver.OnMain(() =>
                {
                    originalReplay = replay;
                    created = CreateReplaySession(replayDuel, catalog, nearSide);
                    PreloadDuelGraphics();
                });
                return created!;
            },
            Step = session =>
            {
                driver.WaitFrame();
                return ReplayTickResult(session);
            },
            VisualsBusy = () => ReplayVisualsBusy,
        };
        SeedPresentationForReplay(file.Seed); // the same reactions each time it is watched
        driver.Start(() =>
        {
            try
            {
                var report = YdrReplayRunner.Run(file, cards, int.MaxValue, host);
                replay.Report = report.Status == YdrReplayStatus.Match ? "The replay ends here."
                    : $"This replay goes beyond what the game can follow, at move {report.NextRecord} of {report.RecordCount}.";
                if (report.StopReason is { } reason) Console.Error.WriteLine($"[replay] {saved.Name}: {report.Status}, {reason}");
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) when (ex is InvalidDataException or InvalidOperationException or ArgumentException)
            { replay.Report = "This replay cannot be played: " + ex.Message; }
        });
        // Until the duel is on the table and the runner asks for its first step.
        if (driver.BeginFrame() && originalReplay is not null) { deckDialog = null; return; }
        replay.Ended = replay.Report;
        LeaveReplay();
        DeckNotice($"{saved.Name}: {replay.Report}");
    }

    /// <summary>After each step of the duel: the runner looks at it and may give the next move.</summary>
    static void AdvanceOriginalReplay()
    {
        if (originalReplay is not { Ended: null } replay) return;
        replay.Driver.EndFrame();
        if (!replay.Driver.BeginFrame()) replay.Ended = replay.Report;
    }

    static void LeaveOriginalReplay()
    {
        if (originalReplay is { Ended: null } replay) replay.Driver.Cancel();
        originalReplay = null;
    }
}
