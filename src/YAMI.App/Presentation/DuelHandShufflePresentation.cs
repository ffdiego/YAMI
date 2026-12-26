using YAMI.Core;
using YAMI.LookAndFeel;
using Raylib_cs;

static partial class Game
{
    // V58: the hand shuffle (0xC6, mode 5 of the hand card objects; NativeHandShuffle). Its 33 updates are held by
    // NativeCommandPacing.HandShuffleUpdates; this only draws it.
    sealed class HandShuffleVisual(int player, Card[] before)
    {
        public int Player { get; } = player;
        public Card[] Before { get; } = before;
        public int Updates { get; set; }
    }

    static HandShuffleVisual? handShuffle;
    static readonly PresentationTickClock handShuffleClock = new();

    /// <summary>Called before the command shuffles the hand, so the old order is still the visible one.</summary>
    static void BeginHandShuffle(ShuffleHandCommand shuffle)
    {
        handShuffle = null;
        var hand = VisibleHand(shuffle.Side);
        if (!presentation.Style.PlayAnimations || hand.Count < 2) return; // 0xC6 with one card ends at once (relinquished seq 184: 2)
        handShuffle = new(shuffle.Side, [.. hand]);
        handShuffleClock.Reset();
    }

    static void AdvanceHandShuffle(TimeSpan elapsed)
    {
        if (handShuffle is not { } shuffle) return;
        if (!presentation.Style.PlayAnimations) { handShuffle = null; return; }
        shuffle.Updates += handShuffleClock.Advance(elapsed, presentation.Style);
        if (!NativeHandShuffle.Active(shuffle.Updates)) handShuffle = null;
    }

    static void ResetHandShuffle()
    {
        handShuffle = null;
        handShuffleClock.Reset();
    }

    /// <summary>The hand as drawn: the order before the shuffle until the objects swap their cards (counter 0x100).</summary>
    static IReadOnlyList<Card> HandShuffleOrder(int player, IReadOnlyList<Card> visible) =>
        handShuffle is { } shuffle && shuffle.Player == player && !NativeHandShuffle.ShowsNewOrder(shuffle.Updates) &&
        shuffle.Before.Length == visible.Count ? shuffle.Before : visible;

    static Rectangle HandShuffleDisplaced(int player, Rectangle rect)
    {
        if (handShuffle is not { } shuffle || shuffle.Player != player) return rect;
        var center = new CardPoint((int)(rect.X + rect.Width / 2), (int)(rect.Y + rect.Height / 2));
        var offset = NativeHandShuffle.Offset(center, (int)rect.Height, player == ViewPlayer, shuffle.Updates, effectCosine);
        return rect with { X = rect.X + offset.X, Y = rect.Y + offset.Y };
    }
}
