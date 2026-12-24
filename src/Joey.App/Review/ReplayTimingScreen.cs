using Raylib_cs;
using System.Text.Json;
using Joey.Core;
using Joey.Lab;
using Joey.LookAndFeel;

// Presentation timing of an original replay (.ydr) through the App's real action gate and real frame loop.
// Joey.Lab's YdrReplayRunner feeds the decisions on a worker thread; the window's main loop renders one frame
// (update + draw, fixed 1/60 s) each time the worker needs the queue to advance, strictly ping-pong, so the two
// threads never run at once. The headless pump (update half only) stalled on draw-driven state (flights, poses).
// Output: per mapped command, the frame at which its presentation started and completed; 60 FPS frames, the
// profile (Fast by default, 60 updates/s; --classic for 30) converts them to updates. The original's side is RE/scripts/native_replay_timing.py.

/// <summary>Hands control back and forth between the replay worker and the render loop.</summary>
sealed class ReplayDriver
{
    private readonly SemaphoreSlim toMain = new(0), toWorker = new(0);
    private Action? mainJob;
    private volatile bool finished, cancelled;
    public int ExitCode { get; set; }

    public void Start(Action body) => new Thread(() =>
    {
        try { body(); }
        finally { finished = true; toMain.Release(); }
    }) { IsBackground = true }.Start();

    /// <summary>Worker: run <paramref name="job"/> on the render thread (GL and App state live there).</summary>
    public void OnMain(Action job) { mainJob = job; toMain.Release(); WaitForMain(); }

    /// <summary>Worker: block until the render thread has drawn one frame.</summary>
    public void WaitFrame() { toMain.Release(); WaitForMain(); }

    private void WaitForMain()
    {
        toWorker.Wait();
        if (cancelled) throw new OperationCanceledException();
    }

    /// <summary>Render thread: the worker, waiting for a frame, unwinds instead and never comes back.</summary>
    public void Cancel()
    {
        cancelled = true;
        toWorker.Release();
    }

    /// <summary>Render thread, top of every loop: false once the worker has finished.</summary>
    public bool BeginFrame()
    {
        while (true)
        {
            toMain.Wait();
            if (mainJob is { } job) { mainJob = null; job(); toWorker.Release(); continue; }
            return !finished;
        }
    }

    /// <summary>Render thread, after the frame was presented.</summary>
    public void EndFrame() => toWorker.Release();
}

static partial class Game
{
    static TimeSpan? replayFrameElapsed;

    // Debug only, off unless YUGIRE_TIMING_SHOT="Kind:u1,u2" (e.g. "ShuffleDeck:4,20"): save the canvas when the current
    // card effect of that kind reaches those updates, to compare a replay frame with the original by eye.
    static readonly string? timingShot = Environment.GetEnvironmentVariable("YUGIRE_TIMING_SHOT");
    static readonly HashSet<string> timingShotsTaken = [];

