namespace YAMI.LookAndFeel;

/// <summary>One picture of a <see cref="CharacterCutIn"/> at one Draw, in the original's 800x600 screen.</summary>
/// <param name="Y">Of the whole picture; with <paramref name="Rows"/>, of the first of them.</param>
/// <param name="Rows">Only these rows of the picture.</param>
/// <param name="Window">Seen from this row of the screen down only.</param>
/// <param name="Size">Of 65536, about the middle of the picture's place.</param>
/// <param name="Reveal">As <see cref="NativeSummonLayer.Reveal"/>; negative is all of it.</param>
/// <param name="Shine">0 to 256: not the picture itself, but a light crossing its shape (<see cref="CharacterCutIn.Light"/>).</param>
public readonly record struct CutInLayer(string Resource, int X, int Y, int Alpha = 255, (int From, int Count)? Rows = null, int Window = 0,
    int Size = 0x10000, int Reveal = -1, int? Shine = null);

/// <summary>One update of the whole scene: what the dim does, the counter and the Updates while it is dark (or -1), and what is heard.</summary>
public readonly record struct CutInStep(DuelDimDraw Draw, int Level, int Counter, int Tick, uint Sound);

/// <summary>
/// The scenes that stop the duel for one card, as Joey's Red-Eyes (<see cref="NativeSummonCutIn"/>):
/// <list type="bullet">
/// <item>Kaiba's Blue-Eyes White Dragon (<c>activate.txt</c>; kaiba_pc.exe, vtable 0059DB74: Update 0040DD00, Draw 0040DE30) and Yugi's Swords
/// of Revealing Light (<c>activate.txt</c>; yugi_pc.exe, vtable 00590AF0: 0040D000, 0040D170). The character falls into place row by row,
/// over the table, by the cosine table; then he speaks.</item>
/// <item>Yugi's summons (<c>summon.txt</c>; vtable 00590AA4: 0040C6E0, 0040C8C0): Dark Magician, Summoned Skull and Curse of Dragon. A band
/// of light over the darkened table, three voices.</item>
/// </list>
/// </summary>
public sealed class CharacterCutIn
{
    /// <summary>The numbers a persona's reaction gives them: the scene plus its variant.</summary>
    public const int Activation = 100, Summon = 110;
    private const int Finished = 0x10000, Named = 0x20000;

    public DuelCharacter Character { get; }
    public bool IsSummon { get; }
    /// <summary>The stream it plays instead of the duel's music.</summary>
    public string Music { get; }
    /// <summary>gofuken.wav, at the first update of the falling scenes.</summary>
    public const uint StartSound = 0x1000000b;
    /// <summary>Mode 0 of the dim (the table goes dark), or 1 (it stays as it is).</summary>
    public bool Darkens => IsSummon;
    private readonly IReadOnlyList<(string? Resource, int Value)> rows;

    private CharacterCutIn(DuelCharacter character, bool summon, IReadOnlyList<(string? Resource, int Value)> rows)
    {
        (Character, IsSummon, this.rows) = (character, summon, rows);
        // Streams 0x2000000D of Kaiba's bank, 0x2000000A and 0x2000000B of Yugi's.
        Music = character == DuelCharacter.Kaiba ? @"kaiba\english\stream\m_blue.wav" : @"yugi\english\stream\" + (summon ? "j_bm.wav" : "j_hg.wav");
    }

    public static string Manifest(DuelCharacter character, bool summon) => character.Prefix + (summon ? "summon.txt" : "activate.txt");

    public static CharacterCutIn Parse(DuelCharacter character, bool summon, string text, IEnumerable<string> archiveNames)
    {
        var rows = character.ReadManifest(text);
        if (rows.Count < (summon ? 13 : character == DuelCharacter.Kaiba ? 15 : 11)) throw new InvalidDataException($"Incomplete manifest {Manifest(character, summon)}.");
        var names = new HashSet<string>(archiveNames, StringComparer.OrdinalIgnoreCase);
        if (rows.Select(row => row.Resource).OfType<string>().FirstOrDefault(name => !names.Contains(name)) is { } missing) throw new InvalidDataException("Missing scene resource: " + missing);
        return new(character, summon, rows);
    }

