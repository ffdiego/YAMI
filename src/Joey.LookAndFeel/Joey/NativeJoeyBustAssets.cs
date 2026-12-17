namespace Joey.LookAndFeel;

/// <summary>Joey's bust resources in the DAT. Which bust and voice to play is the persona's decision (Joey.AI
/// JoeyPersona); this only maps the request to Joey's files.</summary>
public static class NativeJoeyBustAssets
{
    public const string Prefix = @"j\bust_up\";
    public const string StartManifest = Prefix+"start.txt";

    /// <summary>00415C90: the result bust manifest by native result code (2 lose, 3 draw, else win).</summary>
    public static string ResultManifest(int nativeResult) => Prefix+(nativeResult switch
    {
        2 => "lose.txt",
        3 => "draw.txt",
        _ => "win.txt"
    });

    /// <summary>00403310: the summon cut-in of signature 1 (Red-Eyes, 0x51) or 2 (0x2E8).</summary>
    public static string? SignatureManifest(int signature) => signature switch
    {
        1 => Prefix+"summon.txt",
        2 => Prefix+"summon2.txt",
        _ => null
    };
}
