using YAMI.Core;
using YAMI.LookAndFeel;
using Raylib_cs;

// U4: the EXPORT and IMPORT signs of the original (w_export, w_import, w_overwrite), here for the player's text decks.
static partial class Game
{
    enum DeckDialogKind { Export, Import, Overwrite, Ask, Uneven, LoadReplay, SaveReplay, AskReplay }

    sealed class DeckDialog(DeckDialogKind kind)
    {
        public DeckDialogKind Kind { get; } = kind;
        /// <summary>The decks listed; null is the empty one, "New deck".</summary>
        public IReadOnlyList<SavedDeck?> Decks { get; init; } = [];
        public IReadOnlyList<SavedReplay> Replays { get; init; } = [];
        public int Selected { get; set; } = -1;
        public int Scroll { get; set; }
        public double LastClick { get; set; } = -1;
        public string Text { get; init; } = "";
        public Action? Yes { get; init; }
        public Action? No { get; init; }
        /// <summary>The click that opened it is not a click on it.</summary>
        public bool Fresh { get; set; } = true;
    }

    static DeckDialog? deckDialog;
    static int DeckSignX => 226 + (logicalWidth - 800) / 2;
    const int DeckSignY = 150, DeckListRows = 7, DeckListPitch = 15;

    static void OpenDeckFiles(DeckDialogKind kind)
    {
        if (duelDeckChooser is not { } chooser) return;
        PlayDuelSound(DuelSoundCue.Decide);
        var saved = chooser.Library.List();
        if (kind == DeckDialogKind.Export) deckNameField.Set(deckEditor.Name);
        deckDialog = new(kind) { Decks = kind == DeckDialogKind.Export ? [.. saved.Where(deck => !deck.Preset)] : [null, .. saved] };
    }

    static void DrawDeckDialog(DeckDialog dialog)
    {
        bool click = !dialog.Fresh && PointerPressed(MouseButton.Left);
        dialog.Fresh = false;
        if (dialog.Kind == DeckDialogKind.Ask) DrawDeckQuestion(dialog, click);
        else if (dialog.Kind == DeckDialogKind.Overwrite) DrawDeckOverwrite(click);
        else if (dialog.Kind == DeckDialogKind.Uneven) DrawUnevenSwap(click);
        else if (dialog.Kind == DeckDialogKind.AskReplay) DrawReplayQuestion(dialog, click);
        else if (dialog.Kind is DeckDialogKind.LoadReplay or DeckDialogKind.SaveReplay) DrawReplayFiles(dialog, click);
        else DrawDeckFiles(dialog, click);
        // The right button closes the window, never the screen under it.
        if (ButtonPressed(MouseButton.Right) && ReferenceEquals(deckDialog, dialog)) deckDialog = null;
    }

    static bool SignButton(string normal, string lit, int x, int y, bool click)
    {
        var texture = graphics.CornerKeyedBitmapTexture(DeckArt + normal);
        Focusable(new(x, y, texture.Width, texture.Height));
        bool over = Hit(new Rectangle(x, y, texture.Width, texture.Height));
        if (over) Raylib.DrawTexture(graphics.CornerKeyedBitmapTexture(DeckArt + lit), x, y, Color.White);
        return over && click;
    }

    static readonly Color SignInk = new(24, 30, 60, 255);
    const int SignTextSize = NativeDetailPanel.EnglishTextSize;
    static Font SignFont => duelTheme.DetailTextFont(bold: false) ?? Raylib.GetFontDefault();

