using System.Numerics;
using YAMI.Core;
using YAMI.LookAndFeel;
using Raylib_cs;

// U7: controls shared by the screens outside the duel.
static partial class Game
{
    static Font UiFont => duelTheme.DialogTextFont() ?? Raylib.GetFontDefault();
    static float UiTextWidth(string text) => TextWidth(UiFont, text, NativeDialogText.FontSize, 0);
    static void UiText(string text, float x, float y, Color color) =>
        DrawTextAt(UiFont, text, new(MathF.Round(x), MathF.Round(y)), NativeDialogText.FontSize, 0, color);

    /// <summary>A message for the player in a dark box, centred on <paramref name="centerX"/>.</summary>
    static void UiMessage(string text, int centerX, int top)
    {
        var lines = new List<string> { "" };
        foreach (string word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            string longer = lines[^1].Length == 0 ? word : lines[^1] + " " + word;
            if (UiTextWidth(longer) <= 500) lines[^1] = longer; else lines.Add(word);
        }
        float width = lines.Max(UiTextWidth) + 24;
        var box = new Rectangle(MathF.Round(centerX - width / 2), top, width, lines.Count * 20 + 14);
        Raylib.DrawRectangleRec(box, new Color(16, 20, 28, 235));
        Raylib.DrawRectangleLinesEx(box, 1, Gold);
        for (int i = 0; i < lines.Count; i++) UiText(lines[i], box.X + 12, box.Y + 8 + i * 20, Color.White);
    }

    static bool KeyTyped(KeyboardKey key) => Raylib.IsKeyPressed(key) || Raylib.IsKeyPressedRepeat(key);

    /// <summary>Draws a one-line field and applies the keyboard and mouse to it; it always has the focus, but for the arrows (<see cref="ReadControls"/>).</summary>
    /// <returns>True when the text changed.</returns>
    static bool TextField(TextFieldModel field, Rectangle box, string hint)
    {
        string before = field.Text;
        bool control = Raylib.IsKeyDown(KeyboardKey.LeftControl) || Raylib.IsKeyDown(KeyboardKey.RightControl);
        int code;
        while ((code = Raylib.GetCharPressed()) > 0)
            if (!control) field.Insert(char.ConvertFromUtf32(code));
        if (control && Raylib.IsKeyPressed(KeyboardKey.V)) field.Insert(Raylib.GetClipboardText_() ?? "");
        if (KeyTyped(KeyboardKey.Backspace)) field.Backspace(word: control);
        if (KeyTyped(KeyboardKey.Delete)) field.Delete();
        if (fieldEditing && KeyTyped(KeyboardKey.Left)) field.Move(-1);
        if (fieldEditing && KeyTyped(KeyboardKey.Right)) field.Move(1);
        if (Raylib.IsKeyPressed(KeyboardKey.Home)) field.MoveTo(0);
        if (Raylib.IsKeyPressed(KeyboardKey.End)) field.MoveTo(field.Text.Length);

        Raylib.DrawRectangleRec(box, new Color(24, 26, 34, 235));
        Raylib.DrawRectangleLinesEx(box, 1, Gold);
        const int margin = 7;
        float left = box.X + margin, width = box.Width - 2 * margin, y = box.Y + (box.Height - NativeDialogText.FontSize) / 2;
        // Long text scrolls so that the caret stays inside the box.
        float caret = UiTextWidth(field.Text[..field.Caret]);
        float scroll = Math.Max(0, caret - width + 2);
        if (Raylib.IsMouseButtonPressed(MouseButton.Left) && Raylib.CheckCollisionPointRec(mouse, box))
        {
            float at = mouse.X - left + scroll;
            fieldEditing = true;
            field.MoveTo(Enumerable.Range(0, field.Text.Length + 1).MinBy(i => Math.Abs(UiTextWidth(field.Text[..i]) - at)));
            caret = UiTextWidth(field.Text[..field.Caret]);
        }
        BeginLogicalScissor((int)left, (int)box.Y, (int)width + 2, (int)box.Height);
        if (field.Text.Length == 0) UiText(hint, left + 4, y, new Color(140, 146, 158, 255));
        else UiText(field.Text, left - scroll, y, Color.White);
        if (Raylib.GetTime() % 1.0 < 0.55)
            Raylib.DrawRectangleRec(new(MathF.Round(left + caret - scroll), y, 1, NativeDialogText.FontSize), Color.White);
        Raylib.EndScissorMode();
        if (field.Text != before) fieldEditing = true;
        (fieldShown, fieldFilled) = (true, field.Text.Length > 0);
        return field.Text != before;
    }

    /// <summary>A field that does not take the keyboard now: a window is over it.</summary>
    static void DrawIdleField(string text, Rectangle box)
    {
        Raylib.DrawRectangleRec(box, new Color(24, 26, 34, 235));
        Raylib.DrawRectangleLinesEx(box, 1, Gold);
        BeginLogicalScissor((int)box.X + 7, (int)box.Y, (int)box.Width - 14, (int)box.Height);
        UiText(text, box.X + 7, box.Y + (box.Height - NativeDialogText.FontSize) / 2, Color.White);
        Raylib.EndScissorMode();
    }

    static readonly Dictionary<ushort, double> loadingSince = [];

    /// <summary>A card image, with a small spinner over it while its high-definition face is loading. The original image
    /// is always there at once: the DAT gives fifty of them in about a millisecond.</summary>
    static void DrawLoadingArtwork(Card card, int x, int y, int width, int height)
    {
        DrawArtwork(card, x, y, width, height);
        if (ActiveCardFaces?.IsLoading(card) != true) { loadingSince.Remove(card.Id); return; }
        double now = Raylib.GetTime();
        if (!loadingSince.TryGetValue(card.Id, out double since)) loadingSince[card.Id] = since = now;
        if (now - since < 0.12) return; // most faces arrive before a spinner would be anything but a flicker
        var center = new Vector2(x + width / 2f, y + height / 2f);
        float radius = Math.Clamp(width / 6f, 7, 14), start = (float)(now * 360 % 360);
        Raylib.DrawCircleV(center, radius + 4, new Color(0, 0, 0, 150));
        Raylib.DrawRing(center, radius - 2.5f, radius, 0, 360, 32, new Color(255, 255, 255, 60));
        Raylib.DrawRing(center, radius - 2.5f, radius, start, start + 100, 16, Color.White);
    }
}