    static void CaptureReplayTimingShot(RenderTexture2D canvas)
    {
        // "TurnNotice:u1,u2": the turn flip / next player notice at those updates (first two turn changes).
        if (timingShot?.Split(':') is ["TurnNotice", var flips])
        {
            if (TurnFlipping && flips.Split(',').Contains(turnFlipElapsed.ToString()) &&
                timingShotsTaken.Add($"turn{displayedTurn}:{turnFlipElapsed}") && timingShotsTaken.Count <= 12)
                Console.Error.WriteLine("[timing] shot " + SaveVisualReviewImage(canvas, $"timing-turn{displayedTurn}-{turnFlipElapsed}"));
            return;
        }
        // "Attack:u1,u2" (the sword), "Reaction:u1,u2" (Joey hurt, or his strongest cards), "ZonePointer:u1,u2" (Ground Collapse) and "FieldPose:p1,p2" (a seated card's turn, by its progress).
        int? motion = timingShot?.Split(':')[0] switch
        {
            "Attack" when attackCue is not null => attackUpdates,
            "Reaction" when liveReaction is { Bank: not null, Request.Reaction: 6 or 8 or 10 or 12 } bust => bust.Playback.Counter / 8,
            "ZonePointer" when zoneCollapsePointer is not null => zoneCollapsePointerUpdates,
            "FieldPose" => fieldPoseTransitions.Cast<FieldPoseTransition?>().FirstOrDefault(t => t is { Motion.Active: true })?.Motion.Progress,
            _ => null,
        };
        if (motion is int at && timingShot!.Split(':') is [var name, var updates])
        {
            if (updates.Split(',').Contains(at.ToString()) && timingShotsTaken.Count < 12 && timingShotsTaken.Add($"{replayTimingFrame}:{at}:{replayDraw}"))
                Console.Error.WriteLine("[timing] shot " + SaveVisualReviewImage(canvas, $"timing-{name}{(name == "Reaction" ? liveReaction!.Request.Reaction : "")}-{at}-{replayDraw}"));
            return;
        }
        if (timingShot?.Split(':') is not [var kind, var list] || cardEffects.Current is not { } effect ||
            effect.Kind.GetType().Name != kind || !list.Split(',').Contains(cardEffects.ElapsedUpdates.ToString()) ||
            !timingShotsTaken.Add($"{effect.GetHashCode()}:{cardEffects.ElapsedUpdates}:{replayDraw}") || timingShotsTaken.Count > 12) return;
        Console.Error.WriteLine("[timing] shot " + SaveVisualReviewImage(canvas, $"timing-{kind}-{cardEffects.ElapsedUpdates}-{replayDraw}"));
    }

    /// <summary>The duel of an original replay on the screen, with the replay as its only player.</summary>
    static DuelConsoleSession CreateReplaySession(Duel replayDuel, IReadOnlyList<Card> catalog, int nearSide)
    {
        duel = replayDuel;
        cpuOpponent = new(nearSide); // as the console lab: fixed near/far view, never stepped while a lab session exists
        cpuBlocked = false;
        fixedViewPlayer = nearSide; // native Replay Mode: native side 1 near, Joey (native 0) far; engine side 0 takes turn 1
        persona = offlinePersona;
        ResetDuelPresentation();
        labSession = new DuelConsoleSession(replayDuel, new AppActionPresentationGate(), catalog);
        queuedDuel = labSession.Queue; // phases start from the reset, as a live duel: turn 1 shows its Draw banner
        return labSession;
    }

    static ActionTickResult ReplayTickResult(DuelConsoleSession session) =>
        cpuBlocked ? ActionTickResult.Blocked
        : session.Queue.PendingDecision is not null ? ActionTickResult.WaitingForDecision
        : session.Queue.IsBusy || MotionBusy || PhaseBusy || CardEffectsBusy ? ActionTickResult.Continued : ActionTickResult.Idle;

    // The turn draw may be issued while the Draw notice runs: the phase screen holds it (admitted) until the notice ends.
    static bool ReplayVisualsBusy => MotionBusy || PhaseBusy && !replayTurnDrawDue && !turnDrawDue || CardEffectsBusy;

