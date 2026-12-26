using System.Numerics;
using YAMI.Core;
using YAMI.LookAndFeel;
using Raylib_cs;

/// <summary>
/// Keyboard and gamepad. As in the original (key table at 004797E0), the arrows only take the pointer from one thing to the next, and
/// the keys that confirm and cancel are the left and the right mouse button: everything answers as if pointed at and clicked.
/// The original: arrows or keypad 8 4 6 2, Enter, Esc or keypad 0 (right button), Tab or keypad 7 (next action of a card); a gamepad's
/// directions and its buttons 5 and 6. Backspace is ours (maintainer, 24/12/2026).
/// </summary>
static partial class Game
{
    readonly record struct ButtonState(bool Pressed, bool Down, bool Released);

    static ButtonState confirmControl, cancelControl;
    /// <summary>Esc in a duel, or Start: asks about the phase even over a card (<see cref="ReadPhaseQuestion"/>).</summary>
    static bool phaseControl;
    /// <summary>The arrow of this frame: pressed, or repeated while held.</summary>
    static PointerDirection? arrowControl;
    static PointerDirection? arrowHeld;
    static double arrowRepeatAt;
    const double ArrowFirstRepeat = 0.4, ArrowRepeat = 0.11;
    const float StickPushed = 0.6f;

    /// <summary>The keys or the gamepad were used after the mouse: then the game may take the pointer to a choice by itself (0047FC80).</summary>
    static bool PointerByKeys { get; set; }
    static bool pointerWarped;
    static Vector2 pointerSeen;

    static bool ConfirmPressed => confirmControl.Pressed;
    static bool ArrowPressed(PointerDirection direction) => arrowControl == direction;

    static bool ButtonPressed(MouseButton button) => Raylib.IsMouseButtonPressed(button) || Control(button).Pressed;
    static bool ButtonDown(MouseButton button) => Raylib.IsMouseButtonDown(button) || Control(button).Down;
    static bool ButtonReleased(MouseButton button) => Raylib.IsMouseButtonReleased(button) || Control(button).Released;
    static ButtonState Control(MouseButton button) => button switch { MouseButton.Left => confirmControl, MouseButton.Right => cancelControl, _ => default };

    static ButtonState Keys(params ReadOnlySpan<KeyboardKey> keys)
    {
        bool pressed = false, down = false, released = false;
        foreach (var key in keys)
            (pressed, down, released) = (pressed || Raylib.IsKeyPressed(key), down || Raylib.IsKeyDown(key), released || Raylib.IsKeyReleased(key));
        return new(pressed, down, released);
    }

    static ButtonState Gamepad(GamepadButton button)
    {
        bool pressed = false, down = false, released = false;
        if (Raylib.IsWindowFocused())
            for (int pad = 0; pad < 4; pad++)
                if (Raylib.IsGamepadAvailable(pad))
                    (pressed, down, released) = (pressed || Raylib.IsGamepadButtonPressed(pad, button), down || Raylib.IsGamepadButtonDown(pad, button), released || Raylib.IsGamepadButtonReleased(pad, button));
        return new(pressed, down, released);
    }

    static ButtonState Any(ButtonState a, ButtonState b) => new(a.Pressed || b.Pressed, a.Down || b.Down, a.Released || b.Released);

    static bool AnyGamepadButton()
    {
        foreach (var button in new[] { GamepadButton.RightFaceDown, GamepadButton.RightFaceRight, GamepadButton.MiddleRight })
            if (Gamepad(button).Pressed) return true;
        return arrowControl is not null;
    }

