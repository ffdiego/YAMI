using YAMI.Core;
using YAMI.LookAndFeel;
using Raylib_cs;

// U2: Replay Mode. Every finished duel against Joey is kept as "Last duel" (or "Last match - duel N"), and the original's
// question after a Single Duel gives it a name. The replay plays the recorded moves into a new duel, at the speed of the
// Options: the presentation is the one of the duel itself.
static partial class Game
{
    const string LastDuelName = "Last duel";
    const double ReplayMoveSeconds = 0.35;

    static DuelRecorder? duelRecorder;
    static DuelRecording? finishedRecording;
    static bool replayAsked;
    static DuelReplay? watching;

    static ReplayLibrary Replays => new(Path.Combine(duelUserDir, "replays"));

    static void BeginDuelRecording(int seed, DuelDeckChooser.Choice player, DuelDeckChooser.Choice cpu)
    {
        static RecordedSide Side(DuelDeckChooser.Choice choice, string name) =>
            new(name, [.. choice.Deck.Select(card => card.Id)], [.. choice.FusionDeck.Select(card => card.Id)]);
        string joey = Path.GetFileNameWithoutExtension(cpu.Source);
        duelRecorder = new(duel, seed, Side(player, player.Source), Side(cpu, JoeyDecks.All.Contains(joey) ? JoeyDecks.Name(joey) : joey));
        (finishedRecording, replayAsked) = (null, false);
    }

