using System.Text.Json;
using Joey.Core;
using Raylib_cs;

// The stars against Joey, on the DUELIST Lv. plaque of the duel menu, where the original shows them (00489490, title.txt).
static partial class Game
{
    const int DuelistLevelRow = 2;
    // title.txt: d_lv0.bmp at (334, 431), one star every 26 pixels; lv_e_up/lv_e_down at (604, 433).
    const int StarX = 334, StarY = 431, StarPitch = 26, StarNoticeX = 604, StarNoticeY = 433;
    /// <summary>How long the last change blinks. The original's length is not recovered.</summary>
    const double StarNoticeSeconds = 4;

    static JoeyProgress joeyProgress = new();
    /// <summary>The duel in progress decides a star: set when it starts, cleared once its result is in.</summary>
    static bool joeyDuelCounts;
    static int starChange;
    static double starChangeShown = -1;

    static string JoeyProgressPath => Path.Combine(duelUserDir, "progress.json");

    static void LoadJoeyProgress()
    {
        try { joeyProgress = JoeyProgress.Load(JoeyProgressPath); }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        { Console.Error.WriteLine("[stars] cannot read " + JoeyProgressPath + ": " + ex.Message); }
    }

    static void RecordJoeyDuel()
    {
        if (!joeyDuelCounts) return;
        // A duel touched by the console, or that is no longer against Joey, decides nothing.
        if (cpuOpponent is null || online is not null || labSession is not null || liveConsoleSession is not null)
        { joeyDuelCounts = false; return; }
        // A Match counts as a whole, when it ends (EndMatchBoard).
        if (!duel.GameOver || liveMatch is not null) return;
        MoveJoeyStars(duel.IsDraw ? null : duel.Winner == HumanSide);
    }

    static void MoveJoeyStars(bool? won)
    {
        if (!joeyDuelCounts) return;
        joeyDuelCounts = false;
        var before = joeyProgress;
        joeyProgress = joeyProgress.After(won);
        starChange = joeyProgress.Stars - before.Stars;
        starChangeShown = -1;
        try { joeyProgress.Save(JoeyProgressPath); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        { Console.Error.WriteLine("[stars] cannot save " + JoeyProgressPath + ": " + ex.Message); }
    }

    /// <summary>A finished duel moves one star, once; a duel the console touched moves none.</summary>
    static bool CheckJoeyStars()
    {
        var (savedDirectory, savedProgress) = (duelUserDir, joeyProgress);
        duelUserDir = Path.Combine(Path.GetTempPath(), "yugire-stars-" + Guid.NewGuid().ToString("N"));
        try
        {
            int After(int loser, int stars, bool console)
            {
                duel = Duel.FromPartialObservation(1, [], new Card?[5], new Card?[5], 8000);
                cpuOpponent = new(1);
                labSession = null;
                liveConsoleSession = null;
                joeyProgress = new(stars);
                joeyDuelCounts = true;
                RecordJoeyDuel();
                if (joeyProgress.Stars != stars) return -1; // the duel was still going
                duel.Actions.Enqueue(new DamageCommand(loser, 8000));
                for (int tick = 0; tick < 100 && duel.Actions.IsBusy; tick++) duel.Actions.Tick();
                if (console) liveConsoleSession = DuelConsoleSession.Attach(duel);
                RecordJoeyDuel();
                RecordJoeyDuel();
                return joeyProgress.Stars;
            }
            // A Match: its duels move nothing by themselves, its end moves one star, and one lost by giving up none.
            int AfterMatch(int loser, bool surrender)
            {
                (joeyProgress, joeyDuelCounts, liveConsoleSession, labSession) = (new(3), true, null, null);
                cpuOpponent = new(1);
                var none = new DuelDeckChooser.Choice("", [], [], []);
                liveMatch = new(none, none);
                for (int played = 0; played < 2; played++)
                {
                    duel = Duel.FromPartialObservation(0, [], new Card?[5], new Card?[5], 8000);
                    duel.Actions.Enqueue(surrender ? new SurrenderCommand(loser, duel.Turn) : new DamageCommand(loser, 8000));
                    for (int tick = 0; tick < 100 && duel.Actions.IsBusy; tick++) duel.Actions.Tick();
                    RecordJoeyDuel();
                    if (joeyProgress.Stars != 3 || !duel.GameOver) return -1;
                    liveMatch!.Match.Add(DuelResult());
                }
                EndMatchBoard();
                return liveMatch is null && !joeyDuelCounts ? joeyProgress.Stars : -1;
            }
            return AfterMatch(loser: 1, surrender: false) == 4 && AfterMatch(loser: 0, surrender: false) == 2 && AfterMatch(loser: 0, surrender: true) == 3 &&
                After(loser: 1, stars: 3, console: false) == 4 && JoeyProgress.Load(JoeyProgressPath).Stars == 4 && starChange == 1 &&
                After(loser: 0, stars: 3, console: false) == 2 && starChange == -1 && After(loser: 1, stars: 3, console: true) == 3;
        }
        finally
        {
            if (Directory.Exists(duelUserDir)) Directory.Delete(duelUserDir, true);
            (duelUserDir, joeyProgress, starChange, joeyDuelCounts, cpuOpponent, liveConsoleSession, liveMatch) = (savedDirectory, savedProgress, 0, false, null, null, null);
        }
    }

    static void DrawDuelistLevel()
    {
        if (starChange != 0 && starChangeShown < 0) starChangeShown = Raylib.GetTime();
        double shown = Raylib.GetTime() - starChangeShown;
        if (starChange != 0 && shown > StarNoticeSeconds) starChange = 0;
        bool blink = (int)(shown * 6) % 2 == 0;
        static Texture2D Sprite(string name) => graphics.CornerKeyedBitmapTexture(@"j\title\" + name);

        // The star just won, or the one just lost, keeps blinking after the others.
        int stars = starChange > 0 ? joeyProgress.Stars - 1 : joeyProgress.Stars;
        for (int i = 0; i < stars; i++) Raylib.DrawTexture(Sprite("d_lv0.bmp"), StarX + i * StarPitch, StarY, Color.White);
        if (starChange == 0) return;
        string star = starChange > 0 ? blink ? "d_lv_u2.bmp" : "d_lv_u1.bmp" : blink ? "d_lv_d2.bmp" : "d_lv_d1.bmp";
        Raylib.DrawTexture(Sprite(star), StarX + stars * StarPitch, StarY, Color.White);
        Raylib.DrawTexture(Sprite(starChange > 0 ? "lv_e_up.bmp" : "lv_e_down.bmp"), StarNoticeX, StarNoticeY, Color.White);
    }
}
