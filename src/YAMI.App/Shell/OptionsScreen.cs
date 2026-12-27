using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using YAMI.Core;
using YAMI.LookAndFeel;
using Raylib_cs;

/// <summary>How the opponent's character behaves at the table.</summary>
enum JoeyBehavior { Full, NoVoice, NoReactions }

/// <summary>The player's choices (U6), saved in <c>options.json</c> of the user directory. The speed is on the player's
/// scale: 0.5 = normal (Classic, 30 updates/s), 1 = speedy (Fast, 60 updates/s), 1.5 = 90 updates/s.</summary>
sealed record PlayerOptions
{
    public double DuelSpeed { get; init; } = 1;
    public bool Fullscreen { get; init; }

    // The player only chooses between the high definition and the original look, with F4 (maintainer, 27/12/2026). What follows are the parts
    // of that choice, each still possible in the code: not in the Options, and neither read from the file nor written to it.
    /// <summary>High-definition cards and canvas (--enhanced): they load with the game.</summary>
    [JsonIgnore] public bool Enhanced { get; init; } = true;
    /// <summary>V61: draw between updates at the monitor's rate. Unset: in high definition.</summary>
    [JsonIgnore] public bool? SmoothMotion { get; init; }
    /// <summary>E9: cards turn over in perspective. Unset: in high definition.</summary>
    [JsonIgnore] public bool? Turns3D { get; init; }
    /// <summary>E10: light and specks around the cards. Unset: in high definition.</summary>
    [JsonIgnore] public bool? Lights { get; init; }
    /// <summary>E11: the activated card and the battling monsters shown large. Unset: in high definition.</summary>
    [JsonIgnore] public bool? ExtraAnimations { get; init; }
    /// <summary>E7: the opponent's reactions beside the duel instead of stopping it. Unset: in high definition.</summary>
    [JsonIgnore] public bool? ReactionsBeside { get; init; }
    /// <summary>E13: <see cref="DuelLayout.Id"/> of the duel screen. Unset: the look and feel's own.</summary>
    [JsonIgnore] public string? DuelLayout { get; init; }

    /// <summary>E21: the packs, the first winning over the others. Unset, or missing one: it is on, above the rest.</summary>
    public IReadOnlyList<PackChoice>? Packs { get; init; }
    /// <summary>Who the duels against the computer are against: "joey", "kaiba", "yugi" or "random". Unset, or without his files: Joey.</summary>
    public string? Opponent { get; init; }
    public JoeyBehavior Joey { get; init; } = JoeyBehavior.Full;
    /// <summary>The deck of the duels (<see cref="SavedDeck.Id"/>), the last one opened or saved in Deck Construction.</summary>
    public string? Deck { get; init; }
}

// U6: the Options screen. Not the original's: its options are of little use here (maintainer, 21/12/2026).
static partial class Game
{
    static PlayerOptions playerOptions = new();
    static string[] startupArgs = [];
    static readonly double[] duelSpeeds = [0.5, 1, 1.5];
    static readonly JsonSerializerOptions optionsJson = new()
    { WriteIndented = true, PropertyNameCaseInsensitive = true, Converters = { new JsonStringEnumConverter() } };

    static string PlayerOptionsPath => Path.Combine(duelUserDir, "options.json");

    /// <summary>Runs that measure or check must not depend on what the player saved.</summary>
    static bool IgnoresPlayerOptions(string[] args) => args.Any(a => a is "--duel-headless" or "--duel-console" ||
        a.StartsWith("--check-") || a.StartsWith("--review-") || a.StartsWith("--duel-script=") || a.StartsWith("--replay-timing="));

    /// <summary>The saved options, or none to read.</summary>
    static PlayerOptions? ReadPlayerOptions(string[] args)
    {
        if (IgnoresPlayerOptions(args)) return null;
        try
        {
            return File.Exists(PlayerOptionsPath) ? JsonSerializer.Deserialize<PlayerOptions>(File.ReadAllText(PlayerOptionsPath), optionsJson) : null;
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine("[options] cannot read " + PlayerOptionsPath + ": " + ex.Message);
            return null;
        }
    }

    static void LoadPlayerOptions(string[] args)
    {
        startupArgs = args;
        if (IgnoresPlayerOptions(args)) return;
        playerOptions = ReadPlayerOptions(args) ?? new();
        if (!duelSpeeds.Contains(playerOptions.DuelSpeed) || !Enum.IsDefined(playerOptions.Joey))
        {
            Console.Error.WriteLine("[options] unknown value in " + PlayerOptionsPath + "; using the defaults.");
            playerOptions = new() { Fullscreen = playerOptions.Fullscreen };
        }
        ApplyPlayerOptions();
    }

    static void ChangePlayerOptions(PlayerOptions options, bool applyStyle = true)
    {
        playerOptions = options;
        if (applyStyle) ApplyPlayerOptions();
        SavePlayerOptions();
    }