    /// <summary>The duel ended: its replay is kept, unless the console touched it.</summary>
    static void KeepFinishedDuel()
    {
        if (duelRecorder is not { } recorder) return;
        duelRecorder = null;
        if (liveConsoleSession is not null || recorder.Finish(DateTime.Now) is not { } recording) return;
        string name = liveMatch is { } live ? $"Last match - duel {live.Match.Results.Count + 1}" : LastDuelName;
        try
        {
            Replays.Save(name, recording);
            finishedRecording = recording;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        { Console.Error.WriteLine("[replay] cannot save: " + ex.Message); }
    }

    // ------------------------------------------------------------------ the original's question after a Single Duel

    /// <summary>Asks once whether the duel gets a name of its own. True while the question or its window is open.</summary>
    static bool AskingForReplay()
    {
        if (finishedRecording is null) return false;
        if (!replayAsked)
        {
            replayAsked = true;
            deckDialog = new(DeckDialogKind.AskReplay);
        }
        if (deckDialog is null) return false;
        if (Raylib.IsKeyPressed(KeyboardKey.Escape)) deckDialog = null;
        else DrawDeckDialog(deckDialog);
        if (Raylib.GetTime() <= deckNoticeUntil) UiMessage(deckNotice, 400, 470);
        return true;
    }

    /// <summary>"Would you like to save the duel as replay data?"</summary>
    static void DrawReplayQuestion(DeckDialog dialog, bool click)
    {
        const int x = 168, y = 217;
        DrawKeyed("replay_e\\w_replay_q.bmp", x, y);
        if (SignButton("replay_e\\q_y_1.bmp", "replay_e\\q_y_2.bmp", x + 158, y + 107, click)) OpenSaveReplay(finishedRecording!);
        else if (SignButton("replay_e\\q_n_1.bmp", "replay_e\\q_n_2.bmp", x + 246, y + 107, click)) deckDialog = null;
    }

    static void OpenSaveReplay(DuelRecording recording)
    {
        PlayDuelSound(DuelSoundCue.Decide);
        string opponent = recording.Sides[1].Deck, stamp = recording.Played.ToString("MM-dd HH.mm", System.Globalization.CultureInfo.InvariantCulture);
        string name = $"{stamp} {opponent}";
        deckNameField.Set(DeckLibrary.NameProblem(name) is null ? name : stamp);
        deckNoticeUntil = 0;
        deckDialog = new(DeckDialogKind.SaveReplay) { Replays = [.. Replays.List().Where(replay => !replay.Original)] };
    }

    // ------------------------------------------------------------------ the list

    static void OpenReplayList()
    {
        screen = "replays";
        watching = null;
        (deckGrip, deckDragging, deckNoticeUntil) = (null, false, 0);
        deckDialog = new(DeckDialogKind.LoadReplay) { Replays = Replays.List() };
    }

    static void DrawReplayList()
    {
        Raylib.DrawTexture(graphics.Texture(MenuResources.Background), 0, 0, Color.White);
        if (Raylib.IsKeyPressed(KeyboardKey.Escape)) deckDialog = null;
        if (deckDialog is not null) DrawDeckDialog(deckDialog);
        if (screen != "replays") return;
        if (deckDialog is null) { PlayDuelSound(DuelSoundCue.Return); screen = "duel-menu"; return; }
        if (Raylib.GetTime() <= deckNoticeUntil) UiMessage(deckNotice, 400, 470);
        else if (deckDialog.Replays.Count == 0) UiMessage("No replays yet. The last duel is always kept here.", 400, 470);
    }

    static void DrawReplayFiles(DeckDialog dialog, bool click)
    {
        bool save = dialog.Kind == DeckDialogKind.SaveReplay;
        DrawKeyed(save ? "replay_e\\w_replay_s.bmp" : "replay_e\\w_replay_l.bmp", DeckSignX, DeckSignY);
        bool accept = DrawSignList(dialog, dialog.Replays.Count, index =>
            (dialog.Replays[index].Name, dialog.Replays[index].Original ? new Color(110, 60, 20, 255) : SignInk), click, index =>
        {
            if (save) deckNameField.Set(dialog.Replays[index].Name);
        });
        var field = new Rectangle(DeckSignX + 47, DeckSignY + 184, 250, 21);
        if (save) TextField(deckNameField, field, "Name of the replay");
        else if (dialog.Selected >= 0)
            DrawTextAt(SignFont, dialog.Replays[dialog.Selected].Saved.ToString("g") + (dialog.Replays[dialog.Selected].Original ? "  original game" : ""), new(field.X + 5, field.Y + 3), SignTextSize, 0, SignInk);
        string button = save ? "replay_e\\replay_s_" : "replay_e\\replay_l_";
        if (SignButton(button + "1.bmp", button + "2.bmp", DeckSignX + 95, DeckSignY + 219, click)) accept = true;
        if (SignButton("export\\cancel_e_1_e.bmp", "export\\cancel_e_2_e.bmp", DeckSignX + 195, DeckSignY + 219, click)) { deckDialog = null; return; }
        if (!accept) return;
        if (save) SaveReplay(dialog);
        else if (dialog.Selected >= 0) WatchReplay(dialog.Replays[dialog.Selected]);
    }

    static void SaveReplay(DeckDialog dialog)
    {
        string name = deckNameField.Text.Trim();
        if (DeckLibrary.NameProblem(name) is { } problem) { DeckNotice(problem); return; }
        // Replacing one takes a second SAVE.
        if (dialog.Text != name && dialog.Replays.Any(replay => replay.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
        {
            deckDialog = new(DeckDialogKind.SaveReplay) { Replays = dialog.Replays, Text = name, Selected = dialog.Selected, Scroll = dialog.Scroll };
            DeckNotice($"{name} exists. SAVE again to replace it.");
            return;
        }
        try
        {
            Replays.Save(name, finishedRecording!);
            PlayDuelSound(DuelSoundCue.Decide);
            deckDialog = null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException) { DeckNotice("Not saved: " + ex.Message); }
    }

    // ------------------------------------------------------------------ watching

    static bool WatchingReplay => watching is not null || originalReplay is not null;

    /// <summary>Back to the list, from the end of a replay or in the middle.</summary>
    static void LeaveReplay()
    {
        LeaveDuel("duel-menu");
        OpenReplayList();
    }

    static void WatchReplay(SavedReplay saved)
    {
        string name = saved.Name;
        if (saved.Original) { WatchOriginalReplay(saved); return; }
        DuelReplay replay;
        try { replay = new(Replays.Load(name), cards); }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException) { DeckNotice($"{name}: {ex.Message}"); return; }
        PlayDuelSound(DuelSoundCue.Decide);
        deckDialog = null;
        LeaveDuel("duel-menu"); // nothing of the last duel stays: online, Match, stars
        (duelRecorder, finishedRecording) = (null, null);
        duel = replay.Duel;
        cpuOpponent = new(1);
        (cpuBlocked, cpuDelay, fixedViewPlayer) = (false, TimeSpan.Zero, null);
        StartDuelPresentation(against: OpponentPersona(OpponentDecks.OwnerOf(replay.Recording.Sides[1].Deck)));
        watching = replay;
        QueueDuelOpening();
        QueueOpeningDeal();
        QueueInitialExodiaOpening();
    }

    /// <summary>One move, when the duel stands still. The turn's draw is made by the phases, as in any duel.</summary>
    static void AdvanceReplay(DuelReplay replay)
    {
        if (replay.Step(turnDraw: false)) cpuDelay = TimeSpan.FromSeconds(ReplayMoveSeconds / Math.Max(0.5, presentation.Style.UpdatesPerSecond / 60));
        if (replay.Diverged is { } reason) message = reason;
    }

    static void DrawReplayStatus()
    {
        if (Raylib.IsKeyPressed(KeyboardKey.Space)) visualReviewPaused = !visualReviewPaused;
        if (watching?.Diverged is not null)
            UiMessage("This replay was made with other rules and stops here. Esc: back.", 525, 300);
        else if (originalReplay is { Ended: { } why } && !duel.GameOver) UiMessage(why + " Esc: back.", 525, 300);
        else if (visualReviewPaused) UiMessage("Paused. Space: play. Esc: back.", 525, 300);
    }
}
