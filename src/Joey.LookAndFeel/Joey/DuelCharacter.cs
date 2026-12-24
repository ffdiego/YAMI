using System.Globalization;

namespace Joey.LookAndFeel;

/// <summary>
/// Where one opponent's pictures and voices are: Joey's in Joey the Passion, Kaiba's in Kaiba the Revenge and Yugi's in Yugi the
/// Destiny, each in its own <c>data.dat</c> and <c>Voice.dat</c>. What the character answers is the persona's decision (Joey.AI);
/// its requests 0x100000NN mean a different file in each game. The entry names of the three games never collide.
/// </summary>
public sealed class DuelCharacter
{
    public string Id { get; }
    public string Name { get; }
    /// <summary>The title of his game.</summary>
    public string Game { get; }
    /// <summary>The folder of the busts in <c>data.dat</c>.</summary>
    public string Prefix { get; }
    /// <summary>The reactions there are; 0, the voice alone, is not among them.</summary>
    public IReadOnlyList<int> Reactions { get; }
    /// <summary>The request of the first of the three opening voices.</summary>
    public uint OpeningVoice { get; }
    private readonly Func<int, string> manifest;
    private readonly Func<int, string?> voice;
    private readonly uint lastVoice;

    private DuelCharacter(string id, string name, string game, string prefix, int[] reactions, Func<int, string> manifest, uint openingVoice, uint lastVoice, Func<int, string?> voice)
    {
        (Id, Name, Game, Prefix, Reactions, OpeningVoice, this.lastVoice) = (id, name, game, prefix, Array.AsReadOnly(reactions), openingVoice, lastVoice);
        (this.manifest, this.voice) = (manifest, voice);
    }

    public static DuelCharacter Joey { get; } = new("joey", "Joey", "Joey the Passion", NativeJoeyBustAssets.Prefix, [1, 2, 4, 5, 6, 7, 8, 10, 12, 13],
        reaction => $"reaction{reaction:00}.txt", 0x10000025, 0x1000006d, index => NativeJoeyVoice.Path(0x10000000u | (uint)index));

    /// <summary>kaiba_pc.exe: the voice table names ka01.wav for 0x21 up to ka69.wav for 0x65.</summary>
    public static DuelCharacter Kaiba { get; } = new("kaiba", "Kaiba", "Kaiba the Revenge", @"k\bust_up\", [1, 2, 3, 5, 6, 7, 8, 9, 10, 11, 12],
        reaction => $"reaction{reaction:00}.txt", 0x10000021, 0x10000065, index => $@"kaiba\english\internal\ka{index - 0x20:00}.wav");

    /// <summary>yugi_pc.exe: yugi_01.wav for 0x1E up to yugi_72.wav for 0x65. Its seven reactions are called o1 to o4 (the
    /// opponent did something) and d1 to d3 (damage); here they are 1 to 4 and 5 to 7.</summary>
    public static DuelCharacter Yugi { get; } = new("yugi", "Yugi", "Yugi the Destiny", @"y\bust_up\", [1, 2, 3, 4, 5, 6, 7],
        reaction => reaction <= 4 ? $"reaction_o{reaction}.txt" : $"reaction_d{reaction - 4}.txt", 0x1000001e, 0x10000065,
        index => $@"yugi\english\internal\yugi_{index - 0x1d:00}.wav");

    public static IReadOnlyList<DuelCharacter> All { get; } = Array.AsReadOnly([Joey, Kaiba, Yugi]);

    public static DuelCharacter? Find(string? id) => All.FirstOrDefault(character => character.Id.Equals(id, StringComparison.OrdinalIgnoreCase));

    public bool IsJoey => this == Joey;

    public bool Owns(string resource) => resource.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase);

    /// <summary>An entry of a manifest, in English.</summary>
    public string Resource(string path) => Prefix + path.Replace('/', '\\').Replace('?', 'e');

    public string ReactionManifest(int reaction) => Prefix + manifest(reaction);

    /// <summary>The first folder of the voices in <c>Voice.dat</c>, for the characters who have a <c>Voice.dat</c> of their own.</summary>
    public string? VoiceFolder => IsJoey ? null : Id + '\\';

    /// <summary>The voice of an Internal sound request, or null when it is not one of the character's.</summary>
    public string? Voice(uint request) => (request & 0xfffff000u) == 0x10000000u && request >= OpeningVoice && request <= lastVoice
        ? voice((int)(request & 0xfff)) : null;

    public IEnumerable<string> Voices
    {
        get
        {
            for (uint request = OpeningVoice; request <= lastVoice; request++)
                if (Voice(request) is { } path) yield return path;
        }
    }

    /// <summary>The rows of a bust manifest: the file, or null for null.bmp, and the number after it.</summary>
    public IReadOnlyList<(string? Resource, int Value)> ReadManifest(string text) => [.. text.Split('\n')
        .Select(line => line.Split("//", 2)[0].Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        .Where(words => words.Length > 0)
        .Select(words => (words[0].Equals("null.bmp", StringComparison.OrdinalIgnoreCase) ? null : Resource(words[0]),
            words.Length < 2 ? 0 : int.TryParse(words[1], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int value) ? value
                : throw new InvalidDataException("Invalid number in a bust manifest: " + words[1])))];
}
