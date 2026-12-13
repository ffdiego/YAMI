namespace Joey.LookAndFeel;

/// <summary>One bitmap of the summon cut-in at one Draw: the archive resource, its top-left, its opacity
/// (0..255; 255 is the plain keyed blit) and, for the card name, the left-to-right reveal of 00424E80.</summary>
public readonly record struct NativeSummonLayer(string Resource, int X, int Y, int Alpha = 255, int Reveal = -1);

/// <summary>One native update of the whole cut-in: the scene dim (mode 6) and, while it is dark, the cut-in counter
/// after that Update (or -1).</summary>
public readonly record struct NativeSummonStep(DuelDimDraw Draw, int Level, int Counter);

/// <summary>
/// V54: Joey's signature summon (<c>bust_up/summon.txt</c> for Red-Eyes B. Dragon 0x51, <c>summon2.txt</c> for
/// 0x2E8), built by 00414A20 from 00403310 (vtable 005DA7F0: Update 00414CF0, Draw 00414DC0).
/// <list type="bullet">
/// <item>The constructor requests stream 0x2000000B (m_red.wav) and turns on the duel scene's dim (005F3400) in mode 6,
/// speed 0x20, bound to the cut-in's layers. Mode 6 (00486290) copies the screen to slot 1 and slot 2, draws layer 0
/// (kanji_haikei.yga) over slot 2 at (0,0) without darkening, and brings slot 2 in through the 004246F0 band, as V51.</item>
/// <item>Update (only while the dim is dark): internal 0x1000000B (gofuken.wav) on the first, counter += 4, the voice
/// (0x1000002D Joey_09 or 0x10000064 Joey_64) at 0x60, and from 0x160 on the first update that finds the voice ended
/// sets the counter to 0x10000.</item>
/// <item>Draw: nothing at counter 4; slot 2 over the screen; from 0x20 Joey (key 2) at its manifest position, the
/// mouth (005DA768 = [0,5,6,5] by (counter &gt;&gt; 3) &amp; 3) below 0x10000, and below 0x60 the white mask (key 1)
/// at opacity cos[(2c - 0x40) &amp; 0x1FF] &gt;&gt; 8 (+48h: 255 and above is the plain keyed blit); from 0x100 the
/// card name (key 7) by 00424E80 at (400 - w/2, 0x250 - h) with progress 4c - 0x400. Past 0x1005F it clears the dim
/// target and calls 0044BA00, which requests the duel music again (0044C320).</item>
/// </list>
/// </summary>
public sealed class NativeSummonCutIn
{
    public const string RedEyesManifest = NativeJoeyCinematicRouting.Prefix + "summon.txt";
    public const string SecondManifest = NativeJoeyCinematicRouting.Prefix + "summon2.txt";
    /// <summary>Stream 0x2000000B of the bank 005F0A30.</summary>
    public const int MusicStream = 11;
    public const string StartSound = DuelSoundAssets.InternalPrefix + "gofuken.wav";
    public const int VoiceCounter = 0x60, FirstPoll = 0x164, Finished = 0x10000, EndCounter = 0x10060;
    // 005DA768: the mouth key for (counter >> 3) & 3.
    static readonly int[] mouthKeys = [0, 5, 6, 5];

    readonly (string? Resource, int X, int Y)[] entries;

    NativeSummonCutIn(bool second, (string?, int, int)[] entries)
    {
        Second = second;
        this.entries = entries;
    }

    /// <summary>summon2.txt (0x2E8): voice 0x10000064 instead of 0x1000002D.</summary>
    public bool Second { get; }
    public uint Voice => Second ? 0x10000064u : 0x1000002Du;
    public IEnumerable<string> Resources => entries.Where(e => e.Resource is not null).Select(e => e.Resource!);

    /// <summary>The manifest's lines in order (comment-only lines skipped): path, then the position as x·1000 + y.
    /// <c>null.bmp</c> keys draw nothing; <c>?</c> is the language letter.</summary>
    public static NativeSummonCutIn Parse(bool second, string text, char language = 'e')
    {
        var list = new List<(string?, int, int)>();
        foreach (string raw in text.Split('\n'))
        {
            string line = raw.Split("//", 2)[0].Trim();
            if (line.Length == 0) continue;
            string[] fields = line.Split((char[])[' ', '\t'], StringSplitOptions.RemoveEmptyEntries);
            string path = fields[0];
            int position = fields.Length > 1 ? int.Parse(fields[1]) : 0;
            string? resource = path.Equals("null.bmp", StringComparison.OrdinalIgnoreCase) ? null
                : NativeJoeyCinematicRouting.Prefix + path.Replace('?', language).Replace('/', '\\');
            list.Add((resource, position / 1000, position % 1000));
        }
        if (list.Count < 8) throw new InvalidDataException("Summon manifest has fewer than 8 keys.");
        return new(second, list.ToArray());
    }

