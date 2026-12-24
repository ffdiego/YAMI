using Joey.Core;
using Joey.LookAndFeel;

/// <summary>
/// The opponent's voice lengths from the Voice.dat WAV headers (fmt byte rate and data size), the value 00416B80 divides by 33
/// through the duration table 005C0F80. Read whether or not audio plays, so a reaction holds the queue for the same
/// number of updates with --no-audio (the replay timing harness) as with sound.
/// </summary>
internal sealed class JoeyVoiceLengths : IDisposable
{
    readonly Archive archive;
    readonly Dictionary<string, double?> cache = new(StringComparer.OrdinalIgnoreCase);

    private JoeyVoiceLengths(Archive archive) => this.archive = archive;

    internal static JoeyVoiceLengths? Open(string? explicitPath, string? dataPath)
    {
        string? path = explicitPath ?? (dataPath is null ? null : GameFiles.VoiceOf(dataPath));
        if (string.IsNullOrWhiteSpace(path)) return null;
        try { return new(new Archive(path)); }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine("[voice] Lengths unavailable: " + ex.Message);
            return null;
        }
    }

    /// <param name="voice">The entry in Voice.dat (<see cref="DuelCharacter.Voice"/>).</param>
    internal double? Milliseconds(string? voice)
    {
        if (voice is null) return null;
        if (cache.TryGetValue(voice, out var known)) return known;
        double? ms;
        try { ms = NativeWaveInfo.ReadVoiceArchiveEntry(archive.Read(voice), out _).ByteRateDurationMilliseconds; }
        catch (Exception ex) when (ex is IOException or InvalidDataException or KeyNotFoundException or OverflowException) { ms = null; }
        cache[voice] = ms;
        return ms;
    }

    public void Dispose() => archive.Dispose();
}
