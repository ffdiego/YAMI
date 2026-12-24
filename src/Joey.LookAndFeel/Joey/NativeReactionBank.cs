using System.Globalization;

namespace Joey.LookAndFeel;

/// <summary>
/// A Joey bust reaction (bust_up/reactionNN.txt) as the Draw 00416BC0 composes it
/// (RE/docs/evidence/reaction-draw-416bc0.txt; contract in native-joey-reaction-audio V31.11).
/// Rows 0..4: base bitmap at the origin and the four corners of the quad it is clipped to (00417F40/005203C0 map the
/// same points on the source and the screen: a clip, not a warp). Two layer groups, headers on rows 5 and 8, value
/// flag*1000 + code, layers from the next row on. Only the codes the reveal/activation reactions need are ported:
/// 0 (nothing), 1/2/9, 3/8, 10, 4, 7, 11, 12 and 13, which are all the banks use; 5 and 6 are refused by Parse. The flag of 1/2/9 only sends the layer
/// through the clip quad (00417F40).
/// Kaiba's banks have the same rows and the same codes 1, 2, 4 and 7, but 3 and 8 count otherwise and 5 and 6 are used
/// (kaiba_pc.exe 0040E740); Yugi's have 1 and 2, and a 3 of their own (yugi_pc.exe 0040D890).
/// </summary>
public sealed class NativeReactionBank
{
    public sealed record Row(string? Resource, int Value)
    {
        public CardPoint Offset => new(Value / 1000, Value % 1000);
    }

    /// <param name="Alpha">Of 256.</param>
    /// <param name="Size">Of 256, about the middle of the picture, which <paramref name="Position"/> is then.</param>
    /// <param name="Clipped">Seen inside the bust's outline only.</param>
    public readonly record struct Layer(string Resource, CardPoint Position, int Alpha = 256, int? Size = null, bool Clipped = false);

    public DuelCharacter Character { get; }
    public int Reaction { get; }
    public CardPoint Origin { get; }
    public string BaseResource { get; }
    /// <summary>Clip quad on the screen: top-left, top-right, bottom-left, bottom-right (rows 1..4 plus the origin).</summary>
    public CardPoint[] Corners { get; }
    private readonly Row[] rows;

    private NativeReactionBank(DuelCharacter character, int reaction, Row[] rows)
    {
        Character = character;
        Reaction = reaction;
        this.rows = rows;
        Origin = rows[0].Offset;
        BaseResource = rows[0].Resource ?? throw new InvalidDataException("Reaction base bitmap missing.");
        Corners = [.. Enumerable.Range(1, 4).Select(row => Add(Origin, rows[row].Offset))];
    }

    public static string Manifest(int reaction) => DuelCharacter.Joey.ReactionManifest(reaction);

