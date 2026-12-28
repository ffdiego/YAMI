using YAMI.LookAndFeel;
using Raylib_cs;

static partial class Game
{
    /// <summary>In a Match the banner leaves by itself while the board comes down: 16 updates, measured under Proton.</summary>
    const int DuelResultFadeOut = 16;
    static readonly PresentationTickClock duelResultClock = new();
    static NativeDuelDim duelResultDim = new() { Target = true };
    static int duelResultUpdates;
    static bool duelResultAcknowledged;
    /// <summary>From the end of the duel until its last scene is over.</summary>
    static string? resultMusic;

    static void ResetDuelResultNotice()
    {
        duelResultUpdates = 0;
        duelResultDim = new() { Target = true };
        matchBoard = null;
        resultMusic = null;
        duelResultAcknowledged = false;
        duelResultClock.Reset();
    }

    static void DrawDuelResultNotice(TimeSpan elapsed)
    {
        if (!duel.GameOver || SpiritSceneBusy || (duel.ExodiaWinner is not null && ExodiaOpeningQueued)) return;
        // 0x43 holds the queue through Joey's reaction to the last damage and the fall of the Life Points; the duel ends when they reach zero.
        if (pendingDamageReaction is not null || damageReactionRunning || LifePresentationBusy) return;

        bool liveCpuResult = !HotSeat && labSession is null;
        if (liveCpuResult && (MotionBusy || queuedDuel?.IsBusy == true)) return;
        if (demoPlayer is not null) { LeaveDuel("menu"); return; } // the demonstration gives no result
        KeepFinishedDuel();
        resultMusic ??= DuelSoundAssets.ResultMusic(!duel.IsDraw && duel.Winner == ViewPlayer);
        watching?.Step(); // compares the end with the recorded one

        const int fullBanner = NativeDuelEndFrame.MaxCounter / NativeDuelEndFrame.UpdateIncrement;
        bool bannerWasReady = duelResultUpdates >= fullBanner;
        // Native 00451E40 advances by four while 00451E60 draws, once the scene is dark (NativeDuelDim).
        int updates = duelResultClock.Advance(elapsed, presentation.Style);
        if (!presentation.Style.PlayAnimations)
        {
            while (!duelResultDim.Dark) duelResultDim.Update();
            duelResultUpdates = fullBanner;
        }
        else
            for (int update = 0; update < updates; update++)
            {
                if (!duelResultDim.Dark) duelResultDim.Update();
                else if (duelResultUpdates < fullBanner || matchBoard is not null) duelResultUpdates++;
            }
        DrawDuelDim(duelResultDim.Dark ? 0x100 : duelResultDim.DrawLevel);

        bool acknowledged = !ConsoleCapturesInput && !visualReviewPaused && (Raylib.IsKeyPressed(KeyboardKey.Escape) || PointerPressed(MouseButton.Left));
        bool boarding = matchBoard is not null;
        if (boarding)
        {
            DrawMatchBoard();
            AdvanceMatchBoard(updates, acknowledged);
        }

        int fade = !boarding ? 255 : presentation.Style.PlayAnimations ? 255 - (duelResultUpdates - fullBanner) * 256 / DuelResultFadeOut : 0;
        int opacity = duelResultDim.Dark ? Math.Min(fade, NativeDuelEndFrame.FromUpdate(duelResultUpdates, effectCosine).Opacity) : 0;
        if (opacity > 0 && !duelResultAcknowledged)
            DrawEffectStamp(duel.IsDraw ? DatGraphics.DuelDrawEnglish
                : duel.Winner == ViewPlayer ? DatGraphics.DuelWinEnglish
                : DatGraphics.DuelLoseEnglish, new CardPoint(400, 300), 0, 0x10000, opacity);

        if (WatchingReplay)
        {
            if (bannerWasReady && acknowledged) LeaveReplay();
            return;
        }
        if (!liveCpuResult || !bannerWasReady || boarding) return;
        // In a Match the board follows by itself. A single duel's result waits to be acknowledged, then comes the
        // original's question about the replay.
        if (liveMatch is { } live) { BeginMatchBoard(live); return; }
        duelResultAcknowledged |= acknowledged;
        if (!duelResultAcknowledged) return;
        if (!AskingForReplay()) BeginLiveResultBust(duel.IsDraw ? 3 : duel.Winner == ViewPlayer ? 1 : 2);
    }
}
