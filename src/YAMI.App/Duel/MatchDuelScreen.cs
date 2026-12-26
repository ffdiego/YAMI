using YAMI.Core;
using YAMI.LookAndFeel;
using Raylib_cs;
using System.Text;

// U2: the Match Duel, three duels at most with the Side Deck between them. The rules are DuelMatch's; here are the
// board on chains after each duel, the squares by the Life Points and the way from one duel to the next.
static partial class Game
{
    /// <summary>A Match in progress: its results and the Decks as the player last swapped them. Joey keeps his.</summary>
    sealed class LiveMatch(DuelDeckChooser.Choice player, DuelDeckChooser.Choice cpu)
    {
        public DuelMatch Match { get; } = new();
        public DuelDeckChooser.Choice Player { get; set; } = player;
        public DuelDeckChooser.Choice Cpu { get; } = cpu;
    }

    static LiveMatch? liveMatch;
    static NativeMatchBoard.Layout? matchBoardLayout;
    static NativeMatchMarks? matchMarks;
    static NativeMatchBoard? matchBoard;
    static bool matchClick;
    static readonly PresentationTickClock matchMarkClock = new();
    static long matchMarkUpdates;

    static void ConfigureMatchDuel(Archive archive)
    {
        try
        {
            string Text(string name) => Encoding.Latin1.GetString(archive.Read(name));
            matchBoardLayout = NativeMatchBoard.Layout.Parse(Text(NativeMatchBoard.Manifest));
            matchMarks = NativeMatchMarks.Parse(Text(NativeMatchMarks.Manifest));
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or KeyNotFoundException or FormatException)
        {
            (matchBoardLayout, matchMarks) = (null, null);
            Console.Error.WriteLine("[match] unsupported DAT resources: " + ex.Message);
        }
    }

    static MatchResult DuelResult() => duel.IsDraw ? MatchResult.Draw : duel.Winner == ViewPlayer ? MatchResult.Win : MatchResult.Loss;

    /// <summary>The duel's result goes to the Match and the board comes down.</summary>
    static void BeginMatchBoard(LiveMatch live)
    {
        live.Match.Add(DuelResult());
        matchClick = false;
        if (matchBoardLayout is not { } layout) { EndMatchBoard(); return; }
        matchBoard = new(graphics.CornerKeyedBitmapTexture(layout.Name(NativeMatchBoard.Board)).Height, (int)(live.Match.Outcome ?? 0),
            () => (uint)Random.Shared.NextInt64(0, 1L << 32));
        // Without animations the board is simply there.
        if (!presentation.Style.PlayAnimations)
            for (int update = 0; update < 3 * NativeMatchBoard.StageUpdates; update++) matchBoard.Update(click: false);
    }

    static void AdvanceMatchBoard(int updates, bool click)
    {
        matchClick |= click;
        if (!presentation.Style.PlayAnimations) updates = Math.Max(1, updates);
        for (int update = 0; update < updates && matchBoard is { State: not NativeMatchBoard.Stage.Finished } board; update++)
        {
            board.Update(matchClick);
            matchClick = false;
        }
        if (matchBoard is { State: NativeMatchBoard.Stage.Finished }) EndMatchBoard();
    }

    static void DrawMatchBoard()
    {
        if (matchBoard is not { } board || matchBoardLayout is not { } layout || liveMatch is not { } live) return;
        var tint = new Color(255, 255, 255, Math.Clamp(board.Level, 0, 255));
        Texture2D Sprite(int index) => graphics.CornerKeyedBitmapTexture(layout.Name(index));
        var plate = Sprite(NativeMatchBoard.Board);
        int left = NativeMatchBoard.CenterX - plate.Width / 2 + board.OffsetX, top = NativeMatchBoard.CenterY - plate.Height / 2 + board.OffsetY;
        foreach (int chain in new[] { NativeMatchBoard.ChainLeft, NativeMatchBoard.ChainRight })
        {
            var (x, y) = layout.Chain(chain);
            Raylib.DrawTexture(Sprite(chain), left + x, top + y, tint);
        }
        Raylib.DrawTexture(plate, left, top, tint);
        var results = live.Match.Results;
        for (int i = 0; i < results.Count; i++)
            foreach (var mark in layout.Marks(i, (int)results[i]))
            {
                var sprite = Sprite(mark.Sprite);
                int x = left + mark.X - sprite.Width / 2, y = top + mark.Y - sprite.Height / 2;
                Raylib.DrawTexture(sprite, x, y, tint);
                if (!board.Lit || i != results.Count - 1) continue;
                // The original draws it at 0x140/0x100: a quarter brighter.
                Raylib.BeginBlendMode(BlendMode.Additive);
                Raylib.DrawTexture(sprite, x, y, new Color(255, 255, 255, 64));
                Raylib.EndBlendMode();
            }
        if (board.StampScale > 0 && live.Match.Outcome is { } outcome)
            DrawEffectStamp(layout.Name(NativeMatchBoard.Stamp((int)outcome)), new CardPoint(NativeMatchBoard.CenterX, NativeMatchBoard.CenterY - board.StampRise),
                0, board.StampScale << 8, Math.Clamp(board.Level, 0, 255));
    }

    /// <summary>The board was acknowledged: the Side Deck and the next duel, or Joey's last word on the Match.</summary>
    static void EndMatchBoard()
    {
        matchBoard = null;
        if (liveMatch is not { } live) return;
        if (live.Match.Outcome is not { } outcome) { OpenCardSwap(live); return; }
        // Giving up never costs a star (maintainer), so a Match lost that way moves none.
        if (duel.SurrenderedBy != HumanSide) MoveJoeyStars(outcome switch { MatchResult.Win => true, MatchResult.Loss => false, _ => null });
        joeyDuelCounts = false;
        liveMatch = null;
        BeginLiveResultBust((int)outcome);
    }

    /// <summary>The next duel: no greeting, straight to who starts, as in the original.</summary>
    static void StartNextMatchDuel(LiveMatch live)
    {
        StartCpuDuel(live);
        openingJustEnded = true;
    }

    /// <summary>The three squares by the Life Points of each side.</summary>
    static void DrawMatchMarks(Func<bool, CardPoint>? place = null)
    {
        if (liveMatch is not { } live || matchMarks is not { } marks) return;
        matchMarkUpdates += matchMarkClock.Advance(TimeSpan.FromSeconds(Raylib.GetFrameTime()), presentation.Style);
        var results = live.Match.Results;
        // The duel on the table: its result shows as soon as it ends, before the board counts it.
        int current = matchBoard is null ? results.Count : results.Count - 1;
        for (int i = 0; i < DuelMatch.MaximumDuels; i++)
        {
            int result = i < results.Count ? (int)results[i] : i == current && duel.GameOver ? (int)DuelResult() : 0;
            var (top, bottom) = marks.Rows(i);
            foreach (bool near in new[] { true, false })
            {
                var strip = graphics.CornerKeyedBitmapTexture(marks.Strip(near, result, i == current, matchMarkUpdates));
                Raylib.DrawTextureRec(strip, new Rectangle(0, top, strip.Width, bottom - top), place?.Invoke(near) is { } at ? new(at.X, at.Y + top) : new(marks.X, (near ? marks.NearY : marks.FarY) + top), Color.White);
            }
        }
    }
}
