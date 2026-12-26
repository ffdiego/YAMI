namespace YAMI.LookAndFeel;

/// <summary>One picture of Kaiba's or Yugi's opening and result scenes. A null resource is a black rectangle.</summary>
/// <param name="Window">The part of the 800x600 screen it is seen through; null is all of it.</param>
public readonly record struct SceneLayer(string? Resource, int X, int Y, (int X, int Y, int Width, int Height)? Window = null);

/// <summary>
/// Kaiba's and Yugi's greeting (start.txt) and what they say at the end (win.txt, lose.txt, draw.txt), as lists of pictures for one
/// Draw. Each game composes them its own way, but both count as Joey's do, so <see cref="NativeOpeningPlayback"/> and
/// <see cref="NativeResultPlayback"/> drive them. Kaiba: kaiba_pc.exe 0040D950/0040DA70 and 0040E280/0040E340. Yugi:
/// yugi_pc.exe 0040CC50/0040CEB0 and 0040D400/0040D580.
/// </summary>
public sealed class CharacterScene
{
    public DuelCharacter Character { get; }
    /// <summary>0 the opening; else the native result, 1 win, 2 lose, 3 draw (of the player).</summary>
    public int Result { get; }
    private readonly IReadOnlyList<(string? Resource, int Value)> rows;

    private CharacterScene(DuelCharacter character, int result, IReadOnlyList<(string? Resource, int Value)> rows) =>
        (Character, Result, this.rows) = (character, result, rows);

    public static string Manifest(DuelCharacter character, int result) => character.Prefix + result switch
    {
        0 => "start.txt",
        2 => "lose.txt",
        3 => "draw.txt",
        _ => "win.txt",
    };

    public static CharacterScene Parse(DuelCharacter character, int result, string text, IEnumerable<string> archiveNames)
    {
        if (character.IsJoey) throw new ArgumentException("Joey's scenes have their own banks.", nameof(character));
        var rows = character.ReadManifest(text);
        int variants = result == 0 ? 3 : rows.Count > 0 ? rows[0].Value % 1000 : 0;
        if (variants is < 1 or > 3 || rows.Count < (result != 0 ? 9 + variants : character == DuelCharacter.Kaiba ? 11 : 10))
            throw new InvalidDataException($"Incomplete manifest {Manifest(character, result)}.");
        var names = new HashSet<string>(archiveNames, StringComparer.OrdinalIgnoreCase);
        if (rows.Select(row => row.Resource).OfType<string>().FirstOrDefault(name => !names.Contains(name)) is { } missing)
            throw new InvalidDataException("Missing scene resource: " + missing);
        return new(character, result, rows);
    }

    public int VariantCount => Result == 0 ? 3 : rows[0].Value % 1000;

    /// <summary>The pictures it can show: the other two lines of the character are left out.</summary>
    public IEnumerable<string> Resources(int variant) => rows
        .Where((_, row) => row < FirstLine || row == FirstLine + variant || row >= FirstLine + VariantCount)
        .Select(row => row.Resource).OfType<string>().Where(resource => !resource.Contains("dummy", StringComparison.OrdinalIgnoreCase)).Distinct();

    private int FirstLine => Result == 0 ? 7 : 9;

    /// <summary>The size of a picture, which the scenes place others by.</summary>
    public delegate (int Width, int Height) Measure(string resource);

