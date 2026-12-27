using System.Numerics;
using YAMI.Core;
using YAMI.LookAndFeel;
using YAMI.LookAndFeel.Enhanced.CardFaces;
using Raylib_cs;

// E21: the packs of the Enhanced graphics. They are opened when the game starts; the list in the Options says which are used, and in
// which order, from the next start on.
static partial class Game
{
    static List<InstalledPack>? installedPacks;
    static ResourcePacks? packsInUse;
    /// <summary>What the packs in use were made from, to tell when a choice still waits for the next start.</summary>
    static List<PackChoice> packsAtStart = [];
    static bool packsOpen;
    static int packScroll;

    static string PlayerPacksDirectory => Path.Combine(duelUserDir, "packs");

    /// <summary>The player's own folder, then the two every copy of the game shares. <c>--packs=DIR</c> replaces them all.</summary>
    static string[] PackDirectories => Option(startupArgs, "--packs=") is { } only ? [only] : [PlayerPacksDirectory, PackLibrary.RoamingDirectory, PackLibrary.SharedDirectory];

    /// <summary>The folders for packs and decks, ready to receive files.</summary>
    static void PreparePlayerFolders()
    {
        UserDirectory.Prepare([.. PackDirectories, Path.Combine(duelUserDir, "decks")]);
        if (Option(startupArgs, "--packs=") is not null) return;
        foreach (string file in PackLibrary.TakeIn(AppContext.BaseDirectory, PlayerPacksDirectory)) Console.WriteLine($"[packs] {file} was beside the game; now in {PlayerPacksDirectory}");
    }

    static List<InstalledPack> InstalledPacks => installedPacks ??= PackLibrary.Discover(PackDirectories);

    /// <summary>Loose folders for who is making a pack win over the packs. The places of the downloads are used only until a pack with the
    /// same kind of file is installed: a pack that is off must not come back through them.</summary>
    static ResourcePacks PacksInUse(string[] args)
    {
        if (packsInUse is not null) return packsInUse;
        startupArgs = args;
        packsAtStart = PackLibrary.Arrange(InstalledPacks, ReadPlayerOptions(args)?.Packs);
        ResourcePack Folder(string directory, string mount) => ResourcePack.OpenFolder(directory, mount);
        var packs = new List<ResourcePack> { Folder(Option(args, "--data-overlay=") ?? "data", ResourcePack.Sprites) };
        string? art = Option(args, "--hd-art="), template = Option(args, "--card-template=");
        if (art is not null) packs.Add(Folder(art, ResourcePack.CardArt));
        if (template is not null) packs.Add(Folder(template, ResourcePack.CardTemplate));
        foreach (var pack in PackLibrary.On(InstalledPacks, packsAtStart))
        {
            Console.WriteLine($"[packs] {pack.Name}{(pack.Version is { } version ? " " + version : "")}: {PackContents(pack)} ({pack.Location})");
            packs.Add(pack);
        }
        bool Packed(string folder) => InstalledPacks.Any(pack => pack.Pack?.Count(folder) > 0);
        if (art is null && !Packed(ResourcePack.CardArt)) packs.Add(Folder(HdArtworkStore.DefaultDirectory, ResourcePack.CardArt));
        if (template is null && !Packed(ResourcePack.CardTemplate)) packs.Add(Folder(CardTemplate.DefaultDirectory, ResourcePack.CardTemplate));
        return packsInUse = new(packs);
    }

    /// <summary>E24: the names and descriptions of the packs in use. F4, the original's view, shows its own.</summary>
    static CardTexts cardTexts = CardTexts.None;
    static string CardName(Card card) => enhancedView ? cardTexts.Name(card) : card.Name;
    static string CardDescription(Card card) => enhancedView ? cardTexts.Description(card) : card.Description;

    static string PackContents(ResourcePack pack)
    {
        int art = pack.Count(ResourcePack.CardArt), template = pack.Count(ResourcePack.CardTemplate), sprites = pack.Count(ResourcePack.Sprites), sounds = pack.Count(ResourcePack.Sounds);
        string[] parts = [.. new[] { art > 0 ? $"{art} card picture{(art == 1 ? "" : "s")}" : "", template > 0 ? "card frames" : "", sprites > 0 ? $"{sprites} image{(sprites == 1 ? "" : "s")} of the game" : "", sounds > 0 ? $"{sounds} sound{(sounds == 1 ? "" : "s")}" : "", pack.Find(ResourcePack.CardText) is null ? "" : "card names and descriptions" }.Where(part => part.Length > 0)];
        return parts.Length > 0 ? string.Join(", ", parts) : "nothing the game uses";
    }

    static List<PackChoice> ArrangedPacks => PackLibrary.Arrange(InstalledPacks, playerOptions.Packs);

    static bool PacksWaitForStart => enhanced is not null && !ArrangedPacks.SequenceEqual(packsAtStart);

