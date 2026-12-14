namespace Joey.LookAndFeel;

/// <summary>
/// The native type-5 window that picks Attributes (005BF9A0(5, count, mask) → constructor 00442640, vtable 005DAEF8,
/// sprite bank duel/card/icon.txt), as a presentation model independent of raylib and of the Core. Read from
/// joey_pc.exe (SHA256 db8fe7b7…, VA); evidence in RE/scripts/completed/98-*.sh and docs/plans/VISUALS.md (V55).
///
/// - The frame, opening drop, text reveal and closing rise are the shared dialog base (00487E70, Update 004880E0,
///   Draw 00488100): see <see cref="NativeYesNoDialog"/>. No buttons; the height is the text block + 0x40.
/// - Icon i (0 LIGHT … 5 WIND, sprite i of icon_zokusei.bmp) sits at X = centre X + (i − 3)·0x20,
///   Y = centre Y − 0x10 (00442A10), drawn at twice its size (Draw 00442DF0).
/// - Opacity (00442DF0): 0x100 for a chosen icon (+10h), which blinks while the blink counter (+190h, counted by
///   Update 00442C00 once a pick exists) has bit 1 set; otherwise 0x20 outside the still-available mask (+19Ch),
///   0x80 when available and not under the pointer (+188h), 0x100 under the pointer.
/// - A click (00442A70) on an available icon moves its bit from available to chosen and plays 0044EF40(1); the
///   window closes once <c>count</c> picks are made. The arrows (005664A0(3/4)) move the pointer to the icon
///   before/after the hovered one (wrapping) and play 0044EF40(0).
/// - The hovered icon's name (004025B0(i + 1) → dlg text 0x213 + i) is drawn in 0x80FF80, font 0x12, centred on
///   the window at Y = centre Y + 0x18.
/// </summary>
public sealed class NativeAttributeDialog(int count, int mask)
{
    public const int ExtraHeight = 0x40;
    public const int DialogTextId = 0xF2;
    public const int FirstNameTextId = 0x213;
    public const int Icons = 6;
    public const int IconStep = 0x20;
    public const int IconRise = 0x10;
    public const int IconScale = 2;
    public const int NameDrop = 0x18;
    public const int NameColorRef = 0x80FF80;
    public const int NameFontSize = 0x12;
    public const int OpaqueAlpha = 0x100;
    public const int UnavailableAlpha = 0x20;
    public const int IdleAlpha = 0x80;

    public int Count { get; } = count;
    public int Available { get; private set; } = mask;
    public int Chosen { get; private set; }
    public int Picks { get; private set; }
    public int BlinkCounter { get; private set; }
    public int Hovered { get; set; } = -1;
    public int Counter { get; private set; } = NativeYesNoDialog.OpeningCounter;
    public bool Settled => Counter == 0;
    public bool Closing => Counter < 0;
    public bool Closed { get; private set; }
    public bool Complete => Picks >= Count;
    public int RevealedUnits { get; private set; }

    /// <summary>One native Update (shared base, then the blink counter).</summary>
    public void Update()
    {
        if (Closed) return;
        if (Counter > 0)
        {
            Counter -= NativeYesNoDialog.CounterStep;
            if (Counter == 0) RevealedUnits++;
            return;
        }
        if (Counter < 0)
        {
            Counter -= NativeYesNoDialog.CounterStep;
            if (Counter < -0xFF) Closed = true;
            return;
        }
        RevealedUnits++;
        if (Picks != 0) BlinkCounter++;
        if (Complete) Counter = -1;
    }

    /// <summary>A click on icon <paramref name="index"/>; true when it was an available pick.</summary>
    public bool Pick(int index)
    {
        if (!Settled || Complete || index is < 0 or >= Icons || (Available & (1 << index)) == 0) return false;
        Available ^= 1 << index;
        Chosen |= 1 << index;
        Picks++;
        BlinkCounter = 0;
        return true;
    }

    /// <summary>The icon an arrow key moves to from the hovered one (left: previous, right: next, both wrapping).</summary>
    public int Step(bool right) =>
        right ? (Hovered < 5 ? Hovered + 1 : 0) : (Hovered < 1 ? 5 : Hovered - 1);

    /// <summary>The alpha (0x100 = opaque) of icon <paramref name="index"/> this frame.</summary>
    public int Alpha(int index)
    {
        int bit = 1 << index;
        if ((Chosen & bit) != 0 && (BlinkCounter & 2) == 0) return OpaqueAlpha;
        if ((Available & bit) == 0) return UnavailableAlpha;
        return index == Hovered ? OpaqueAlpha : IdleAlpha;
    }

    public static int FrameHeight(int textBlockHeight)
    {
        int height = textBlockHeight + ExtraHeight;
        return height + (height & 1);
    }

    public static int NameTextId(int index) => FirstNameTextId + index;

    /// <summary>Top-left of icon <paramref name="index"/> (00442A10).</summary>
    public static (int X, int Y) IconOrigin(int index, int centerX, int centerY) =>
        (centerX + (index - 3) * IconStep, centerY - IconRise);
}