    /// <param name="scene">The global Update count, which moves the noise over Kaiba's picture.</param>
    public IReadOnlyList<SceneLayer> Sample(int counter, int variant, uint scene, IReadOnlyList<int> cosine, Measure measure)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(counter);
        if (variant < 0 || variant >= VariantCount) throw new ArgumentOutOfRangeException(nameof(variant));
        var layers = new List<SceneLayer>();
        if (Result == 0) Opening(layers, counter, variant, measure);
        else if (Character == DuelCharacter.Kaiba) KaibaResult(layers, counter, variant, scene, cosine, measure);
        else YugiResult(layers, counter, variant, measure);
        return layers;
    }

    private CardPoint At(int row) => new(rows[row].Value / 1000, rows[row].Value % 1000);

    private void Add(List<SceneLayer> layers, int row, int x = 0, int y = 0, (int, int, int, int)? window = null)
    {
        if (rows[row].Resource is { } resource) layers.Add(new(resource, x, y, window));
    }

    // 0059DAF0 and 00590A60: the mouth, one picture in every eight counts.
    private static int Mouth(int counter, int half) => counter >= NativeOpeningPlayback.ExitStart ? -1 : ((counter >> 3) & 3) switch { 0 => -1, 2 => half + 1, _ => half };

    private void Opening(List<SceneLayer> layers, int counter, int variant, Measure measure)
    {
        bool kaiba = Character == DuelCharacter.Kaiba;
        var stand = At(2);
        int x = stand.X + Math.Max(0, (0x60 - counter) * 16);
        Add(layers, 0);
        if (counter > NativeOpeningPlayback.VoiceCounter)
        {
            // Yugi's light behind him goes on and off at the end.
            if (!kaiba && (counter < NativeOpeningPlayback.ExitStart || (Math.Max(NativeOpeningPlayback.ExitStart, counter - 4) & 0x10) == 0)) Add(layers, 1);
            Add(layers, 2, stand.X, stand.Y);
            Add(layers, 7 + variant);
        }
        else Add(layers, 2, x, stand.Y);
        if (counter >= NativeOpeningPlayback.VoiceCounter)
        {
            int eyes = (kaiba ? counter & 0xffff : counter) == NativeOpeningPlayback.VoiceCounter ? 3 : 4;
            Add(layers, eyes, x + At(eyes).X, stand.Y + At(eyes).Y);
        }
        if (Mouth(counter, 5) is >= 0 and var mouth) Add(layers, mouth, x + At(mouth).X, stand.Y + At(mouth).Y);
        if (!kaiba || rows[10].Resource is not { } words) return;
        // Four characters ("ready") and a cursor, a fifth of the picture each: the cursor blinks all along and types them at the end.
        var (width, height) = measure(words);
        int letter = width / 5, typed = Math.Clamp((counter - NativeOpeningPlayback.ExitStart) >> 4, 0, 4);
        var corner = At(10);
        if (typed > 0) Add(layers, 10, corner.X, corner.Y, (corner.X, corner.Y, letter * typed, height));
        if ((counter & 0x20) != 0) Add(layers, 10, corner.X + letter * (typed - 4), corner.Y, (corner.X + letter * typed, corner.Y, letter, height));
    }

    private void KaibaResult(List<SceneLayer> layers, int counter, int variant, uint scene, IReadOnlyList<int> cosine, Measure measure)
    {
        // At 0x60 everything but the words becomes one picture.
        Add(layers, counter > NativeResultPlayback.VoiceCounter ? 8 : 0);
        if (counter > 4 && rows[1].Resource is { } noise)
        {
            int height = measure(noise).Height;
            Add(layers, 1, 0, (int)(scene * 8 % (uint)(height + 600)) - height);
        }
        if (counter >= 0x40)
        {
            var stand = At(3);
            int width = measure(rows[3].Resource!).Width, travel = Math.Min(counter - 0x40, 0x20) * width >> 5;
            int x = (rows[0].Value / 1000 & 1) != 0 ? stand.X - travel + width : travel - width + stand.X;
            Add(layers, 3, x, stand.Y);
            foreach (int face in new[] { 4, 6 })
            {
                var at = At(face);
                int? picture = rows[face + 1].Value switch
                {
                    1 when counter >= 0x60 && Mouth(counter, face) is >= 0 and var mouth => mouth,
                    // 0059DB20: four pictures, there and back.
                    2 => face + (counter >= NativeResultPlayback.ExitStart ? 0 : (counter / 4 % 6) switch { 4 => 2, 5 => 1, var step => step }),
                    3 => face,
                    _ => null,
                };
                if (picture is { } row) Add(layers, row, x + at.X, stand.Y + at.Y);
            }
        }
        if (counter <= NativeResultPlayback.VoiceCounter) return;
        var line = At(9 + variant);
        Add(layers, 9 + variant, line.X, line.Y);
        var (bannerWidth, bannerHeight) = measure(rows[2].Resource!);
        int corner = rows[2].Value, left = corner is 2 or 4 ? 800 - bannerWidth : 0, top = corner is 3 or 4 ? 600 - bannerHeight : 0;
        int along = cosine[(Math.Min(counter - 0x60, 0x40) * 2 - 0x80) & 0x1ff] * bannerWidth >> 16;
        Add(layers, 2, left + bannerWidth / 2 < 400 ? left + along - bannerWidth : left + bannerWidth - along, top);
    }

    private void YugiResult(List<SceneLayer> layers, int counter, int variant, Measure measure)
    {
        if (counter <= 4)
        {
            layers.Add(new(null, 0, 0, (0, 0, 800, 600)));
            return;
        }
        if (counter > NativeResultPlayback.VoiceCounter)
        {
            Add(layers, 8);
            var line = At(9 + variant);
            Add(layers, 9 + variant, line.X, line.Y);
        }
        else
        {
            Add(layers, 0);
            var mask = At(1);
            int height = measure(rows[1].Resource!).Height, x = mask.X - (counter - 4) * 32, bottom = mask.Y + height;
            if (counter <= 0x20)
            {
                // The band across the middle opens towards the left.
                if (x + 1 > 0) layers.Add(new(null, 0, 0, (0, mask.Y, x + 1, height)));
                Add(layers, 1, x, mask.Y);
            }
            int slide = Math.Min(0, (counter - 4) * 16 - 800);
            if (counter <= 0x40)
            {
                foreach (var band in new[] { (0, 0, 800, mask.Y), (0, bottom, 800, 600 - bottom) })
                {
                    Add(layers, 0, slide, 0, band);
                    Add(layers, 2, slide, 0, band);
                }
                Add(layers, 2, slide, 0, (0, mask.Y, 800, height));
            }
            else Add(layers, 2);
            if (counter >= 0x40) Add(layers, 3, Math.Min(0, (counter - 0x40) * 16 - 500));
        }
        if (counter < 0x60) return;
        int eyes = counter == 0x60 ? 4 : 5;
        Add(layers, eyes, At(eyes).X, At(eyes).Y);
        if (Mouth(counter, 6) is >= 0 and var mouth) Add(layers, mouth, At(mouth).X, At(mouth).Y);
    }
}
