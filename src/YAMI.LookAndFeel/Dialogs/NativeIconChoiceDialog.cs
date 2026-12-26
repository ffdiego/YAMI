namespace YAMI.LookAndFeel;

/// <summary>
/// The native icon-choice windows of the duel: type 5 (Attributes, <see cref="NativeAttributeDialog"/>) and type 4
/// (Monster Types, <see cref="NativeTypeDialog"/>). Both are built on the shared dialog base (00487E70, Update 004880E0,
/// Draw 00488100; see <see cref="NativeYesNoDialog"/>), load duel/card/icon.txt, draw each icon at twice its size, hit-test
/// the drawn box [X, X + 2w) × [Y, Y + 2h) (004420D0), move the pointer to the next icon with the arrows (005664A0(3/4) →
/// 0047FC80 at the icon + 0x10, 0044EF40(0)) and, once the last pick is made (0044EF40(1)), blink for 16 Updates before
/// they report done (00442210: +190h &gt; 0xF). The hovered icon's name is drawn in 0x80FF80, font 0x12, centred.
/// </summary>
public interface INativeIconChoiceDialog
{
    int Icons { get; }
    int Hovered { get; set; }
    int Counter { get; }
    bool Settled { get; }
    bool Closed { get; }
    bool Complete { get; }
    int RevealedUnits { get; }
    /// <summary>The Core answer: the picked mask (Attributes) or the picked index (Types).</summary>
    int Answer { get; }
    int DialogTextId { get; }
    string IconResource { get; }
    int IconFrames { get; }
    int NameDrop { get; }
    int FrameHeight(int textBlockHeight);
    int NameTextId(int index);
    (int X, int Y) IconOrigin(int index, int centerX, int centerY);
    int Alpha(int index);
    bool Pick(int index);
    int Step(bool right);
    void Update();
}

/// <summary>Shared Update of the icon-choice windows: opening drop, text reveal, the blink after the last pick, rise.</summary>
public abstract class NativeIconChoiceDialog : INativeIconChoiceDialog
{
    public const int IconScale = 2;
    public const int NameColorRef = 0x80FF80;
    public const int NameFontSize = 0x12;
    public const int OpaqueAlpha = 0x100;
    public const int IdleAlpha = 0x80;
    public const int BlinkUpdates = 0x10;

    public abstract int Icons { get; }
    public abstract int Answer { get; }
    public abstract int DialogTextId { get; }
    public abstract string IconResource { get; }
    public abstract int IconFrames { get; }
    public abstract int NameDrop { get; }
    protected abstract int ExtraHeight { get; }
    public abstract int NameTextId(int index);
    public abstract (int X, int Y) IconOrigin(int index, int centerX, int centerY);
    public abstract int Alpha(int index);
    public abstract bool Pick(int index);
    public abstract bool Complete { get; }

    public int Hovered { get; set; } = -1;
    public int BlinkCounter { get; protected set; }
    public int Counter { get; private set; } = NativeYesNoDialog.OpeningCounter;
    public bool Settled => Counter == 0;
    public bool Closing => Counter < 0;
    public bool Closed { get; private set; }
    public int RevealedUnits { get; private set; }

    protected abstract bool Blinking { get; }

    public int FrameHeight(int textBlockHeight)
    {
        int height = textBlockHeight + ExtraHeight;
        return height + (height & 1);
    }

    /// <summary>The icon an arrow key moves to from the hovered one (left: previous, right: next, both wrapping).</summary>
    public int Step(bool right) =>
        right ? (Hovered < Icons - 1 ? Hovered + 1 : 0) : (Hovered < 1 ? Icons - 1 : Hovered - 1);

    /// <summary>One native Update.</summary>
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
        if (Blinking) BlinkCounter++;
        if (Complete && BlinkCounter >= BlinkUpdates) Counter = -1;
    }
}

/// <summary>
/// The native type-5 window that picks Attributes (005BF9A0(5, count, mask) → constructor 00442640, vtable 005DAEF8).
/// Read from joey_pc.exe (SHA256 db8fe7b7…, VA); evidence: collection 98 and docs/plans/VISUALS.md (V55).
///
/// - No buttons; the height is the text block + 0x40.
/// - Icon i (0 LIGHT … 5 WIND, sprite i of icon_zokusei.bmp) sits at X = centre X + (i − 3)·0x20, Y = centre Y − 0x10
///   (00442A10).
/// - Opacity (Draw 00442DF0): 0x100 for a chosen icon (+10h) unless the blink counter (+190h, counted by Update 00442C00
///   while a pick exists, reset by each pick) has bit 1 set; otherwise 0x20 outside the still-available mask (+19Ch),
///   0x80 when available and not under the pointer (+188h), 0x100 under the pointer.
/// - A click (00442A70) on an available icon moves its bit from available to chosen; <c>count</c> picks finish it.
/// - The hovered icon's name is 004025B0(i + 1) → dlg text 0x213 + i, at Y = centre Y + 0x18.
/// </summary>
public sealed class NativeAttributeDialog(int count, int mask) : NativeIconChoiceDialog
{
    public const int TextId = 0xF2;
    public const int FirstNameTextId = 0x213;
    public const int IconCount = 6;
    public const int IconStep = 0x20;
    public const int IconRise = 0x10;
    public const int UnavailableAlpha = 0x20;

