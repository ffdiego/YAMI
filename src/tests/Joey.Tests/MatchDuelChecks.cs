using Joey.Core;
using Joey.LookAndFeel;

/// <summary>U2: the Match's rules, giving a duel up, the Side Deck swap and the board between duels.</summary>
static class MatchDuelChecks
{
    public static void Run(Action<bool, string> check)
    {
        // 0044BAF0: W, L and D, played until the Match closes.
        string Play(string duels)
        {
            var match = new DuelMatch();
            int played = 0;
            foreach (char duel in duels)
            {
                if (match.Outcome is not null) break;
                match.Add(duel switch { 'W' => MatchResult.Win, 'L' => MatchResult.Loss, _ => MatchResult.Draw });
                played++;
            }
            return $"{played}{(match.Outcome is { } outcome ? outcome.ToString()[0] : '-')}";
        }
        check(Play("WWL") == "2W" && Play("LLW") == "2L" && Play("WLW") == "3W" && Play("WLL") == "3L" && Play("W") == "1-" && Play("WL") == "2-",
            "U2 a Match ends with two wins, in the second or the third duel");
        check(Play("WD") == "2-" && Play("WDD") == "3W" && Play("DDL") == "3L" && Play("DDD") == "3D" && Play("WLD") == "3D" && Play("LDW") == "3D",
            "U2 a drawn duel is one of the three, and the side ahead after them wins");
        var over = new DuelMatch();
        over.Add(MatchResult.Win);
        over.Add(MatchResult.Win);
        bool refused = false;
        try { over.Add(MatchResult.Loss); } catch (InvalidOperationException) { refused = true; }
        check(refused && over.Previous == MatchResult.Win && over.Results.Count == 2, "U2 a finished Match takes no other duel");

        Card Monster(ushort id, string name) => new(id, id, name, "", 1u << 20 | 100u << 9);
        Card weak = Monster(141, "Weak"), strong = Monster(3, "Strong"), fusion = Monster(42, "Fusion");
        var duel = Duel.FromDecks([.. Enumerable.Repeat(weak, 40)], [.. Enumerable.Repeat(weak, 40)], 7);
        bool admitted = duel.Submit(new SurrenderIntent(), out _);
        bool unchanged = !duel.GameOver && duel.Life[0] == 8000;
        for (int tick = 0; tick < 100 && duel.Actions.IsBusy; tick++) duel.Actions.Tick();
        check(admitted && unchanged && duel.GameOver && duel.Winner == 1 && duel.SurrenderedBy == 0 && duel.Life[0] == 0 && duel.Life[1] == 8000 &&
            !duel.Submit(new SurrenderIntent(), out _), "U2 the turn player gives a duel up through the queue, once");

        // The swap may pass the Decks' sizes on the way, and never adds a card.
        var swap = new DeckEditor { Swapping = true };
        swap.Open("", Enumerable.Repeat(weak, 80), [fusion], Enumerable.Repeat(strong, 15));
        bool moved = swap.Move(weak, DeckZone.Main, DeckZone.Side, out _) && swap.Side.Count == 16 && swap.Move(strong, DeckZone.Side, DeckZone.Main, out _);
        check(moved && swap.Main.Count == 80 && swap.Side.Count == 15 && swap.Main.Contains(strong) && swap.Side.Contains(weak) &&
            !swap.Move(fusion, DeckZone.Fusion, DeckZone.Main, out _), "U2 cards change places between full Decks");

        Board(check);

        // From the second duel on, whoever lost chooses without playing rock-paper-scissors (0045E7F0).
        NativeJankenScene Decided(int who, uint random) =>
            new(() => random, sprite => sprite == NativeJankenScene.CrateEye ? (206, 200) : (200, 200), _ => 0, decided: who);
        var mine = Decided(1, 0);
        bool opensOnChoice = mine.State == 6;
        mine.Update(new JankenInput(0, 0, Click: true)); // outside both crates: nothing is chosen
        bool waits = mine.State == 6;
        mine.Update(new JankenInput(400, 450, Click: true));
        bool second = mine.PlayerFirst == false;
        for (int i = 0; i < 100 && !mine.Finished; i++) mine.Update(default);
        bool joeyChooses = true;
        foreach (uint random in new uint[] { 0, 1 })
        {
            var his = Decided(2, random);
            for (int i = 0; i < 100 && !his.Finished; i++) his.Update(default);
            joeyChooses &= his.Finished && his.PlayerFirst == (random == 0);
        }
        check(opensOnChoice && waits && second && mine.Finished && joeyChooses, "U2 the loser of the last duel chooses who starts");
    }

