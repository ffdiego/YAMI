namespace YAMI.LookAndFeel;

/// <summary>
/// A hand card shown by an effect (0x1F, 0040AD90): it comes out of the hand like the card under the pointer, framed, for 0x200 / 0x10 Updates.
/// One of the opponent's turns face-up first and back at the end, 8 Updates each (00418B60). Filmed: Crush Card in replaycomrelinquishe.
/// </summary>
public static class NativeHandCardShow
{
    public const int HoldUpdates = 0x200 / 0x10;

    public static int Updates(bool turns) => HoldUpdates + (turns ? 2 * CardTravel.Updates : 0);

    /// <summary>How far the card has turned face-up, from 0 to <see cref="CardTravel.Updates"/>.</summary>
    public static int Turned(int update) => Math.Clamp(Math.Min(update, Updates(turns: true) - update), 0, CardTravel.Updates);
}