    /// <summary>The list of a sign: a click picks a line, the wheel, the arrows and PageUp/PageDown scroll.</summary>
    /// <returns>Enter or a double click: the picked line is accepted.</returns>
    static bool DrawSignList(DeckDialog dialog, int count, Func<int, (string Text, Color Ink)> row, bool click, Action<int>? picked = null)
    {
        var list = new Rectangle(DeckSignX + 50, DeckSignY + 71, 220, DeckListRows * DeckListPitch);
        int last = Math.Max(0, count - DeckListRows);
        dialog.Scroll -= Math.Sign(Raylib.GetMouseWheelMove()) * 3;
        if (KeyTyped(KeyboardKey.PageDown)) dialog.Scroll += DeckListRows;
        if (KeyTyped(KeyboardKey.PageUp)) dialog.Scroll -= DeckListRows;
        if (Hit(new Rectangle(DeckSignX + 274, DeckSignY + 66, 22, 24)) && click) dialog.Scroll--;
        if (Hit(new Rectangle(DeckSignX + 274, DeckSignY + 152, 22, 24)) && click) dialog.Scroll++;
        dialog.Scroll = Math.Clamp(dialog.Scroll, 0, last);
        if (last > 0) Raylib.DrawRectangle(DeckSignX + 281, DeckSignY + 91 + dialog.Scroll * 48 / last, 8, 12, new Color(70, 84, 130, 255));

        // Enter accepts what is picked or typed, unless the arrows left the pointer on something: then it presses that.
        bool accept = (Raylib.IsKeyPressed(KeyboardKey.Enter) || Raylib.IsKeyPressed(KeyboardKey.KpEnter)) && (fieldEditing || !PointerOnTarget);
        bool Scroll(PointerDirection arrow)
        {
            int before = dialog.Scroll;
            dialog.Scroll = Math.Clamp(before + (arrow == PointerDirection.Down ? 1 : -1), 0, last);
            return dialog.Scroll != before;
        }
        BeginLogicalScissor((int)list.X, (int)list.Y, (int)list.Width, (int)list.Height);
        for (int shown = 0; shown < DeckListRows && dialog.Scroll + shown < count; shown++)
        {
            int index = dialog.Scroll + shown;
            var line = new Rectangle(list.X, list.Y + shown * DeckListPitch, list.Width, DeckListPitch);
            Focusable(line, Scroll);
            bool over = Hit(line), chosen = index == dialog.Selected;
            if (over || chosen) Raylib.DrawRectangleRec(line, chosen ? new Color(70, 84, 130, 255) : new Color(70, 84, 130, 60));
            var (text, ink) = row(index);
            DrawTextAt(SignFont, text, new(line.X + 3, line.Y), SignTextSize, 0, chosen ? Color.White : ink);
            if (!over || !click) continue;
            double now = Raylib.GetTime();
            if (chosen && (ConfirmPressed || now - dialog.LastClick < 0.4)) accept = true;
            (dialog.Selected, dialog.LastClick) = (index, now);
            picked?.Invoke(index);
        }
        Raylib.EndScissorMode();
        return accept;
    }

    static void DrawDeckFiles(DeckDialog dialog, bool click)
    {
        bool export = dialog.Kind == DeckDialogKind.Export;
        DrawKeyed(export ? "export\\w_export_e.bmp" : "import\\w_import_e.bmp", DeckSignX, DeckSignY);
        Font font = SignFont;
        bool accept = DrawSignList(dialog, dialog.Decks.Count, index => dialog.Decks[index] is { } deck
            ? (deck.Name, deck.Preset ? new Color(110, 60, 20, 255) : SignInk) : ("(New deck)", new Color(110, 60, 20, 255)), click, index =>
        {
            if (export && dialog.Decks[index] is { } deck) deckNameField.Set(deck.Name);
        });

        var field = new Rectangle(DeckSignX + 47, DeckSignY + 184, 250, 21);
        if (export) TextField(deckNameField, field, "Name of the deck");
        else if (dialog.Selected >= 0) DrawTextAt(font, dialog.Decks[dialog.Selected]?.Name ?? "An empty deck", new(field.X + 5, field.Y + 3), SignTextSize, 0, SignInk);

        if (SignButton(export ? "export\\export_e_1_e.bmp" : "import\\import_i_1_e.bmp", export ? "export\\export_e_2_e.bmp" : "import\\import_i_2_e.bmp",
                DeckSignX + 95, DeckSignY + 219, click)) accept = true;
        if (SignButton("export\\cancel_e_1_e.bmp", "export\\cancel_e_2_e.bmp", DeckSignX + 195, DeckSignY + 219, click)) { deckDialog = null; return; }
        if (!accept) return;
        if (export) AskExportDeck();
        else if (dialog.Selected >= 0) AskImportDeck(dialog.Decks[dialog.Selected]);
    }