    /// <summary>Cut-in updates with a voice of <paramref name="voiceUpdates"/> updates: the first poll that finds it
    /// ended (voice requested on update 24, first poll on update 89), then 24 updates to 0x10060.</summary>
    public static int Updates(int voiceUpdates) => Math.Max(FirstPoll / 4, VoiceCounter / 4 + voiceUpdates) + 24;

    /// <summary>The counter after cut-in update <paramref name="index"/> (0-based).</summary>
    public static int Counter(int index, int voiceUpdates)
    {
        int finished = Updates(voiceUpdates) - 24; // the update that sets 0x10000
        int update = index + 1;
        return update < finished ? update * 4 : Finished + (update - finished) * 4;
    }

    /// <summary>The dim in, the cut-in while dark, the dim out (<see cref="NativeDuelDim.Opening"/>).</summary>
    public static IReadOnlyList<NativeSummonStep> Steps(int voiceUpdates) =>
        NativeDuelDim.Opening(Updates(voiceUpdates)).Select(step => new NativeSummonStep(step.Draw, step.Level,
            step.LogoUpdate < 0 ? -1 : Counter(step.LogoUpdate, voiceUpdates))).ToArray();

    /// <summary>The backgrounds keep their source alpha: the kanji at 204 lets the field show through, and the
    /// silhouette hole is opaque black (alpha 255), as the original shows before the white mask (capture iIfYWW).</summary>
    public static bool UsesSourceAlpha(string name) =>
        name.StartsWith(NativeJoeyCinematicRouting.Prefix + @"summon", StringComparison.OrdinalIgnoreCase) &&
        name.EndsWith(".yga", StringComparison.OrdinalIgnoreCase);

    /// <summary>Slot 2's own content over the field: layer 0 (the background), drawn by the dim at (0,0).</summary>
    public NativeSummonLayer Background => new(entries[0].Resource!, 0, 0);

    /// <summary>Draw 00414DC0 at <paramref name="counter"/>, in order, without the slot 2 background.
    /// <paramref name="cosine"/> is the x16.16 table 00A52EE8; <paramref name="size"/> gives a bitmap's size.</summary>
    public IEnumerable<NativeSummonLayer> Layers(int counter, IReadOnlyList<int> cosine, Func<string, (int W, int H)> size)
    {
        if (counter == 4) yield break;
        if (counter >= 0x20)
        {
            var joey = entries[2];
            yield return new(joey.Resource!, joey.X, joey.Y);
            var extra = entries[counter == 0x40 ? 3 : 4];
            if (extra.Resource is not null && (extra.X | extra.Y) != 0)
                yield return new(extra.Resource, joey.X + extra.X, joey.Y + extra.Y);
            int mouth = mouthKeys[(counter >> 3) & 3];
            if (mouth != 0 && counter < Finished && entries[mouth].Resource is { } kuti)
                yield return new(kuti, joey.X + entries[mouth].X, joey.Y + entries[mouth].Y);
            if (counter < 0x60)
            {
                var mask = entries[1];
                int intensity = cosine[(counter * 2 - 0x40) & 0x1FF] >> 8;
                if (intensity > 0) yield return new(mask.Resource!, mask.X, mask.Y, Math.Min(255, intensity));
            }
        }
        if (counter > 0xFF && entries[7].Resource is { } name)
        {
            var (w, h) = size(name);
            yield return new(name, 400 - w / 2, 0x250 - h, 255, counter * 4 - 0x400);
        }
    }

    /// <summary>00424E80: opacity (0..255) of column <paramref name="x"/> of a <paramref name="width"/>-wide bitmap at
    /// progress <paramref name="progress"/> (0x100 = the opaque part reaches the right edge): opaque up to the edge
    /// minus a quarter of the width, then 255 per column fading over that quarter.</summary>
    public static int RevealAlpha(int x, int width, int progress)
    {
        if (progress < 1) return 0;
        int quarter = width / 4;
        int edge = (quarter + width) * progress >> 8;
        if (x < edge - quarter) return 255;
        if (x >= edge || quarter == 0) return 0;
        return (edge - x) * 0xFF / quarter;
    }
}