    static ReplayDriver StartReplayTiming(string[] args, string replayPath, string outPath)
    {
        var driver = new ReplayDriver();
        var style = SelectPresentationStyle(args);
        var elapsed = PresentationStepClock.StepElapsed(PresentationStepClock.StepsPerSecond(style)); // 1/60 s; 1/90 at 1.5x
        replayFrameElapsed = elapsed;
        long frame = 0;
        int traceSeen = 0;
        var started = new Dictionary<long, long>();
        var completed = new Dictionary<long, long>();
        var names = new Dictionary<long, string>();
        var mapped = new List<(long Sequence, ushort[] Words)>();

        void Stamp(DuelConsoleSession session)
        {
            var trace = session.Queue.Trace;
            for (; traceSeen < trace.Count; traceSeen++)
            {
                var item = trace[traceSeen];
                names.TryAdd(item.Entry.Sequence, item.Entry.Command.GetType().Name);
                if (item.Stage == ActionTraceStage.Started) started.TryAdd(item.Entry.Sequence, frame);
                else if (item.Stage == ActionTraceStage.Completed) completed.TryAdd(item.Entry.Sequence, frame);
            }
        }

        var host = new YdrReplayRunner.Host
        {
            CreateSession = (replayDuel, catalog, nearSide) =>
            {
                DuelConsoleSession? created = null;
                driver.OnMain(() =>
                {
                    presentation.SetStyle(style);
                    created = CreateReplaySession(replayDuel, catalog, nearSide);
                });
                return created!;
            },
            Step = session =>
            {
                driver.WaitFrame(); // the render thread draws one frame: update half, then draw half
                frame++;
                replayTimingFrame = (int)frame;
                Stamp(session);
                if (frame % 3000 == 0 && session.Queue.IsBusy)
                    Console.Error.WriteLine($"[timing] frame {frame}: busy, active {session.Queue.Active?.Command}, motion {MotionBusy}, phase {PhaseBusy}, " +
                        $"card effects {CardEffectsBusy}, decision {session.Queue.PendingDecision?.Kind}, choice {session.HasPendingChoice}, " +
                        $"pending {session.Queue.PendingCount}, last {session.Queue.Trace[^1].Stage} {session.Queue.Trace[^1].Entry.Command}");
                return ReplayTickResult(session);
            },
            OnMappedRow = (sequence, words) => mapped.Add((sequence, words)),
            VisualsBusy = () => ReplayVisualsBusy,
        };

        driver.Start(() =>
        {
            YdrReplayReport report;
            try
            {
                var ydr = YdrFile.Read(replayPath);
                driver.OnMain(() => SeedPresentationForReplay(ydr.Seed));
                report = YdrReplayRunner.Run(ydr, cards, int.MaxValue, host);
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or InvalidOperationException)
            { Console.Error.WriteLine("Replay timing failed: " + ex.Message); driver.ExitCode = 1; return; }
            if (labSession is not null) Stamp(labSession);
            // Native 0x7C starts the battle-removed card's exit; the engine maps it to FinishBattleRemovalCommand, which
            // runs after DetachBattleRemovalCommand has played that exit. Time the anchor from the Detach right before it.
            long AnchorStart(long sequence) =>
                names.GetValueOrDefault(sequence) == "FinishBattleRemovalCommand" &&
                names.GetValueOrDefault(sequence - 1) == "DetachBattleRemovalCommand" &&
                started.TryGetValue(sequence - 1, out var detach) ? detach : started.GetValueOrDefault(sequence, -1);
            var commands = mapped.Select(row => new
            {
                sequence = row.Sequence,
                words = row.Words,
                startFrame = AnchorStart(row.Sequence),
                completedFrame = completed.GetValueOrDefault(row.Sequence, -1),
            }).ToArray();
            var output = new
            {
                schema = "yugire-ydr-timing-v1",
                replaySha256 = report.ReplaySha256,
                status = report.Status.ToString(),
                stopReason = report.StopReason,
                records = report.RecordCount,
                reachedRecord = report.NextRecord,
                profile = style.Name,
                updatesPerSecond = style.UpdatesPerSecond,
                framesPerSecond = PresentationStepClock.StepsPerSecond(style),
                totalFrames = frame,
                commands,
                // Presentation RNG draws of the reactions (frame, selector); see reactionDraws.
                reactionDraws = reactionDraws.Select(d => new { frame = d.Frame, group = d.Group }).ToArray(),
                // Every command the App ran, mapped or not, so that a gap can be attributed to what filled it.
                allCommands = names.OrderBy(n => n.Key).Select(n => new
                {
                    sequence = n.Key,
                    command = n.Value,
                    startFrame = started.GetValueOrDefault(n.Key, -1),
                    completedFrame = completed.GetValueOrDefault(n.Key, -1),
                }).ToArray(),
            };
            File.WriteAllText(outPath, JsonSerializer.Serialize(output, new JsonSerializerOptions { WriteIndented = true }));
            Console.WriteLine($"{report.Status}: {commands.Length} mapped commands timed over {frame} frames ({style.Name}, {style.UpdatesPerSecond:0} updates/s); {outPath}");
            driver.ExitCode = report.Status == YdrReplayStatus.Match ? 0 : 3;
        });
        return driver;
    }
}