    /// <summary>Once per frame, after the pointer was read.</summary>
    static void ReadControls()
    {
        arrowControl = null;
        phaseControl = false;
        var hand = Raylib.GetMousePosition();
        if (!pointerWarped && !pointerGlide.Active && Vector2.Distance(hand, pointerSeen) > 1 || Raylib.IsMouseButtonPressed(MouseButton.Left)) PointerByKeys = false;
        (pointerSeen, pointerWarped) = (hand, false);
        if (ConsoleCapturesInput) { (confirmControl, cancelControl, arrowHeld) = (default, default, null); fieldShown = false; return; }
        bool names = screen == "two-player", typing = fieldShown && fieldEditing, inDuel = screen is "duel" or "janken";
        // A field that was just emptied keeps Backspace for a moment: the last of many presses must not leave the screen.
        if (fieldShown && fieldFilled) backspaceFreeAt = Raylib.GetTime() + 0.6;
        bool backspace = !names && !(fieldShown && (fieldFilled || Raylib.GetTime() < backspaceFreeAt));
        bool escape = screen == "duel" && !EscapeLeavesDuel && !WatchingReplay;

        confirmControl = Any(typing ? default : Keys(KeyboardKey.Enter, KeyboardKey.KpEnter), Gamepad(GamepadButton.RightFaceDown));
        cancelControl = Any(Any(backspace ? Keys(KeyboardKey.Backspace) : default, inDuel ? Keys(KeyboardKey.Kp0) : default),
            Any(escape ? Keys(KeyboardKey.Escape) : default, Gamepad(GamepadButton.RightFaceRight)));
        phaseControl = escape && Raylib.IsKeyPressed(KeyboardKey.Escape) || Gamepad(GamepadButton.MiddleRight).Pressed;

        var (held, fresh) = HeldArrow(sideways: !typing && !(names && twoPlayer?.State == NativeTwoPlayerScene.Phase.Name), keypad: inDuel);
        double now = Raylib.GetTime();
        if (held is null) arrowHeld = null;
        else if (fresh || held != arrowHeld) (arrowControl, arrowHeld, arrowRepeatAt) = (held, held, now + ArrowFirstRepeat);
        else if (now >= arrowRepeatAt) (arrowControl, arrowRepeatAt) = (held, now + ArrowRepeat);
        if (held is PointerDirection.Up or PointerDirection.Down || confirmControl.Pressed) fieldEditing = false;
        if (arrowControl is not null || confirmControl.Pressed || cancelControl.Pressed) PointerByKeys = true;
        // What is confirmed is what the arrow went to, even while the pointer is still on its way.
        if (confirmControl.Pressed && pointerGlide.Active) FinishPointerGlide();

        fieldShown = false; // set again by the field drawn in this frame
        MoveScreenFocus();
    }

    static (PointerDirection? Held, bool Fresh) HeldArrow(bool sideways, bool keypad)
    {
        (PointerDirection? Held, bool Fresh) result = default;
        void Read(PointerDirection direction, KeyboardKey key, KeyboardKey onKeypad, GamepadButton button, GamepadAxis axis, int sign)
        {
            bool keys = sideways || direction is PointerDirection.Up or PointerDirection.Down;
            var state = Any(Any(keys ? Keys(key) : default, keypad ? Keys(onKeypad) : default), Gamepad(button));
            bool pushed = state.Down;
            if (Raylib.IsWindowFocused())
                for (int pad = 0; pad < 4 && !pushed; pad++)
                    pushed = Raylib.IsGamepadAvailable(pad) && Raylib.GetGamepadAxisMovement(pad, axis) * sign > StickPushed;
            // A key pressed and let go within one frame still counts.
            if (state.Pressed) result = (direction, true);
            else if (pushed && !result.Fresh && (result.Held is null || direction == arrowHeld)) result = (direction, false);
        }
        Read(PointerDirection.Up, KeyboardKey.Up, KeyboardKey.Kp8, GamepadButton.LeftFaceUp, GamepadAxis.LeftY, -1);
        Read(PointerDirection.Down, KeyboardKey.Down, KeyboardKey.Kp2, GamepadButton.LeftFaceDown, GamepadAxis.LeftY, 1);
        Read(PointerDirection.Left, KeyboardKey.Left, KeyboardKey.Kp4, GamepadButton.LeftFaceLeft, GamepadAxis.LeftX, -1);
        Read(PointerDirection.Right, KeyboardKey.Right, KeyboardKey.Kp6, GamepadButton.LeftFaceRight, GamepadAxis.LeftX, 1);
        return result;
    }

    // ------------------------------------------------------------------ text fields and the arrows

    /// <summary>A field was drawn in the last frame; it has text; and it was typed in or clicked after the arrows were last used up or down.</summary>
    static bool fieldShown, fieldFilled, fieldEditing;
    static double backspaceFreeAt;

    // ------------------------------------------------------------------ the screens outside the duel

    sealed record FocusTarget(DirectionalFocus.Area Area, Func<PointerDirection, bool>? Edge);

    static List<FocusTarget> focusTargets = [], focusDrawn = [];
    static float focusReach = DirectionalFocus.DefaultReach;

    /// <summary>Something that can be pressed, drawn in this frame: the arrows stop at it in the next one.</summary>
    /// <param name="edge">In a list that scrolls: what an arrow does at its first or last line; true when it did something.</param>
    static void Focusable(Rectangle area, Func<PointerDirection, bool>? edge = null) => focusDrawn.Add(new(new(area.X, area.Y, area.Width, area.Height), edge));

    static bool PointerOnTarget => focusTargets.Any(target => target.Area.Contains(mouse.X, mouse.Y));

