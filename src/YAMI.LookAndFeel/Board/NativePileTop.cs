namespace YAMI.LookAndFeel;

/// <summary>
/// A card of a pile coming to its top (mode 5 of the pile object: 0043C730 starts it, Update 0043C870 adds 0x20 to its counter until 0x100, Draw
/// 0043C980 from 0043CD6A). The card leans out by width * min(c, 0x100 - c) / 0x80, a quarter of that in height, towards the middle of the
/// table and up on the right of x = 0x190, the other way on its left. It is drawn under the top card until 0x80, then over it.
/// </summary>
public static class NativePileTop
{
    public const int Step = 0x20, Complete = 0x100;
    /// <summary>The updates it takes; 0xDF ends one later.</summary>
    public const int Updates = Complete / Step;

    public static bool Over(double updates) => updates * Step >= Complete / 2;

    public static (float X, float Y) Offset(CardPoint topCenter, double updates)
    {
        double counter = Math.Clamp(updates * Step, 0, Complete);
        double lean = Math.Min(counter, Complete - counter) * NativePileStack.CardWidth / 128;
        if (topCenter.X < NativePileStack.SplitX) lean = -lean;
        return ((float)-lean, (float)(-lean / 4));
    }
}
