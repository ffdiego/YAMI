namespace YAMI.LookAndFeel;

/// <summary>
/// The buttons of the title screen (Update 0048A150, Draw 00489490): the main strip and the duel strip that takes its place.
/// Hovered, a button goes through menu_?_ani1..4; chosen, it blinks between ani6 and ani5 for 16 updates before anything
/// happens; the two strips cross-fade in 8. The scene's counter goes up by four in every update (0048A171).
/// Timed in the original: 0.28 s and 0.15 s with -speedy, 0.54 s and 0.27 s without.
/// </summary>
public sealed class NativeTitleMenu
{
    public enum Stage { Open, Chosen, Switching }

    public const int CountsPerUpdate = 4, ChosenCount = 0x40, SwitchCount = 0x20;
    private static readonly int[] HoverFrames = [3, 3, 3, 3, 3, 2, 1, 0, 1, 2]; // 005DBD78

    public Stage Now { get; private set; }
    /// <summary>The counter of this stage ([+18h]), four to an update.</summary>
    public int Count { get; private set; }
    /// <summary>Updates since the scene began ([+1Ch]).</summary>
    public int SceneUpdates { get; private set; }
    /// <summary>The button chosen, in <see cref="Stage.Chosen"/>.</summary>
    public int Row { get; private set; } = -1;
    /// <summary>The duel strip is the one shown, or the one coming in.</summary>
    public bool Duel { get; private set; }

    public void Open(bool duel) => (Now, Count, Row, Duel) = (Stage.Open, 0, -1, duel);
    public void Choose(int row) => (Now, Count, Row) = (Stage.Chosen, 0, row);
    public void Switch(bool duel) => (Now, Count, Row, Duel) = (Stage.Switching, 0, -1, duel);

    /// <summary>Runs <paramref name="updates"/> updates; the row to act on once its blinking ends, else -1.</summary>
    public int Advance(int updates)
    {
        SceneUpdates += updates;
        Count += updates * CountsPerUpdate;
        if (Now == Stage.Switching && Count >= SwitchCount) Open(Duel);
        return Now == Stage.Chosen && Count >= ChosenCount ? Finish() : -1;
    }

    /// <summary>Ends the blinking now; the row chosen.</summary>
    public int Finish()
    {
        int row = Row;
        Open(Duel);
        return row;
    }

    /// <summary>The animation frame (menu_?_aniN) of a button; 0 is the plain one.</summary>
    public int Frame(int row, bool hovered) => Now == Stage.Chosen ? row != Row ? 0 : 5 + (~Count >> 4 & 1)
        : Now == Stage.Open && hovered ? HoverFrames[SceneUpdates / 3 % HoverFrames.Length] + 1 : 0;

    /// <summary>The weight, up to 0x100, of the strip coming in; the other one has the rest.</summary>
    public int SwitchWeight => Now == Stage.Switching ? Math.Min(0x100, Count << 3) : 0x100;

    // ---- The star won or lost, on the DUELIST Lv. plaque (004896A0..00489B6F) ----

    /// <summary>The star of the last duel at this <see cref="Count"/>: which bitmap, how far down it is and its weight.
    /// Won, it hops eight pixels while it comes in and blinks for 64 updates; lost, it falls sixteen while it goes.</summary>
    public static (string Bitmap, int Down, int Weight) Star(bool won, int count)
    {
        int weight = Math.Min(0x100, count * 4), blink = ~count >> 4 & 1;
        static int Cosine(int index) => (int)(Math.Cos((index & 0x1ff) * Math.PI / 256) * 0x10000);
        return won
            ? (count >= 0x100 ? "d_lv0.bmp" : $"d_lv_u{blink + 1}.bmp", -(Cosine(weight - 0x80) >> 13), weight)
            : ($"d_lv_d{blink + 1}.bmp", 0x10000 - Cosine(weight / 2) >> 12, 0x100 - weight);
    }

    /// <summary>How far to the right of its place the "level up" or "level down" label is; it comes in with the star, in 16 updates.</summary>
    public static int LabelOffset(int count) => (0x100 - Math.Min(0x100, count * 4)) / 2;
}
