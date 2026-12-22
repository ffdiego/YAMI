namespace Joey.Core;

/// <summary>Joey's 58 decks of <c>data.dat</c> by name and by stars. The files and their levels come from the game
/// (<see cref="CpuDeckSelection"/>); the names are this project's, after the cards that set each deck apart.</summary>
public static class JoeyDecks
{
    public const int MinimumStars = 1, MaximumStars = 9;

    private static readonly Dictionary<string, string> names = new(StringComparer.OrdinalIgnoreCase)
    {
        ["cpu_000"] = "Street Brawlers", ["cpu_001"] = "Odds and Ends", ["cpu_002"] = "Masks and Strangers",
        ["cpu_003"] = "Baby Dragon's Clock", ["cpu_004"] = "Wings and Gears", ["cpu_010"] = "Pest Control",
        ["cpu_011"] = "Tanks and Swordsmen", ["cpu_012"] = "Insect Swarm", ["cpu_013"] = "Chaos and Magnets",
        ["cpu_014"] = "The Masked Beast", ["cpu_015"] = "Overdrive", ["cpu_020"] = "Fire Princess",
        ["cpu_021"] = "Healing Flames", ["cpu_022"] = "Germ Warfare", ["cpu_023"] = "Insect Empire",
        ["cpu_024"] = "Fisherman's Sea", ["cpu_025"] = "Toon Infestation", ["cpu_026"] = "Haunted Graveyard",
        ["cpu_027"] = "Machine Factory", ["cpu_028"] = "Shadows of Yami", ["cpu_029"] = "Kinetic Trap",
        ["ful_0ge1"] = "Battle Warriors", ["ful_0umi"] = "Shallow Waters", ["ful_0val"] = "Magnet Warriors",
        ["ful_1dec"] = "Needle Worms", ["ful_1fus"] = "Fusion Gate", ["ful_1gam"] = "Roll of the Dice",
        ["ful_1ge1"] = "Panthers and Rockets", ["ful_1ge2"] = "Landstar Gang", ["ful_1hik"] = "Luminous Spark",
        ["ful_1ins"] = "Insect Queen", ["ful_1mix"] = "One of Each", ["ful_1red"] = "Red-Eyes in Metal",
        ["ful_1too"] = "Toon World", ["ful_1uij"] = "Destiny Board", ["ful_1umi"] = "High Tide",
        ["ful_1val"] = "Valkyrion", ["ful_2dec"] = "Empty Library", ["ful_2fus"] = "Thunder Fusion",
        ["ful_2gam"] = "High Stakes", ["ful_2ge1"] = "Vorse Raiders", ["ful_2ge2"] = "Goblin Attack Force",
        ["ful_2hik"] = "Shining Angels", ["ful_2ins"] = "The Queen's Forest", ["ful_2mix"] = "Grab Bag",
        ["ful_2red"] = "Black Metal Dragon", ["ful_2too"] = "Toon Parade", ["ful_2uij"] = "Final Message",
        ["ful_2umi"] = "Tornado Wall", ["ful_2val"] = "Magna Warrior", ["ful_3all"] = "Heavy Hitters",
        ["ful_3dec"] = "Last Page", ["ful_3exo"] = "The Forbidden One", ["ful_3fus"] = "Grand Fusion",
        ["ful_3grv"] = "Gravity Bind", ["ful_3hnd"] = "Hand Thieves", ["ful_3too"] = "Toon Kingdom",
        ["ful_3yam"] = "Dark Necrofear",
    };

    /// <summary>The short file names ("cpu_013", "ful_3exo") of every deck.</summary>
    public static IReadOnlyCollection<string> All => names.Keys;

    public static string Name(string deck) => names[deck];

    /// <summary>The decks Joey may use at that many stars, from both of the game's tables (levels 1-7 and 3-9).</summary>
    public static IReadOnlyList<string> At(int stars) => [.. Tables
        .Where(row => row.Level == Math.Clamp(stars, MinimumStars, MaximumStars)).SelectMany(row => row.Decks).Distinct()];

    /// <summary>The stars at which Joey may use a deck.</summary>
    public static IReadOnlyList<int> Stars(string deck) => [.. Tables
        .Where(row => row.Decks.Contains(deck, StringComparer.OrdinalIgnoreCase)).Select(row => row.Level).Distinct().Order()];

    private static readonly (int Level, string[] Decks)[] Tables = [.. from pool in new byte[] { 0, 1 }
        from difficulty in Enumerable.Range(1, 7)
        select (CpuDeckSelection.EffectiveLevel((byte)difficulty, pool), CpuDeckSelection.Options((byte)difficulty, pool)
            .Select(path => Path.GetFileNameWithoutExtension(path).ToLowerInvariant()).ToArray())];

    /// <summary>Writes every deck of <c>data.dat</c> as a text file named after it, for the player to use or edit.</summary>
    /// <returns>How many were written: existing files are kept.</returns>
    public static int Export(Archive archive, IReadOnlyList<Card> catalog, string directory)
    {
        Directory.CreateDirectory(directory);
        int written = 0;
        foreach (string entry in DuelDeckChooser.CpuDeckEntries)
        {
            string deck = Path.GetFileNameWithoutExtension(entry.Replace('\\', '/'));
            string path = Path.Combine(directory, Name(deck) + ".txt");
            if (File.Exists(path)) continue;
            var stars = Stars(deck);
            File.WriteAllText(path, DeckSpec.Write(DeckFile.Read(archive.Read(entry)), catalog,
                $"One of Joey's decks ({deck}), {string.Join(" or ", stars)} star{(stars is [1] ? "" : "s")}."));
            written++;
        }
        return written;
    }
}