    static void SavePlayerOptions()
    {
        if (IgnoresPlayerOptions(startupArgs)) return;
        try
        {
            Directory.CreateDirectory(duelUserDir);
            File.WriteAllText(PlayerOptionsPath, JsonSerializer.Serialize(playerOptions, optionsJson));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        { Console.Error.WriteLine("[options] cannot save " + PlayerOptionsPath + ": " + ex.Message); }
    }

    /// <summary>The command line wins over the saved options, for that run only.</summary>
    static void ApplyPlayerOptions()
    {
        presentation.SetStyle(SelectPresentationStyle(startupArgs, playerOptions));
        aiReactionsDisabled = startupArgs.Contains("--disable-ai-reactions") || playerOptions.Joey == JoeyBehavior.NoReactions;
    }

    static void ApplyFullscreen()
    {
        if (Raylib.IsWindowState(ConfigFlags.BorderlessWindowMode) == playerOptions.Fullscreen) return;
        Raylib.ToggleBorderlessWindowed();
        // raylib also keeps this window above all others, which on Windows hides the one Alt+Tab goes to.
        if (OperatingSystem.IsWindows()) Raylib.ClearWindowState(ConfigFlags.TopmostWindow);
    }

    /// <summary>F11, on any screen. The style is left alone: during a duel, SetStyle would clear the cue in progress.</summary>
    static void ToggleFullscreen()
    {
        playerOptions = playerOptions with { Fullscreen = !playerOptions.Fullscreen };
        SavePlayerOptions();
        ApplyFullscreen();
    }

    static void DrawOptions()
    {
        Raylib.DrawTexture(graphics.Texture(MenuResources.Background), 0, 0, Color.White);
        if (graphics.Menu is { } menu) // the title is the menu's own OPTIONS plank
            Raylib.DrawTextureRec(graphics.Texture(MenuResources.Highlight), new Rectangle(0, 150, 400, 50),
                new Vector2(menu.Buttons.X, 312), Color.White);
        Raylib.DrawRectangle(65, 366, 670, 226, new Color(16, 20, 28, 215));

        if (packsOpen) { DrawPacks(); return; }
        focusReach = 600; // the next line, however far aside its choices are
        var options = playerOptions;
        var dim = new Color(170, 176, 186, 255);
        OptionRow(380, "Duel speed", ["0.5x (normal)", "1x (speedy)", "1.5x"], Array.IndexOf(duelSpeeds, options.DuelSpeed),
            pick => options = options with { DuelSpeed = duelSpeeds[pick] });
        var opponents = OpponentChoices;
        OptionRow(412, "Opponent", [.. opponents.Select(choice => choice.Name)], Math.Max(0, opponents.ToList().FindIndex(choice => choice.Id == options.Opponent)),
            pick => options = options with { Opponent = opponents[pick].Id });
        if (opponents.Count == 1) UiText("Kaiba and Yugi: put their games beside Joey's", 360, 413, dim);
        OptionRow(444, "Behaviour", ["Full", "No voice", "No reactions"], (int)options.Joey,
            pick => options = options with { Joey = (JoeyBehavior)pick });
        int packsOn = ArrangedPacks.Count(choice => choice.On && InstalledPacks.Any(pack => pack.Pack is not null && pack.Id.Equals(choice.Id, StringComparison.OrdinalIgnoreCase)));
        OptionRow(476, "Packs", [InstalledPacks.Count == 0 ? "None installed" : $"{packsOn} of {InstalledPacks.Count} on"], -1, _ => packsOpen = true);
        if (PacksWaitForStart) UiText("from the next start", 550, 477, Gold);
        OptionRow(508, "Full screen (F11)", ["Off", "On"], options.Fullscreen ? 1 : 0,
            pick => options = options with { Fullscreen = pick == 1 });
        if (enhanced is not null) UiText(enhancedView ? "F4: see the game as the original" : "F4: back to high definition", 110, 569, dim);
        UiText("Right click or Backspace: back", 500, 569, dim);

        if (options != playerOptions)
        {
            PlayDuelSound(DuelSoundCue.Decide);
            ChangePlayerOptions(options);
            ApplyFullscreen();
        }
        if (ButtonPressed(MouseButton.Right)) ReturnToMenu();
    }

    static void OptionRow(int y, string label, string[] choices, int current, Action<int> pick)
    {
        UiText(label, 110, y, Color.White);
        int x = 300;
        for (int i = 0; i < choices.Length; i++)
        {
            int width = (int)UiTextWidth(choices[i]) + 12;
            var box = new Rectangle(x, y, width, 19);
            Focusable(box);
            bool hover = Raylib.CheckCollisionPointRec(mouse, box);
            if (i == current) Raylib.DrawRectangleRec(box, Gold);
            else if (hover || current < 0) Raylib.DrawRectangleRec(box, hover ? new Color(80, 92, 110, 255) : new Color(46, 54, 68, 255));
            UiText(choices[i], x + 6, y, i == current ? new Color(24, 20, 10, 255) : Color.White);
            if (hover && i != current && PointerPressed(MouseButton.Left)) pick(i);
            x += width + 4;
        }
    }
}