    static void AskExportDeck()
    {
        string name = deckNameField.Text.Trim();
        if (DeckLibrary.NameProblem(name) is { } problem) { DeckNotice(problem); return; }
        if (duelDeckChooser!.Library.Exists(name) && !name.Equals(deckEditor.Name, StringComparison.OrdinalIgnoreCase))
            deckDialog = new(DeckDialogKind.Overwrite);
        else ExportDeck();
    }

    static void ExportDeck()
    {
        deckDialog = null;
        try
        {
            var saved = duelDeckChooser!.Library.Save(deckNameField.Text, deckEditor.ToFile());
            deckEditor.MarkSaved(saved.Name);
            ChangePlayerOptions(playerOptions with { Deck = saved.Id });
            PlayDuelSound(DuelSoundCue.Decide);
            DeckNotice(deckEditor.Problems() is { Count: > 0 } problems ? $"Saved, but it cannot be played yet. {problems[0]}" : $"{saved.Name} saved. It is your deck now.");
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        { DeckNotice("Not saved: " + ex.Message); }
    }

    static void AskImportDeck(SavedDeck? deck)
    {
        void Import()
        {
            deckDialog = null;
            if (deck is null) deckEditor.Clear();
            else if (OpenSavedDeck(deck) && deckEditor.Problems().Count == 0) DeckNotice($"{deck.Name} is your deck now.");
        }
        if (!deckEditor.Changed) { Import(); return; }
        deckDialog = new(DeckDialogKind.Ask)
        {
            Text = deckEditor.Name.Length > 0 ? $"Save the changes to {deckEditor.Name} first?" : "Save this deck first?",
            Yes = () => OpenDeckFiles(DeckDialogKind.Export),
            No = Import,
        };
    }

    static void DrawDeckOverwrite(bool click)
    {
        const int y = 248;
        int x = DeckSignX + 3;
        Raylib.DrawTexture(graphics.Texture(DeckArt + "overwrite\\w_overwrite_e.bmp"), x, y, Color.White); // green key, not in its corner
        if (SignButton("overwrite\\over_ok_1.bmp", "overwrite\\over_ok_2.bmp", x + 58, y + 60, click)) ExportDeck();
        else if (SignButton("overwrite\\over_cancel_1_e.bmp", "overwrite\\over_cancel_2_e.bmp", x + 177, y + 60, click)) OpenDeckFiles(DeckDialogKind.Export);
    }

    static void DrawDeckQuestion(DeckDialog dialog, bool click)
    {
        var box = new Rectangle(DeckSignX - 16, 240, 380, 96);
        Raylib.DrawRectangleRec(box, new Color(16, 20, 28, 240));
        Raylib.DrawRectangleLinesEx(box, 1, Gold);
        BeginLogicalScissor((int)box.X + 12, 250, 356, 24);
        UiText(dialog.Text, box.X + 14, 252, Color.White);
        Raylib.EndScissorMode();
        (string Caption, Action? Run)[] answers = [("Yes", dialog.Yes), ("No", dialog.No), ("Cancel", null)];
        for (int i = 0; i < answers.Length; i++)
        {
            var button = new Rectangle(box.X + 14 + i * 120, 290, 110, 30);
            Focusable(button);
            bool over = Hit(button);
            Raylib.DrawRectangleRec(button, over ? Gold : new Color(60, 70, 88, 255));
            UiText(answers[i].Caption, button.X + (button.Width - UiTextWidth(answers[i].Caption)) / 2, button.Y + 6, over ? new Color(24, 20, 10, 255) : Color.White);
            if (!over || !click) continue;
            deckDialog = null;
            answers[i].Run?.Invoke();
        }
    }
}
