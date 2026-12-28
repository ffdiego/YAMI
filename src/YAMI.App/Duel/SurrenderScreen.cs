using YAMI.Core;
using YAMI.LookAndFeel;
using YAMI.Online;
using Raylib_cs;

// Leaving a duel, as the maintainer knows it from the original: on the own turn, a click on the own Deck turns the
// cursor into "Surrender" (cursor_e_surrender.yga); a second one asks "Do you surrender ?" (dlg 7). Leaving the Deck
// with the mouse starts over.
// Escape does not leave a duel (maintainer, 21/12/2026), except where nobody could answer the question.
static partial class Game
{
    /// <summary>The player is free to act on the own turn: nothing moving, no question, choice or list open.</summary>
    static bool CanSurrender => screen == "duel" && labSession is null && !HotSeat && !duel.GameOver &&
        !ConsoleCapturesInput && !visualReviewPaused && !MotionBusy && !PhaseBusy && !cpuBlocked && queuedDuel?.IsBusy != true &&
        CanPlayTurn && CanPlayMainOrBattle && CpuDuelController.PendingOwner(duel) is null && duel.PendingEndDiscards == 0 &&
        queuedDuel?.PendingDecision is null && duel.PendingCardChoice is null && !GraveyardBrowseOpen &&
        yesNoDialog is null && positionDialog is null && coinCallDialog is null && !choosingTributes && !choosingEquip &&
        queuedEquipChoice is null && banishSummonChoice is null && ritualBoardChoice is null;

    static bool OverOwnDeck => Hit(ToRectangle(NativeDuelLayout.DeckBounds(true)));

    /// <summary>The first click was given and the mouse is still on the Deck: the cursor says "Surrender".</summary>
    static bool surrenderArmed;

    static void ReadSurrender()
    {
        if (!CanSurrender || !OverOwnDeck || PileEffectUnderPointer() is not null) { surrenderArmed = false; return; }
        if (!PointerPressed(MouseButton.Left) || !LoadDialogResources()) return;
        if (!surrenderArmed) { surrenderArmed = true; return; }
        surrenderArmed = false;
        var asked = duel;
        ShowYesNoDialog(("surrender", duel.Turn), "Do you surrender ?", () => ReferenceEquals(duel, asked) && !duel.GameOver, yes =>
        {
            if (!yes) return;
            // In a Match it loses this duel only, as in the original; alone, the duel is left without a result.
            if (liveMatch is null) LeaveDuel("duel-menu");
            else duel.Submit(new SurrenderIntent(), out message);
        });
    }

    /// <summary>Escape still closes a replay, a development duel, and one that cannot go on: a fault, or a lost connection.</summary>
    static bool EscapeLeavesDuel => labSession is not null || HotSeat || cpuBlocked || watching is not null ||
        online is { Client: var client, Connection: var connection } &&
            (client is null || client.State != MatchClientState.Playing || connection.Failure is not null);

    /// <summary>Leaves without a result: no star is won or lost. Online, the server gives the match to the opponent.</summary>
    static void LeaveDuel(string next)
    {
        joeyDuelCounts = false;
        (liveMatch, matchBoard, watching, duelRecorder) = (null, null, null, null);
        fixedViewPlayer = null;
        if (demoPlayer is not null) titleMenu.Open(duel: false); // the wait for the next demonstration starts over
        demoPlayer = null;
        LeaveOriginalReplay();
        StopLiveActivationReaction();
        StopSideReactions();
        LeaveOnline();
        screen = next;
    }
}
