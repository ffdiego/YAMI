using Joey.AI;
using Joey.Core;

/// <summary>U2: a duel written down while it is played goes the same way when it is played again.</summary>
static class DuelReplayChecks
{
    public static void Run(Action<bool, string> check)
    {
        // Normal monsters only, so that it runs without the game's data.
        Card[] cards = [.. new[] { (3, 120), (141, 100), (4, 150), (5, 170) }.Select(c => new Card((ushort)c.Item1, (ushort)c.Item1, $"Monster {c.Item1}", "", 1u << 20 | (uint)c.Item2 << 9 | 60))];
        Card[] deck = [.. Enumerable.Range(0, 40).Select(i => cards[i % cards.Length])];
        Run(cards, 3, _ => (deck, []), "of normal monsters", check);
    }

    public static void RunCatalog(Action<bool, string> check, Archive archive)
    {
        var cards = CardListResources.ForPacks(Catalog.Load(archive), archive.Read(@"bin#\card_pack.bin"));
        Run(cards, 12, random => RandomDeck.Create(cards, random), "with every kind of card", check);
    }

    private static void Run(IReadOnlyList<Card> cards, int duels, Func<Random, (IReadOnlyList<Card>, IReadOnlyList<Card>)> decks, string kind, Action<bool, string> check)
    {
        int finished = 0;
        bool same = true;
        DuelRecording? kept = null;
        for (int seed = 1; seed <= duels; seed++)
        {
            var random = new Random(seed);
            var (main0, fusion0) = decks(random);
            var (main1, fusion1) = decks(random);
            var duel = Duel.FromDecks(main0, main1, seed, fusion0, fusion1);
            var recorder = new DuelRecorder(duel, seed, Side("A", main0, fusion0), Side("B", main1, fusion1));
            duel.ChooseFirstPlayer(seed % 2);
            duel.UseCpuPlayer(1); // as the App's duels, which is what recordings are of
            CpuDuelController[] sides = [new(0), new(1)];
            for (int step = 0; step < 5000 && !duel.GameOver; step++)
            {
                if (sides[CpuDuelController.PendingOwner(duel) ?? duel.ActivePlayer].Step(duel).Status != CpuStepStatus.Acted) break;
                for (int tick = 0; duel.Actions.IsBusy && tick < 1000; tick++)
                {
                    if (duel.Actions.PendingDecision is { } decision)
                    {
                        var (answer, choice) = CpuDuelController.DecideActivation(duel, decision);
                        duel.Submit(new DecisionIntent(decision.Id, answer, choice), out _, ActionOrigin.Cpu);
                    }
                    duel.Actions.Tick();
                }
            }
            if (recorder.Finish(DateTime.UnixEpoch) is not { } recording) continue;
            finished++;
            kept = DuelRecording.Read(recording.Write());
            var replay = Play(kept, cards);
            same &= replay.Diverged is null && replay.Next is null && DuelStateHash.Compute(replay.Duel) == DuelStateHash.Compute(duel);
        }
        check(finished > duels * 3 / 4 && same, $"U2 {finished} recorded duels {kind} end in the same state when replayed from their files");

        // Another first move: the replay says that it went another way, and stops.
        var changed = kept! with { Moves = [.. kept!.Moves.Where(move => move.Intent is not TurnDrawIntent)] };
        check(Play(changed, cards).Diverged is not null && Play(kept with { Result = kept.Result with { Turn = 99 } }, cards).Diverged is not null,
            "U2 a replay that no longer goes as recorded says so");
        bool refused = true;
        foreach (string bad in new[] { "", "{}", "[]", "null", kept.Write().Replace("\"format\":1", "\"format\":9") })
            try { DuelRecording.Read(bad); refused = false; } catch (InvalidDataException) { }
        check(refused, "U2 a file that is not a replay is refused");

        string root = Path.Combine(Path.GetTempPath(), "yugire-replays-" + Guid.NewGuid().ToString("N"));
        try
        {
            var library = new ReplayLibrary(root);
            bool empty = library.List().Count == 0;
            library.Save(" First ", kept);
            library.Save("First", kept);
            library.Save("Second", kept);
            File.SetLastWriteTime(Path.Combine(root, "First.replay"), DateTime.Now.AddHours(1));
            bool outside = false;
            try { library.Load("../First"); } catch (InvalidDataException) { outside = true; }
            check(empty && library.List().Select(r => r.Name).SequenceEqual(["First", "Second"]) && library.Load("First").Write() == kept.Write() && outside,
                "U2 replays are files by name, the newest first");
            File.WriteAllText(Path.Combine(root, "Second.YDR"), "");
            File.WriteAllText(Path.Combine(root, "notes.txt"), "");
            var original = library.List().Single(r => r.Original);
            check(library.List().Count == 3 && original.Name == "Second" && library.OriginalPath(original).EndsWith("Second.YDR", StringComparison.Ordinal) &&
                library.Load("Second").Write() == kept.Write(), "U2 the original's replays are listed beside the game's own");
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }

    private static RecordedSide Side(string name, IReadOnlyList<Card> main, IReadOnlyList<Card> fusion) =>
        new(name, [.. main.Select(card => card.Id)], [.. fusion.Select(card => card.Id)]);

    private static DuelReplay Play(DuelRecording recording, IReadOnlyList<Card> cards)
    {
        var replay = new DuelReplay(recording, cards);
        for (int guard = 0; guard < 200_000 && replay.Diverged is null; guard++)
        {
            bool stepped = replay.Step();
            if (replay.Duel.Actions.IsBusy) replay.Duel.Actions.Tick();
            else if (!stepped && replay.Duel.GameOver) break;
        }
        return replay;
    }
}
