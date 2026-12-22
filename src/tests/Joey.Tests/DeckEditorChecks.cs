using Joey.Core;
using Joey.LookAndFeel;

/// <summary>U4: building a Deck, its files and the turning card.</summary>
static class DeckEditorChecks
{
    public static void Run(Action<bool, string> check)
    {
        // Resource IDs with known subtypes: 141 Normal, 57 Effect (Kuriboh), 42 Fusion, 1010 Pot of Greed, 1056 Mirror Force.
        Card Monster(ushort id, string name, int attack) => new(id, id, name, "", 1u << 20 | (uint)(attack / 10) << 9);
        Card pot = new(1010, 1010, "Pot of Greed", "", 22u << 20), mirror = new(1056, 1056, "Mirror Force", "", 21u << 20);
        Card kuriboh = Monster(57, "Kuriboh", 300), alternate = Monster(1901, "Kuriboh", 300), weak = Monster(141, "Weak", 500), strong = Monster(3, "Strong", 1500);
        Card fusion = Monster(42, "Fusion", 2000);
        Card[] catalog = [pot, mirror, kuriboh, alternate, weak, strong, fusion];
        var editor = new DeckEditor();
        foreach (var card in new[] { mirror, pot, kuriboh, weak, strong }) editor.Add(card, DeckEditor.HomeOf(card), out _);
        check(editor.Main.Select(c => c.Id).SequenceEqual(new ushort[] { 3, 141, 57, 1010, 1056 }) && editor.Changed,
            "U4 the Deck keeps itself in order: Normal, Effect, Spell, Trap, the strongest first");
        check(!editor.Add(pot, DeckZone.Side, out string? twice) && twice!.Contains("Only 1 copy") && editor.CopiesLeft(pot) == 0,
            "U4 a limited card counts over the whole Deck");
        check(editor.Add(alternate, DeckZone.Side, out _) && editor.Add(kuriboh, DeckZone.Main, out _) && !editor.Add(alternate, DeckZone.Main, out _),
            "U4 two artworks of a card share its three copies");
        check(!editor.Add(fusion, DeckZone.Main, out _) && !editor.Add(weak, DeckZone.Fusion, out _) && DeckEditor.HomeOf(fusion) == DeckZone.Fusion &&
            editor.Add(fusion, DeckZone.Fusion, out _), "U4 Fusion Monsters have their own Deck");
        check(editor.Move(pot, DeckZone.Main, DeckZone.Side, out _) && editor.Side.Contains(pot) && !editor.Main.Contains(pot) &&
            !editor.Move(pot, DeckZone.Side, DeckZone.Side, out string? same) && same is null, "U4 moving a limited card between Decks is not another copy");
        check(editor.Remove(pot, DeckZone.Side) && !editor.Remove(pot, DeckZone.Side) && editor.CopiesLeft(pot) == 1, "U4 a card taken out can come back");

        string root = Path.Combine(Path.GetTempPath(), "yugire-decks-" + Guid.NewGuid().ToString("N"));
        try
        {
            var library = new DeckLibrary(Path.Combine(root, "decks"), catalog);
            check(library.List().Count == 0, "U4 a player without decks has an empty library");
            var saved = library.Save(" My Deck ", editor.ToFile());
            editor.MarkSaved(saved.Name);
            var reopened = new DeckEditor();
            reopened.Open(saved.Name, library.Load(saved.Id), catalog);
            check(saved is { Name: "My Deck", Id: "My Deck.txt", Preset: false } && library.Exists("My Deck") && !editor.Changed && !reopened.Changed &&
                Enum.GetValues<DeckZone>().All(zone => reopened[zone].SequenceEqual(editor[zone])), "U4 a saved deck opens the same");
            Directory.CreateDirectory(library.PresetDirectory);
            File.Copy(Path.Combine(root, "decks", "My Deck.txt"), Path.Combine(library.PresetDirectory, "A Preset.txt"));
            check(library.List().Select(d => (d.Name, d.Preset)).SequenceEqual([("My Deck", false), ("A Preset", true)]), "U4 the player's decks come before the presets");
            bool escaped = false;
            try { library.Load("../outside.txt"); } catch (InvalidDataException) { escaped = true; }
            check(escaped && DeckLibrary.NameProblem("a/b") is not null && DeckLibrary.NameProblem("..") is not null && DeckLibrary.NameProblem("con") is not null &&
                DeckLibrary.NameProblem("  ") is not null && DeckLibrary.NameProblem(new string('x', 41)) is not null && DeckLibrary.NameProblem("Baby Dragon's Clock") is null,
                "U4 a deck's name is a safe file name inside the decks folder");
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }

        var spin = new CardPreviewSpin<Card>();
        spin.Show(weak);
        var widths = new List<int>();
        var faces = new List<Card?>();
        for (int update = 0; update < 16; update++) { spin.Advance(1); widths.Add((int)Math.Round(200 * spin.Width(false))); faces.Add(spin.Shown); }
        check(widths.SequenceEqual([196, 185, 166, 141, 111, 77, 39, 0, 39, 77, 111, 141, 166, 185, 196, 200]) &&
            faces.Take(7).All(f => f is null) && faces.Skip(7).All(f => ReferenceEquals(f, weak)), "U4 the large card closes and opens in eight updates each, as measured");
        spin.Show(strong);
        spin.Advance(10);
        double opening = spin.Width(true);
        spin.Show(pot);
        check(ReferenceEquals(spin.Shown, strong) && Math.Abs(spin.Width(true) - opening) < 1e-9, "U4 a card asked for halfway closes the other from where it is");
        spin.Advance(99);
        spin.Show(pot);
        check(ReferenceEquals(spin.Shown, pot) && spin.Width(true) == 1, "U4 the turn ends on the last card asked for");
    }
}