    private static void Board(Action<bool, string> check)
    {
        // j\duel\match\match.txt, without its comments.
        var layout = NativeMatchBoard.Layout.Parse("match_bord_?.bmp\npwin_m_?.bmp\t179\ncwin_m_?.bmp\t103\nplose_m_?.bmp\t003074\n" +
            "close_m_?.bmp\t004074\ndraw_m_?.bmp\t004074\nmatch_WIN_?.yga\nmatch_LOSE_?.yga\nmatch_DRAW_?.yga\nmatch_bo_l.bmp\t009302\nmatch_bo_r.bmp\t364302");
        check(layout.Name(NativeMatchBoard.Stamp(2)) == @"j\duel\match\match_lose_e.yga" && layout.Chain(NativeMatchBoard.ChainRight) == (364, -302) &&
            layout.Marks(0, 2).SequenceEqual([new MatchBoardMark(2, 179, 103), new MatchBoardMark(3, 175, 177)]) &&
            layout.Marks(2, 1).SequenceEqual([new MatchBoardMark(4, 327, 109), new MatchBoardMark(1, 323, 183)]) &&
            layout.Marks(1, 3).SequenceEqual([new MatchBoardMark(5, 251, 143)]), "U2 the marks sit on the board's columns and rows");

        int Until(NativeMatchBoard board, NativeMatchBoard.Stage stage, bool click = false)
        {
            int updates = 0;
            while (board.State != stage && updates < 500) { board.Update(click); updates++; }
            return updates;
        }
        var open = new NativeMatchBoard(247, 0, () => 0);
        check(open.Level == 0 && open.OffsetY == -247 && Until(open, NativeMatchBoard.Stage.Marking) == 32 && open is { Level: 256, OffsetY: 0, Lit: true },
            "U2 the board comes down in 32 updates");
        for (int i = 0; i < 200; i++) open.Update(click: false);
        bool held = open.State == NativeMatchBoard.Stage.Marking && !open.Lit;
        open.Update(click: true);
        check(held && open.State == NativeMatchBoard.Stage.Finished, "U2 without a Match result the board waits for a click and leaves");

        var lost = new NativeMatchBoard(247, 2, () => 0);
        Until(lost, NativeMatchBoard.Stage.Stamping);
        lost.Update(false);
        bool large = lost.StampScale > 0x150 && lost.StampRise == 0;
        bool shook = false;
        while (lost.State == NativeMatchBoard.Stage.Stamping) { lost.Update(false); shook |= lost.OffsetX == -8 && lost.OffsetY == -8; }
        check(large && shook && lost is { State: NativeMatchBoard.Stage.Held, StampScale: 256, StampRise: 128, OffsetX: 0, OffsetY: 64 },
            "U2 the Match's result stamps the board, shakes it and rises above it");
        lost.Update(click: true);
        var won = new NativeMatchBoard(247, 1, () => 0);
        Until(won, NativeMatchBoard.Stage.Held);
        won.Update(click: true);
        check(lost.State == NativeMatchBoard.Stage.Finished && won.State == NativeMatchBoard.Stage.Leaving && Until(won, NativeMatchBoard.Stage.Finished) == 32,
            "U2 only a won Match fades its board out");

        var marks = NativeMatchMarks.Parse("match_waku1.bmp\t189002528\nmatch_waku2.bmp\t142638\nmatch_waku3.bmp\nmatch_win_ji.bmp\nmatch_waku0.bmp\n" +
            "match_waku0.bmp\nmatch_win_ai.bmp\nmatch_draw_ji.bmp\nmatch_draw_ai.bmp");
        string Strip(bool near, int result, bool current = false, long updates = 0) => Path.GetFileNameWithoutExtension(marks.Strip(near, result, current, updates).Replace('\\', '/'));
        check((marks.X, marks.NearY, marks.FarY) == (189, 528, 2) && marks.Rows(0) == (0, 14) && marks.Rows(2) == (26, 38) &&
            Strip(true, 1) == "match_win_ji" && Strip(false, 1) == "match_waku0" && Strip(true, 2) == "match_waku0" && Strip(false, 2) == "match_win_ai" &&
            Strip(true, 3) == "match_draw_ji" && Strip(false, 3) == "match_draw_ai" && Strip(true, 0) == "match_waku1" &&
            Strip(true, 0, true) == "match_waku2" && Strip(true, 0, true, 16) == "match_waku3", "U2 the squares by the Life Points tell each duel's result");

        var door = new NativeSwapDoor();
        door.Show(1);
        bool hidden = door.EnteringX(112) == 800;
        door.Advance(15);
        hidden &= door.EnteringX(112) == 800;
        door.Advance(10);
        bool shut = door.EnteringX(112) == 688;
        door.Show(0);
        bool leaves = door.Leaving == 1 && door.LeavingX(112) == 688;
        door.Advance(10);
        check(hidden && shut && leaves && door.LeavingX(112) == 800, "U2 the swap's door slides in after a pause and out at once");
    }
}