    static void MoveScreenFocus()
    {
        (focusTargets, focusDrawn) = (focusDrawn, focusTargets);
        focusDrawn.Clear();
        float reach = focusReach;
        focusReach = DirectionalFocus.DefaultReach;
        // The table, the two-player screen and rock-paper-scissors have the original's own arrows; a list of cards over the table has these up and down.
        bool sideways = arrowControl is PointerDirection.Left or PointerDirection.Right;
        if (focusTargets.Count == 0 || screen is "two-player" or "janken" || screen == "duel" && deckDialog is null && (!ListWindowOpen || sideways)) return;
        if (arrowControl is null && !confirmControl.Pressed) return;
        var pointer = new Vector2(mouse.X, mouse.Y);
        if (pointerGlide.Active) pointer = new(pointerGlide.Target.X, pointerGlide.Target.Y);
        int on = focusTargets.FindLastIndex(target => target.Area.Contains(pointer.X, pointer.Y));
        var areas = focusTargets.Select(target => target.Area).ToList();
        if (on < 0)
        {
            // Nothing is pointed at: the first press only takes the pointer to something, as in the title menu of the original (00488F50).
            if (confirmControl.Pressed && screen == "duel") return;
            int first = screen is "menu" or "duel-menu" ? 0
                : arrowControl is { } towards && DirectionalFocus.Next(areas, new(pointer.X, pointer.Y, 0, 0), towards, reach) is >= 0 and var ahead ? ahead
                : DirectionalFocus.Nearest(areas, pointer.X, pointer.Y);
            confirmControl = confirmControl with { Pressed = false };
            GoTo(first);
            return;
        }
        if (arrowControl is not { } arrow) return;
        int next = DirectionalFocus.Next(areas, areas[on], arrow, reach);
        if (focusTargets[on].Edge is { } edge && arrow is PointerDirection.Up or PointerDirection.Down &&
            (next < 0 || focusTargets[next].Edge is null) && edge(arrow)) { PlayDuelSound(DuelSoundCue.Cursor); return; }
        if (next >= 0) GoTo(next);

        void GoTo(int index)
        {
            var area = areas[index];
            PlayDuelSound(DuelSoundCue.Cursor);
            GlidePointer((int)(area.X + area.Width / 2), (int)(area.Y + area.Height / 2));
        }
    }

    // ------------------------------------------------------------------ the table

    static DuelSpot duelSpot = new(true, NativeDuelKeyboard.Monsters, 0);
    static Vector2? duelSpotPointer;

    /// <summary>A window that has its own arrows is over the table.</summary>
    static bool DuelWindowOpen => yesNoDialog is not null || positionDialog is not null || coinCallDialog is not null || iconChoiceDialog is not null ||
        deckDialog is not null || GraveyardBrowseOpen || ListWindowOpen;

    static int listWindowFrames;
    /// <summary>A list of cards was drawn over the table in the last frame.</summary>
    static bool ListWindowOpen => listWindowFrames > 0;

    /// <summary>005AA490. The table's own coordinates.</summary>
    static void ReadTableArrows()
    {
        if (arrowControl is not { } arrow || DuelWindowOpen || duel.GameOver) return;
        var at = CurrentDuelSpot();
        int count = VisibleHand(at.Near ? ViewPlayer : 1 - ViewPlayer).Count;
        float across = SpotPointer(at).X;
        if (NativeDuelKeyboard.Move(at, arrow, count, (near, region) =>
            {
                int cards = region == NativeDuelKeyboard.Hand ? VisibleHand(near ? ViewPlayer : 1 - ViewPlayer).Count : NativeDuelLayout.MonsterSlots;
                return cards == 0 ? 0 : Enumerable.Range(0, cards).MinBy(index => Math.Abs(SpotPointer(new(near, region, index)).X - across));
            }) is not { } next) return;
        var target = SpotPointer(next);
        (duelSpot, duelSpotPointer) = (next, target);
        PlayDuelSound(DuelSoundCue.Cursor);
        GlidePointer((int)target.X, (int)target.Y);
    }

    /// <summary>Where the arrows left the pointer, or else what it is over (0045C3F0); between the zones, the last place stays.</summary>
    static DuelSpot CurrentDuelSpot()
    {
        if (duelSpotPointer is { } left && (pointerGlide.Active || Vector2.Distance(left, mouse) <= 3)) return duelSpot;
        duelSpotPointer = null;
        if (hoverHand >= 0) return duelSpot = new(true, NativeDuelKeyboard.Hand, hoverHand);
        int far = VisibleHand(1 - ViewPlayer).Count;
        for (int index = far - 1; index >= 0; index--)
            if (Hit(CpuHandBounds(index, far))) return duelSpot = new(false, NativeDuelKeyboard.Hand, index);
        var spots = from near in new[] { true, false }
                    from region in new[] { NativeDuelKeyboard.Monsters, NativeDuelKeyboard.Spells, NativeDuelKeyboard.FieldSpell, NativeDuelKeyboard.FusionDeck, NativeDuelKeyboard.Deck, NativeDuelKeyboard.Graveyard, NativeDuelKeyboard.Banished }
                    from index in Enumerable.Range(0, region is NativeDuelKeyboard.Monsters or NativeDuelKeyboard.Spells ? NativeDuelLayout.MonsterSlots : 1)
                    select new DuelSpot(near, region, index);
        var nearest = spots.MinBy(spot => Vector2.Distance(SpotPointer(spot), mouse));
        if (Vector2.Distance(SpotPointer(nearest), mouse) < 60) duelSpot = nearest;
        return duelSpot;
    }

