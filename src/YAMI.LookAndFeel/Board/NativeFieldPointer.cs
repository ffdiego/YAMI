namespace YAMI.LookAndFeel;

/// <summary>
/// The pointer at a picked field card (opcode 0x08 without 0x10000, handler 00404460). The handler takes the card
/// object of (side, region B &amp; 0xFF, slot B &gt;&gt; 8) through 0041CEE0, sets mode 1 with counter 0x100 (+0x18/+0x1C)
/// and waits until its Update (00418B60) clears the mode: 0x10 per update, 16 updates, 17 with the handler's own.
/// While mode 1 runs, the Draw 00418EF0 lights the card when (counter &gt;&gt; 5) &amp; 1: the card is blitted again over
/// itself additively at 0x40 (renderer virtual +0xAC) and the selection frame of 005F2FD8 is drawn on it, as for the
/// hovered card. Lit two updates, dark two.
/// </summary>
public static class NativeFieldPointer
{
    public const int StartCounter = 0x100, CounterStep = 0x10;
    /// <summary>The additive intensity of the second blit, out of 0x100.</summary>
    public const int Intensity = 0x40;

    public static int Counter(int updates) => Math.Max(0, StartCounter - CounterStep * Math.Max(0, updates));

    public static bool Active(int updates) => Counter(updates) > 0;

    public static bool Lit(int updates) => Active(updates) && ((Counter(updates) >> 5) & 1) != 0;
}