    public IEnumerable<string> Resources =>
        rows.Select(row => row.Resource).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase);

    public static NativeReactionBank Parse(int reaction, string text, IEnumerable<string> archiveNames) =>
        Parse(DuelCharacter.Joey, reaction, text, archiveNames);

    public static NativeReactionBank Parse(DuelCharacter character, int reaction, string text, IEnumerable<string> archiveNames)
    {
        var names = new HashSet<string>(archiveNames, StringComparer.OrdinalIgnoreCase);
        var rows = new List<Row>();
        foreach (var line in text.Split('\n'))
        {
            var words = line.Split("//", 2)[0].Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (words.Length == 0) continue;
            // Joey's reaction06 leaves the number of an empty row out.
            int value = 0;
            if (words.Length != 2 && !(words.Length == 1 && words[0].Equals("null.bmp", StringComparison.OrdinalIgnoreCase)) ||
                words.Length == 2 && !int.TryParse(words[1], NumberStyles.None, CultureInfo.InvariantCulture, out value))
                throw new InvalidDataException($"Invalid reaction{reaction:00} row {rows.Count}.");
            string? resource = null;
            if (!words[0].Equals("null.bmp", StringComparison.OrdinalIgnoreCase))
            {
                resource = character.Resource(words[0]);
                if (!names.Contains(resource))
                    throw new InvalidDataException($"Missing reaction{reaction:00} bitmap at row {rows.Count}: {resource}");
            }
            rows.Add(new(resource, value));
        }
        if (rows.Count < 9) throw new InvalidDataException($"Incomplete reaction{reaction:00} manifest.");
        foreach (int header in (int[])[5, 8])
        {
            if (rows[header].Resource is not null)
                throw new InvalidDataException($"Reaction{reaction:00} row {header} is not a group header.");
            int code = rows[header].Value % 1000;
            bool supported = character == DuelCharacter.Kaiba ? code is >= 0 and <= 8 : character == DuelCharacter.Yugi ? code is >= 0 and <= 3 : code switch
            {
                0 or 1 or 2 or 9 or 3 or 8 or 10 or 4 or 7 or 11 or 12 => true,
                13 => rows.Count > header + 2 && rows[header + 1].Resource is not null && rows[header + 2].Resource is not null,
                _ => false
            };
            if (!supported)
                throw new NotSupportedException($"Reaction{reaction:00} group code {rows[header].Value} is not ported.");
        }
        return new(character, reaction, [.. rows]);
    }

    /// <summary>Code 13 (0041774E): a tall strip scrolls behind the character, seen where the mask is white; the mask has the
    /// size of the base bitmap. Null for the other banks.</summary>
    public (string Mask, string Strip)? Backdrop => new[] { 5, 8 }.Where(header => rows[header].Value % 1000 == 13)
        .Select(header => ((string, string)?)(rows[header + 1].Resource!, rows[header + 2].Resource!)).FirstOrDefault();

    /// <summary>The strip row shown at the top of the mask: from its bottom end up to 0 while the voice lasts, in no less than
    /// 32 updates.</summary>
    public static int BackdropRow(int counter, int voiceUpdates, int maskHeight, int stripHeight)
    {
        int weight = Math.Min(0x100, (counter << 8) / Math.Max(0x100, voiceUpdates * 8));
        return (stripHeight - maskHeight) * (0x100 - weight) / 0x100;
    }

    /// <summary>00416B80: the primary voice length in ms divided by 33; 32 when there is no length.</summary>
    public static int VoiceUpdates(double? voiceMilliseconds)
    {
        int updates = voiceMilliseconds is { } ms ? (int)ms / 33 : 0;
        return updates < 1 ? 32 : updates;
    }

    /// <summary>The layers drawn over the base for one Draw: counter = reaction counter (8 per Update), scene = the
    /// global scene state 005F2FB4, voiceUpdates = <see cref="VoiceUpdates"/>.</summary>
    /// <param name="cosine">The game's 512-entry cosine table (16.16), for Kaiba's code 5; without it, that group is not drawn.</param>
    public IReadOnlyList<Layer> Sample(int counter, uint scene, int voiceUpdates, IReadOnlyList<int>? cosine = null)
    {
        if (!Character.IsJoey) return SampleElsewhere(counter, scene, voiceUpdates, cosine);
        var drawn = new List<Layer>();
        int t = counter / 8;
        int start = Math.Min(voiceUpdates / 2, 16);
        void Draw(int row, CardPoint? at = null)
        {
            if (row < rows.Length && rows[row].Resource is { } resource)
                drawn.Add(new(resource, at ?? Add(Origin, rows[row].Offset)));
        }
        for (int group = 0; group < 2; group++)
        {
            int header = 5 + 3 * group, first = header + 1;
            int value = rows[header].Value, code = value % 1000;
            switch (code)
            {
                case 1 or 2 or 9:
                {
                    int pick = ((scene >> 1) & 3) switch { 0 => -1, 2 => 1, _ => 0 };
                    if (code == 2 && (scene & 0x18) != 0) break;
                    if (code == 9) pick = (scene & 0x18) != 0 ? 1 : -pick;
                    if (pick >= 0) Draw(first + pick);
                    break;
                }
                case 3 or 8 or 10:
                {
                    if (t < start) break;
                    int frames = Math.Max(2, value / 1000);
                    int frame = Math.Min((t - start) / 2, frames - 1);
                    if (code == 10) Draw(first + 2 + frame);
                    Draw(first + frame);
                    break;
                }
                case 4:
                    if (voiceUpdates / 2 <= t) Draw(first);
                    break;
                case 7:
                    // 00417444: a new frame every three updates from the eighth on; the last one stays.
                    if ((t - 8) / 3 is >= 0 and var step && t >= 6) Draw(Math.Min(first + step, rows.Length - 1));
                    break;
                case 11:
                {
                    int weight = t < start ? (t << 8) / Math.Max(1, start) : 0x100;
                    CardPoint a = rows[first].Offset, b = rows[first + 1].Offset;
                    Draw(first, Add(Origin, new((a.X * (0x100 - weight) + b.X * weight) >> 8,
                        (a.Y * (0x100 - weight) + b.Y * weight) >> 8)));
                    break;
                }
                case 12:
                {
                    int span = rows.Length - (header + 2) + 1;
                    int frame = span > 0 ? t / 3 % span : 0;
                    if (frame > 0) Draw(first + frame);
                    break;
                }
            }
        }
        return drawn;
    }

    /// <summary>0040E740 of kaiba_pc.exe and 0040D890 of yugi_pc.exe.</summary>
    private IReadOnlyList<Layer> SampleElsewhere(int counter, uint scene, int voiceUpdates, IReadOnlyList<int>? cosine)
    {
        var drawn = new List<Layer>();
        bool kaiba = Character == DuelCharacter.Kaiba;
        int t = counter / 8;
        void Draw(int row, int alpha = 256, bool clipped = false)
        {
            if (row < rows.Length && rows[row].Resource is { } resource)
                drawn.Add(new(resource, Add(Origin, rows[row].Offset), alpha, Clipped: clipped));
        }
        for (int group = 0; group < 2; group++)
        {
            int header = 5 + 3 * group, first = header + 1, flag = rows[header].Value / 1000;
            switch (rows[header].Value % 1000)
            {
                case 2 when (scene & 0x18) != 0: break;
                case 1 or 2:
                    if (((scene >> 1) & 3) switch { 0 => -1, 2 => 1, _ => 0 } is >= 0 and var pick) Draw(first + pick);
                    break;
                case 3 when !kaiba:
                    // The eyes close once, sixteen updates in.
                    if (counter >= 0x80) Draw(first + (counter - 0x80 >= 2 ? 1 : 0));
                    break;
                case 3 or 8 when voiceUpdates / 2 is var start && t >= start:
                    Draw(first + Math.Min((t - start) / (rows[header].Value % 1000 == 3 ? 2 : 1), Math.Max(2, flag) - 1));
                    break;
                case 4 when t >= voiceUpdates / 2:
                    Draw(first);
                    break;
                case 5 when cosine is not null && rows[first].Resource is { } breath:
                    // Two puffs, half a cycle apart, growing and fading from the first point to the second.
                    for (int half = 0; half < 0x80; half += 0x40)
                    {
                        int at = counter / 2 + half, phase = at & 0x7f;
                        int along = cosine[(phase - 0x80) & 0x1ff] >> 8, seen = cosine[((2 * at & 0xff) - 0x80) & 0x1ff] >> 8;
                        CardPoint a = rows[first].Offset, b = rows[first + 1].Offset;
                        drawn.Add(new(breath, Add(Origin, new((a.X * (0x100 - along) + b.X * along) >> 8, (a.Y * (0x100 - along) + b.Y * along) >> 8)),
                            seen, phase + 0x80));
                    }
                    break;
                case 6:
                    // Another picture of the same size comes over the first.
                    Draw(first, Math.Min(256, counter / 2), clipped: true);
                    break;
                case 7:
                    if ((t - 8) / 3 is >= 0 and var step && t >= 6) Draw(Math.Min(first + step, rows.Length - 1));
                    break;
            }
        }
        return drawn;
    }

    private static CardPoint Add(CardPoint a, CardPoint b) => new(a.X + b.X, a.Y + b.Y);
}

/// <summary>Internal sound requests 0x10000025..0x1000006D are Joey's voices: the 16-byte table that starts four
/// entries before 005EFD88 names Joey_(n - 0x24).wav for 0x25..0x6C and Joey_74.wav for 0x6D (read from the PE).</summary>
public static class NativeJoeyVoice
{
    public static string? Path(uint request)
    {
        if ((request & 0xf0000000u) != 0x10000000u) return null;
        int index = (int)(request & 0xfff);
        if (index is < 0x25 or > 0x6d) return null;
        int number = index == 0x6d ? 74 : index - 0x24;
        return DuelSoundAssets.InternalPrefix + $"joey_{number:00}.wav";
    }
}