    /// <summary>0045C140: the middle of the card or pile; in a hand, a quarter of a card off it towards the table's far or near corner (005BF1C0).</summary>
    static Vector2 SpotPointer(DuelSpot spot)
    {
        int side = spot.Near ? ViewPlayer : 1 - ViewPlayer;
        static Vector2 Middle(Rectangle area) => new(MathF.Floor(area.X + area.Width / 2), MathF.Floor(area.Y + area.Height / 2));
        switch (spot.Region)
        {
            case NativeDuelKeyboard.Monsters: return Middle(ZoneBounds(side, spot.Index, spell: false));
            case NativeDuelKeyboard.Spells: return Middle(ZoneBounds(side, spot.Index, spell: true));
            case NativeDuelKeyboard.FieldSpell: return Middle(FieldZoneBounds(side));
            case NativeDuelKeyboard.FusionDeck: return Middle(ToRectangle(NativeDuelLayout.FusionDeckBounds(spot.Near)));
            case NativeDuelKeyboard.Deck: return Middle(ToRectangle(NativeDuelLayout.DeckBounds(spot.Near)));
            case NativeDuelKeyboard.Graveyard: return Middle(ToRectangle(NativeDuelLayout.GraveBounds(spot.Near)));
            case NativeDuelKeyboard.Banished: return Middle(BanishedPileBounds(spot.Near));
            default:
                int count = Math.Max(1, VisibleHand(side).Count);
                var card = ToRectangle(handLayouts[side].Bounds(Math.Clamp(spot.Index, 0, count - 1), count, 0));
                float quarterX = MathF.Floor(card.Width / 4), quarterY = MathF.Floor(card.Height / 4);
                return Middle(card) + (spot.Near ? new Vector2(-quarterX, -quarterY) : new(quarterX - 1, quarterY - 1));
        }
    }

    // ------------------------------------------------------------------ the phase

    /// <summary>What the pointer is over does something with a click, so the right button belongs to it (005B8910).</summary>
    static bool PointsAtAction
    {
        get
        {
            if (NativeDuelCursor.ActionForSprite(ActiveWindowCursorSprite()) is not null) return true;
            for (int player = 0; player < 2; player++)
                if (VisibleGraveCount(player) > 0 && Hit(ToRectangle(NativeDuelLayout.GraveBounds(player == ViewPlayer))) ||
                    duel.Banished(player).Count > 0 && Hit(BanishedPileBounds(player == ViewPlayer))) return true;
            return OverOwnDeck || duel.FusionDeck(ViewPlayer).Count > 0 && Hit(ToRectangle(NativeDuelLayout.FusionDeckBounds(true)));
        }
    }

    /// <summary>
    /// 005A5A40 (Main Phase) and 005A0DD0: the right button over nothing asks where the turn goes: "End your Main Phase?" with three
    /// answers (dlg 0xE5) when a monster could attack, else "End your turn?" (0xE6); in the Battle Phase, dlg 0xDD. Cancelling is the last
    /// answer, "Continue". Esc asks it wherever the pointer is.
    /// </summary>
    static void ReadPhaseQuestion()
    {
        if (!phaseControl && !PointerPressed(MouseButton.Right)) return;
        if (!CanSurrender || attacker >= 0 || !phaseControl && PointsAtAction || !LoadDialogResources() || LoadDialogTable() is not { } table) return;
        var (asked, turn, phase) = (duel, duel.Turn, duel.Phase);
        bool Current() => ReferenceEquals(duel, asked) && !duel.GameOver && duel.Turn == turn && duel.Phase == phase;
        var key = ("phase", turn, phase);
        if (phase == DuelPhase.Battle)
            ShowOptionDialog(key, table[0xDD], 3, 2, Current, pick => Go(pick, DuelPhaseDisplay.Main2));
        else if (duel.CanBeginBattle && Enumerable.Range(0, NativeDuelLayout.MonsterSlots).Any(duel.CouldAttackInBattle))
            ShowOptionDialog(key, table[0xE5], 3, 2, Current, pick => Go(pick, DuelPhaseDisplay.Battle));
        else
            ShowYesNoDialog(key, table[0xE6], Current, yes => { if (yes) TryChooseDuelPhase(DuelPhaseDisplay.End); });

        static void Go(int pick, DuelPhaseDisplay next)
        {
            if (pick < 2) TryChooseDuelPhase(pick == 0 ? next : DuelPhaseDisplay.End);
        }
    }
}