    /// <summary>The list over the options. True while it is open.</summary>
    static void DrawPacks()
    {
        const int rows = 4, pitch = 40, top = 372;
        var dim = new Color(170, 176, 186, 255);
        var arranged = ArrangedPacks;
        packScroll = Math.Clamp(packScroll - Math.Sign(Raylib.GetMouseWheelMove()), 0, Math.Max(0, arranged.Count - rows));
        bool click = PointerPressed(MouseButton.Left);
        List<PackChoice>? changed = null;
        for (int shown = 0; shown < rows && packScroll + shown < arranged.Count; shown++)
        {
            int index = packScroll + shown, y = top + shown * pitch;
            var choice = arranged[index];
            var installed = InstalledPacks.First(pack => pack.Id.Equals(choice.Id, StringComparison.OrdinalIgnoreCase));
            var box = new Rectangle(84, y + 6, 40, 23);
            bool works = installed.Pack is not null, on = choice.On && works, over = works && Raylib.CheckCollisionPointRec(mouse, box);
            Focusable(box, Scroll);
            Raylib.DrawRectangleRec(box, on ? Gold : over ? new Color(80, 92, 110, 255) : new Color(46, 54, 68, 255));
            UiText(on ? "On" : "Off", box.X + 8, box.Y + 2, on ? new Color(24, 20, 10, 255) : works ? Color.White : dim);
            if (over && click) changed = [.. arranged.Select((pack, i) => i == index ? pack with { On = !pack.On } : pack)];

            string title = installed.Pack is { } known ? known.Name + (known.Version is { } version ? "  " + version : "") : installed.Id;
            string detail = installed.Pack is { } pack ? pack.Description ?? PackContents(pack) : "Cannot be read: " + installed.Problem;
            UiText(FitUiText(title, 500), 138, y - 1, works ? Color.White : dim);
            DrawTextAt(SmallFont, FitSmallText(detail, 500), new(138, y + 18), SmallTextSize, 0, works ? dim : new Color(240, 130, 110, 255));
            if (Arrow(new(664, y + 6, 24, 23), up: true, index > 0)) changed = Swap(index, index - 1);
            if (Arrow(new(692, y + 6, 24, 23), up: false, index < arranged.Count - 1)) changed = Swap(index, index + 1);
        }
        if (arranged.Count == 0)
        {
            UiText("No packs installed.", 84, top, Color.White);
            DrawTextAt(SmallFont, "Put .zip packs in the folder below and start the game again.", new(84, top + 24), SmallTextSize, 0, dim);
        }
        else if (arranged.Count > rows) DrawTextAt(SmallFont, $"{packScroll + 1}-{Math.Min(packScroll + rows, arranged.Count)} of {arranged.Count} (wheel)", new(560, 544), SmallTextSize, 0, dim);

        if (arranged.Count > 1) DrawTextAt(SmallFont, "The first pack that has an image gives it.", new(84, 544), SmallTextSize, 0, dim);
        var folder = new Rectangle(84, 563, UiTextWidth("Open the folder") + 12, 23);
        Focusable(folder);
        bool overFolder = Raylib.CheckCollisionPointRec(mouse, folder);
        Raylib.DrawRectangleRec(folder, overFolder ? new Color(80, 92, 110, 255) : new Color(46, 54, 68, 255));
        UiText("Open the folder", folder.X + 6, folder.Y + 2, Color.White);
        if (overFolder && click) OpenPacksFolder();
        UiText(enhanced is null ? "used with High definition" : PacksWaitForStart || changed is not null ? "from the next start" : "", 330, 565, Gold);
        UiText("Right click or Backspace: back", 500, 565, dim);

        if (changed is not null)
        {
            PlayDuelSound(DuelSoundCue.Decide);
            ChangePlayerOptions(playerOptions with { Packs = changed });
        }
        if (ButtonPressed(MouseButton.Right)) { packsOpen = false; PlayDuelSound(DuelSoundCue.Return); }

        bool Scroll(PointerDirection arrow)
        {
            int before = packScroll;
            packScroll = Math.Clamp(before + (arrow == PointerDirection.Down ? 1 : -1), 0, Math.Max(0, arranged.Count - rows));
            return packScroll != before;
        }
        List<PackChoice> Swap(int a, int b)
        {
            var moved = arranged.ToList();
            (moved[a], moved[b]) = (moved[b], moved[a]);
            return moved;
        }
        bool Arrow(Rectangle box, bool up, bool enabled)
        {
            if (enabled) Focusable(box, Scroll);
            bool over = enabled && Raylib.CheckCollisionPointRec(mouse, box);
            Raylib.DrawRectangleRec(box, over ? new Color(80, 92, 110, 255) : new Color(46, 54, 68, 255));
            float x = box.X + box.Width / 2, y = box.Y + box.Height / 2;
            var ink = enabled ? Color.White : new Color(90, 98, 112, 255);
            if (up) Raylib.DrawTriangle(new(x, y - 5), new(x - 6, y + 4), new(x + 6, y + 4), ink);
            else Raylib.DrawTriangle(new(x - 6, y - 4), new(x, y + 5), new(x + 6, y - 4), ink);
            return over && click;
        }
    }

    static string FitUiText(string text, float width)
    {
        if (UiTextWidth(text) <= width) return text;
        while (text.Length > 1 && UiTextWidth(text + "...") > width) text = text[..^1];
        return text.TrimEnd() + "...";
    }

    static void OpenPacksFolder()
    {
        string folder = PackDirectories[0];
        try
        {
            Directory.CreateDirectory(folder);
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(folder) { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception or InvalidOperationException)
        { Console.Error.WriteLine($"[packs] cannot open {folder}: {ex.Message}"); }
    }
}