    /// <summary>The light that crosses the Blue-Eyes card (rows 12 and 11: the light, and the shape it is seen in).</summary>
    public (string Light, string Shape)? Light => Character == DuelCharacter.Kaiba && rows[12].Resource is { } light && rows[11].Resource is { } shape ? (light, shape) : null;

    public IEnumerable<string> Resources => rows.Select((row, index) => Character == DuelCharacter.Kaiba && index is 11 or 12 or 13 ? null : row.Resource).OfType<string>();

    /// <param name="variant">Which of the lines he says; for a summon, 3 more when it took two Tributes.</param>
    /// <param name="card">The last voice of a summon, the card's own name.</param>
    /// <param name="voiceUpdates">How long a voice is.</param>
    public IReadOnlyList<CutInStep> Steps(int variant, uint card, Func<uint, int> voiceUpdates)
    {
        var played = new List<(int Counter, int Tick, uint Sound)>();
        int counter = 0, tick = 0, spoken = 0;
        uint voice = 0;
        void Speak(uint request) => (voice, spoken) = (request, tick + Math.Max(1, voiceUpdates(request)));
        bool Silent() => tick >= spoken;
        while (played.Count < 6000)
        {
            uint sound = !IsSummon && counter == 0 ? StartSound : 0;
            voice = 0;
            counter += 4;
            tick++;
            if (IsSummon)
            {
                if (counter == 0x80) Speak(0x10000021u + (uint)(variant % 3));
                else if (counter > 0x100 && counter < Finished && Silent()) { counter = Finished; Speak(variant < 3 ? 0x10000025u : 0x10000024u); }
                else if (counter > 0x10080 && counter < Named && Silent()) { counter = Named; Speak(card); }
            }
            else if (Character == DuelCharacter.Kaiba)
            {
                if (counter == 0x40) Speak(0x10000029);
                else if (counter > 0x2c0 && counter < Finished && Silent()) counter = Finished;
            }
            else
            {
                if (counter == 0x40) Speak(0x1000002cu + (uint)(variant & 1));
                else if (counter > 0x140 && counter < Finished && Silent()) { counter = Finished; Speak(0x1000002e); }
                else if (counter > 0x10080 && counter < Named && Silent()) counter = Named;
            }
            played.Add((counter, tick, voice != 0 ? voice : sound));
            if (counter >= (IsSummon ? 0x20080 : Character == DuelCharacter.Kaiba ? 0x10020 : 0x20020)) break;
        }
        return [.. NativeDuelDim.Opening(played.Count).Select(step => step.LogoUpdate < 0 ? new CutInStep(step.Draw, step.Level, -1, 0, 0)
            : new(step.Draw, step.Level, played[step.LogoUpdate].Counter, played[step.LogoUpdate].Tick, played[step.LogoUpdate].Sound))];
    }

    private CardPoint At(int row) => new(rows[row].Value / 1000, rows[row].Value % 1000);

    /// <summary>The counter from which he stands where he stays; his first words come next.</summary>
    public int InPlace => IsSummon ? 0x60 : 0x40;

    /// <summary>What is on slot 2, under what moves: it stays while the dim goes out.</summary>
    public IReadOnlyList<CutInLayer> Behind(int counter, int variant)
    {
        var layers = new List<CutInLayer>();
        void Add(int row) { if (rows[row].Resource is { } resource) layers.Add(new(resource, At(row).X, At(row).Y)); }
        if (IsSummon)
        {
            Add(0);
            if (counter >= Finished) Add(variant < 3 ? 12 : 11);
            else if (counter >= 0x80) Add(8 + variant % 3);
            return layers;
        }
        int settled = Math.Min(600, counter * 16 - 424);
        if (settled > 0) layers.Add(new(rows[0].Resource!, 0, 0, Rows: (0, settled)));
        if (counter >= 0x40 && Character == DuelCharacter.Yugi) Add(9 + (variant & 1));
        return layers;
    }

    /// <summary>The band of light, which goes from side to side of any screen.</summary>
    public string? Band => IsSummon ? rows[0].Resource : null;

    /// <param name="margin">What a wide screen has on each side of the original's.</param>
    public IReadOnlyList<CutInLayer> Layers(int counter, int tick, int variant, IReadOnlyList<int> cosine, CharacterScene.Measure measure, int margin = 0)
    {
        var layers = new List<CutInLayer>(Behind(counter, variant));
        if (IsSummon) SummonLayers(layers, counter, tick, variant, cosine, measure, margin);
        else FallingLayers(layers, counter, cosine, measure);
        return layers;
    }

