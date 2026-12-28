using YAMI.Core;
using YAMI.LookAndFeel;
using YAMI.LookAndFeel.Enhanced.Text;
using Raylib_cs;
using System.Numerics;

// The strips of the title screen (NativeTitleMenu): the main menu and, after DUEL, SINGLE DUEL, MATCH DUEL, DUELIST Lv. (the
// plaque of the stars, not a button), REPLAY MODE and 2-PLAYER DUEL.
static partial class Game
{
    static readonly NativeTitleMenu titleMenu = new();
    static readonly PresentationTickClock titleMenuClock = new();

    static Texture2D TitleMenuStrip(bool duelStrip, int frame) => graphics.Texture($@"j\title\menu_e_{(duelStrip ? "d_" : "")}ani{frame}.bmp");

    /// <summary>Draws the title screen and takes the click; the button to act on, once it has blinked, or -1.</summary>
    static int DrawTitleMenu(MenuResources menu, bool duelStrip)
    {
        if (titleMenu.Duel != duelStrip) titleMenu.Open(duelStrip); // back from another screen
        bool click = ButtonPressed(MouseButton.Left);
        int chosen = titleMenu.Advance(titleMenuClock.Advance(TimeSpan.FromSeconds(Math.Min(Raylib.GetFrameTime(), 0.25)), presentation.Style));
        // Not in the original: a second click, or a style without animations, does not wait for the blinking.
        if (chosen < 0 && titleMenu.Now == NativeTitleMenu.Stage.Chosen && (click || !presentation.Style.PlayAnimations)) (chosen, click) = (titleMenu.Finish(), false);
        if (titleMenu.Now == NativeTitleMenu.Stage.Switching && !presentation.Style.PlayAnimations) titleMenu.Open(duelStrip);

        Raylib.DrawTexture(graphics.Texture(MenuResources.Background), 0, 0, Color.White);
        DrawOtherGames();
        DrawVersion();
        if (!duelStrip && chosen < 0 && !click && DemonstrationDue()) { StartDemonstration(); return -1; }
        if (titleMenu.Now == NativeTitleMenu.Stage.Open)
            for (int row = 0; row < 5; row++)
                if (!duelStrip || row != DuelistLevelRow) Focusable(new(menu.Buttons.X, menu.Buttons.Y + row * MenuResources.ButtonHeight, MenuResources.ButtonWidth, MenuResources.ButtonHeight));
        int hover = menu.Hit(mouse.X, mouse.Y);
        if (duelStrip && hover == DuelistLevelRow) hover = -1;
        if (titleMenu.Now == NativeTitleMenu.Stage.Switching)
        {
            Strip(!duelStrip, 0x100 - titleMenu.SwitchWeight);
            Strip(duelStrip, titleMenu.SwitchWeight);
            return chosen;
        }
        for (int row = 0; row < 5; row++)
            Raylib.DrawTextureRec(TitleMenuStrip(duelStrip, titleMenu.Frame(row, hover == row)), new Rectangle(0, row * MenuResources.ButtonHeight, MenuResources.ButtonWidth, MenuResources.ButtonHeight),
                new Vector2(menu.Buttons.X, menu.Buttons.Y + row * MenuResources.ButtonHeight), Color.White);
        if (duelStrip) DrawDuelistLevel();
        if (click && chosen < 0 && hover >= 0 && titleMenu.Now != NativeTitleMenu.Stage.Chosen)
        {
            PlayDuelSound(DuelSoundCue.Decide);
            if (duelStrip) starChange = 0; // the original keeps the notice until the next choice (0048A76D)
            titleMenu.Choose(hover);
        }
        return chosen;

        void Strip(bool ofDuel, int weight) =>
            Raylib.DrawTexture(TitleMenuStrip(ofDuel, 0), menu.Buttons.X, menu.Buttons.Y, new Color(255, 255, 255, Math.Min(255, weight)));
    }

    /// <summary>The other games whose files were found, in the letters of a card's name: who can be played against besides Joey.</summary>
    static void DrawOtherGames()
    {
        const int size = 24, left = 14, bottom = 590;
        var font = duelTheme.Fine?.Invoke(TextFace.Name, size) ?? duelTheme.ReadingFont(bold: true) ?? Raylib.GetFontDefault();
        float y = bottom - size * otherOpponents.Count;
        foreach (var other in otherOpponents.Values)
        {
            DrawOverFence(font, $"+ {other.Character.Game}", new(left, y), size);
            y += size;
        }
    }

    static readonly string VersionShown = "v" + typeof(Duel).Assembly.GetName().Version?.ToString(3);

    /// <summary>Not in the original: which build this is, in the upper corner (the lower one has the copyright line).</summary>
    static void DrawVersion()
    {
        const int size = 18, right = 788, top = 8;
        var font = duelTheme.ReadingFont(bold: true) ?? Raylib.GetFontDefault();
        DrawOverFence(font, VersionShown, new(right - TextWidth(font, VersionShown, size, 0.5f), top), size);
    }

    /// <summary>Over the wire fence an outline all around keeps the words readable.</summary>
    static void DrawOverFence(Font font, string words, Vector2 at, int size)
    {
        for (int x = -2; x <= 2; x++)
            for (int y = -2; y <= 2; y++)
                if (x * x + y * y is > 0 and <= 5) DrawTextAt(font, words, at + new Vector2(x, y), size, 0.5f, new Color(20, 14, 10, 90));
        DrawTextAt(font, words, at, size, 0.5f, Color.White);
    }
}
