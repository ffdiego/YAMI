namespace Joey.LookAndFeel;

/// <summary>
/// The hand shuffle (opcode 0xC6). 00406060 gives every hand card object mode 5 with counter 0x200 (+0x18/+0x1C) and
/// waits until no object is busy (0041D050); 00418B60 lowers the counter by 0x10 per update, so the shuffle lasts 32.
/// For a hand card (region 0x0B) the mode-5 branch of 00418EF0 takes c = cos[(counter/2 − 0x80) &amp; 0x1FF], 0 → 1 → 0,
/// and draws the card centred at x + ((DAT_005DB570 − x)·c·2 &gt;&gt; 16), y ± c·h &gt;&gt; 16: at the peak every card sits at
/// its mirror around the board's centre (525) and one card height down (near hand) or up (far hand). At counter 0x100
/// the object takes its new card (virtual +0x10).
/// </summary>
public static class NativeHandShuffle
{
    public const int StartCounter = 0x200, CounterStep = 0x10, SwapCounter = 0x100;
    /// <summary>DAT_005DB570: the board's centre X.</summary>
    public const int MirrorX = 525;

    public static int Counter(int updates) => Math.Max(0, StartCounter - CounterStep * Math.Max(0, updates));

    public static bool Active(int updates) => Counter(updates) > 0;

    /// <summary>Whether the objects already show the shuffled order.</summary>
    public static bool ShowsNewOrder(int updates) => Counter(updates) <= SwapCounter;

    /// <summary>The displacement of a hand card's centre after <paramref name="updates"/> updates.</summary>
    public static CardPoint Offset(CardPoint center, int height, bool nearSide, int updates, IReadOnlyList<int> cosine)
    {
        int c = cosine[(Counter(updates) / 2 - 0x80) & 0x1FF];
        int dx = (MirrorX - center.X) * c * 2 >> 16;
        int dy = (nearSide ? 1 : -1) * c * height >> 16;
        return new(dx, dy);
    }
}