    public int Count { get; } = count;
    public int Available { get; private set; } = mask;
    public int Chosen { get; private set; }
    public int Picks { get; private set; }

    public override int Icons => IconCount;
    public override int Answer => Chosen;
    public override int DialogTextId => TextId;
    public override string IconResource => NativeDetailPanel.AttributeIcons;
    public override int IconFrames => NativeDetailPanel.AttributeIconFrames;
    public override int NameDrop => 0x18;
    protected override int ExtraHeight => 0x40;
    public override bool Complete => Picks >= Count;
    protected override bool Blinking => Picks != 0;

    public override bool Pick(int index)
    {
        if (!Settled || Complete || index is < 0 or >= IconCount || (Available & (1 << index)) == 0) return false;
        Available ^= 1 << index;
        Chosen |= 1 << index;
        Picks++;
        BlinkCounter = 0;
        return true;
    }

    public override int Alpha(int index)
    {
        int bit = 1 << index;
        if ((Chosen & bit) != 0 && (BlinkCounter & 2) == 0) return OpaqueAlpha;
        if ((Available & bit) == 0) return UnavailableAlpha;
        return index == Hovered ? OpaqueAlpha : IdleAlpha;
    }

    public override int NameTextId(int index) => FirstNameTextId + index;

    public override (int X, int Y) IconOrigin(int index, int centerX, int centerY) =>
        (centerX + (index - 3) * IconStep, centerY - IconRise);
}

/// <summary>
/// The native type-4 window that picks one Monster Type (005A9870: dlg 0xF1, 005BF9A0(4, 0) → constructor 00441C90,
/// vtable 005DAEC0: Update 00442220, Draw 00442420, click 004420D0). Read from joey_pc.exe (SHA256 db8fe7b7…, VA);
/// evidence: collections 98 and 99.
///
/// - No buttons; the height is the text block + 0x60 (00441DC2).
/// - Icon i (0-19, sprite i of icon_syuzoku.bmp = Type class code i + 1) sits on a 10 × 2 grid:
///   X = centre X + (i mod 10 − 5)·0x20, Y = centre Y − 0x20 + (i div 10)·0x20 (00442050).
/// - Draw: the hovered icon (+188h) is drawn plainly unless the blink counter (+190h, counted once the pick is made)
///   has bit 1 set; every other icon at 0x80.
/// - The first click on an icon is the pick (+10h = index; 0044EF40(1)).
/// - The hovered icon's name is 00402590(i + 1) → dlg text 0x1F5 + i, at Y = centre Y + 0x28.
/// </summary>
public sealed class NativeTypeDialog : NativeIconChoiceDialog
{
    public const int TextId = 0xF1;
    public const int FirstNameTextId = 0x1F5;
    public const int IconCount = 20;
    public const int Columns = 10;
    public const int IconStep = 0x20;

    public int Chosen { get; private set; } = -1;

    public override int Icons => IconCount;
    public override int Answer => Chosen;
    public override int DialogTextId => TextId;
    public override string IconResource => NativeDetailPanel.TypeIcons;
    public override int IconFrames => NativeDetailPanel.TypeIconFrames;
    public override int NameDrop => 0x28;
    protected override int ExtraHeight => 0x60;
    public override bool Complete => Chosen >= 0;
    protected override bool Blinking => Complete;

    public override bool Pick(int index)
    {
        if (!Settled || Complete || index is < 0 or >= IconCount) return false;
        Chosen = index;
        return true;
    }

    public override int Alpha(int index) =>
        index == Hovered && (BlinkCounter & 2) == 0 ? OpaqueAlpha : IdleAlpha;

    public override int NameTextId(int index) => FirstNameTextId + index;

    public override (int X, int Y) IconOrigin(int index, int centerX, int centerY) =>
        (centerX + (index % Columns - 5) * IconStep, centerY - IconStep + index / Columns * IconStep);
}
