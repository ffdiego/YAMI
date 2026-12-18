namespace Joey.LookAndFeel;

/// <summary>
/// Ground Collapse on the field object (ctor 00449330, vtable 005DB060, DAT_005F3244; sprites j\duel\effect\chinka.txt:
/// chinka1..4, then chinka_mark1/2 as indices 4 and 5, the blank line assumed skipped like the other manifests).
/// <list type="bullet">
/// <item>Blocked Monster Zones: 00569FC0 builds a mask of the 2×5 Monster Zones that 00569E10 finds blocked (a face-up
/// resource 0x528 aimed at the zone, or a held monster) and 004497D0 starts a 3-bit counter at 1 for each new zone (0
/// when it frees up). The Draw 00449850 blits frame counter/2 centred on the zone (virtual +0x50, intensity 0x100) and
/// then raises the counter up to 7: chinka1, 2, 2, 3, 3, 4, then chinka4 held.</item>
/// <item>The pointer (opcode 0x08 with 0x10000, handler 00404460): the step c (00A558AC &amp; 0x7F) rises by one per
/// update and ends past 0xE (15 updates per zone); while c &amp; 2, 00449780 stores the zone in +0x20, and the Draw
/// blits chinka_mark2 turned by −4·005F2FB4 and chinka_mark1 turned by −8·005F2FB4 (00422840, scale 0x10000) at the
/// zone's centre, then clears +0x20.</item>
/// </list>
/// </summary>
public static class NativeZoneCollapse
{
    public const string Manifest = @"j\duel\effect\chinka.txt";
    public static readonly string[] Frames =
    [
        @"j\duel\effect\chinka1.yga", @"j\duel\effect\chinka2.yga",
        @"j\duel\effect\chinka3.yga", @"j\duel\effect\chinka4.yga",
    ];
    public const string OuterMark = @"j\duel\effect\chinka_mark2.yga", InnerMark = @"j\duel\effect\chinka_mark1.yga";
    public const int MarkCounterStart = 1, MarkCounterEnd = 7, PointerUpdates = 15;

    /// <summary>The chinka frame for a zone's counter (1..7).</summary>
    public static int Frame(int counter) => Math.Clamp(counter, MarkCounterStart, MarkCounterEnd) / 2;

    public static int Advance(int counter, int updates) => Math.Min(MarkCounterEnd, counter + Math.Max(0, updates));

    /// <summary>Whether the pointer shows on this update of a zone (1..15).</summary>
    public static bool PointerShown(int step) => step is >= 1 and < PointerUpdates && (step & 2) != 0;

    public static int OuterMarkAngle(uint scene) => unchecked((int)(0u - 4u * scene)) & 0x1FF;
    public static int InnerMarkAngle(uint scene) => unchecked((int)(0u - 8u * scene)) & 0x1FF;
}
