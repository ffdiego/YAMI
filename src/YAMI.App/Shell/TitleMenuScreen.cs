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

    // False while another scene is on the screen; its return plays the entrance again (0048A3EF).
    static bool titleOnScreen;

    /// <summary>Options and the list of replays lie over the title and do not leave it.</summary>
    static void NoteTitleScreen() => titleOnScreen &= screen is "menu" or "duel-menu" or "options" or "replays";

    /// <summary>The background and the name of the game: a light crosses its plate and its letters, then it takes its colours.</summary>
    static void DrawTitleBackground()
    {
        const int top = NativeTitleMenu.LogoY, plate = NativeTitleMenu.LogoPlateX, letters = NativeTitleMenu.LogoLettersX;
        Raylib.DrawTexture(graphics.Texture(MenuResources.Background), 0, 0, Color.White);
        if (titleMenu.LightLeft(letters: false) is { } overPlate && titleMenu.LightLeft(letters: true) is { } overLetters)
        {
            Raylib.BeginBlendMode(BlendMode.Additive);
            Raylib.DrawTexture(graphics.LightOver(MenuResources.LogoLight, MenuResources.LogoPlate, overPlate), plate + overPlate, top, Color.White);
            Raylib.DrawTexture(graphics.LightOver(MenuResources.LogoLight, MenuResources.LogoLetters, overLetters), letters + overLetters, top, Color.White);
            Raylib.EndBlendMode();
        }
        if (titleMenu.LogoWeight > 0)
            Raylib.DrawTexture(graphics.CornerKeyedBitmapTexture(MenuResources.Logo), plate, top, new Color(255, 255, 255, Math.Min(255, titleMenu.LogoWeight)));
    }

    /// <summary>Draws the title screen and takes the click; the button to act on, once it has blinked, or -1.</summary>
    static int DrawTitleMenu(MenuResources menu, bool duelStrip)
    {
        if (!titleOnScreen)
        {
            titleOnScreen = true;
            titleMenu.Enter(duelStrip);
            titleMenuClock.Reset();
        }
        else if (titleMenu.Duel != duelStrip) titleMenu.Open(duelStrip); // back from the list of replays
        bool click = ButtonPressed(MouseButton.Left);
        // A slow frame, as the first ones are, does not eat the entrance.
        double most = titleMenu.Now == NativeTitleMenu.Stage.Entering ? 0.05 : 0.25;
        int chosen = titleMenu.Advance(titleMenuClock.Advance(TimeSpan.FromSeconds(Math.Min(Raylib.GetFrameTime(), most)), presentation.Style));
        // Not in the original: neither does a click wait for the entrance.
        if (titleMenu.Now == NativeTitleMenu.Stage.Entering && (click || !presentation.Style.PlayAnimations))
        {
            titleMenu.Finish();
            click = false;
        }
        // Not in the original: a second click, or a style without animations, does not wait for the blinking.
        if (chosen < 0 && titleMenu.Now == NativeTitleMenu.Stage.Chosen && (click || !presentation.Style.PlayAnimations)) (chosen, click) = (titleMenu.Finish(), false);
        if (titleMenu.Now == NativeTitleMenu.Stage.Switching && !presentation.Style.PlayAnimations) titleMenu.Open(duelStrip);

        DrawTitleBackground();
        DrawOtherGames();
        DrawVersion();
        if (!duelStrip && chosen < 0 && !click && DemonstrationDue()) { StartDemonstration(); return -1; }
        if (titleMenu.Now == NativeTitleMenu.Stage.Open)
            for (int row = 0; row < 5; row++)
                if (!duelStrip || row != DuelistLevelRow) Focusable(new(menu.Buttons.X, menu.Buttons.Y + row * MenuResources.ButtonHeight, MenuResources.ButtonWidth, MenuResources.ButtonHeight));
        int hover = menu.Hit(mouse.X, mouse.Y);
        if (duelStrip && hover == DuelistLevelRow) hover = -1;
        if (titleMenu.Now == NativeTitleMenu.Stage.Entering)
        {
            if (titleMenu.ButtonsWeight > 0) Strip(duelStrip, titleMenu.ButtonsWeight);
            return chosen;
        }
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