    private void Face(List<CutInLayer> layers, int row, int x = 0, int y = 0)
    {
        // Kaiba's scene has -1 where Yugi's has an eye.
        if (rows[row].Resource is { } resource) layers.Add(new(resource, x + At(row).X, y + At(row).Y));
    }

    private void FallingLayers(List<CutInLayer> layers, int counter, IReadOnlyList<int> cosine, CharacterScene.Measure measure)
    {
        if (counter < 0x40)
        {
            int end = counter * 16, settled = Math.Max(0, end - 424);
            for (int row = settled; row < Math.Min(end, 600); row++)
            {
                int y = row + (int)((0x10000 - (long)cosine[(row - end + 424) * 128 / 424 & 0x1ff]) * 600 >> 16);
                if (y < 600) layers.Add(new(rows[0].Resource!, 0, y, Rows: (row, 1)));
            }
            return;
        }
        bool first = counter == 0x40;
        Face(layers, first ? 1 : 2);
        Face(layers, first ? 3 : 4);
        if (counter < Named && ((counter >> 3) & 3) is > 0 and var mouth) Face(layers, mouth == 2 ? 6 : 5);
        if (Character == DuelCharacter.Yugi)
        {
            if (counter < Finished) return;
            // The two halves of the name come from the sides.
            int away = 800 - (cosine[(Math.Min(counter - Finished, 0x40) * 2 - 0x80) & 0x1ff] * 800 >> 16);
            layers.Add(new(rows[7].Resource!, At(7).X + away, At(7).Y));
            layers.Add(new(rows[8].Resource!, At(8).X - away, At(8).Y));
            return;
        }
        if (counter is >= 0x60 and < 0xa0 && Light is { } light) layers.Add(new(light.Shape, At(11).X, At(11).Y, Shine: counter * 4 - 0x180));
        else if (counter is >= 0xa0 and < 0xc0 && rows[14].Resource is { } star)
        {
            var (width, height) = measure(star);
            int size = cosine[(counter * 8 + 0x80) & 0x1ff];
            // Its place is its middle.
            if (size > 0) layers.Add(new(star, At(14).X - width / 2, At(14).Y - height / 2, Size: size));
        }
        else if (counter >= 0xc0 && rows[7].Resource is { } name)
        {
            var (width, height) = measure(name);
            if (counter * 4 - 0x700 is > 0 and var reveal) layers.Add(new(name, 400 - width / 2, 0x250 - height, Reveal: Math.Min(reveal, 0x1000)));
        }
    }

    private void SummonLayers(List<CutInLayer> layers, int counter, int tick, int variant, IReadOnlyList<int> cosine, CharacterScene.Measure measure, int margin)
    {
        int top = At(0).Y, width = measure(rows[2].Resource!).Width;
        // Five lights cross the band.
        for (int i = 0; i < 5; i++)
            layers.Add(new(rows[2].Resource!, 800 + margin - (((variant * 5 + i * 3) % 4 + 8 * i) * 800 / 8 + tick * 96) % (800 + 2 * margin + width), top + 0x14 + 0x46 * i));
        if (counter < 0x40) return;
        int x = At(3).X + Math.Min(0, (counter - 0x60) * 16), y = At(3).Y;
        layers.Add(new(rows[3].Resource!, x, y));
        if (counter < 0x80) return;
        Face(layers, counter == 0x80 ? 4 : 5, x, y);
        if (((counter >> 3) & 3) is > 0 and var mouth) Face(layers, mouth == 2 ? 7 : 6, x, y);
        // The point of the balloon, over him and the band.
        var line = At(8 + variant % 3);
        layers.Add(new(rows[8 + variant % 3].Resource!, line.X, line.Y, Window: top));
        int shown = counter - Named;
        if (shown is < 0 or >= 0x80) return;
        layers.Add(new(rows[1].Resource!, At(1).X, At(1).Y, Math.Min(0xff, cosine[shown] >> 8), Size: Math.Max(0x10000, (shown + 0x40) << 9)));
    }
}
