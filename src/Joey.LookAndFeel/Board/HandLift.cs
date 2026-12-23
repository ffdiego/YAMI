namespace Joey.LookAndFeel;

/// <summary>
/// The hand card under the pointer and how far each card of that hand has come up. The heights belong to the cards, not to
/// the slots: when a card leaves or arrives the others keep theirs, so a hovered card does not go down and up again.
/// </summary>
public sealed class HandLift<T> where T : class
{
    private List<(T Card, int Lift)> slots = [];

    /// <summary>The slot under the pointer, or -1.</summary>
    public int Hovered { get; set; } = -1;
    public int At(int index) => (uint)index < (uint)slots.Count ? slots[index].Lift : 0;
    public void Clear() => (slots, Hovered) = ([], -1);

    /// <summary>Follows the hand as it is now.</summary>
    public void Synchronize(IReadOnlyList<T> cards)
    {
        bool same = cards.Count == slots.Count;
        for (int i = 0; same && i < cards.Count; i++) same = ReferenceEquals(cards[i], slots[i].Card);
        if (same) return;
        var hovered = (uint)Hovered < (uint)slots.Count ? slots[Hovered].Card : null;
        var next = new List<(T, int)>(cards.Count);
        Hovered = -1;
        for (int i = 0; i < cards.Count; i++)
        {
            int previous = slots.FindIndex(slot => ReferenceEquals(slot.Card, cards[i]));
            next.Add((cards[i], previous < 0 ? 0 : slots[previous].Lift));
            if (previous >= 0) slots.RemoveAt(previous);
            if (Hovered < 0 && ReferenceEquals(cards[i], hovered)) Hovered = i;
        }
        slots = next;
    }

    /// <summary>The hovered card goes up and the others down.</summary>
    public void Move(int updates, DuelLookAndFeel style)
    {
        for (int i = 0; i < slots.Count; i++)
        {
            var (card, lift) = slots[i];
            int target = i == Hovered ? HandPresentation.HoverOffset : 0;
            for (int update = 0; style.PlayAnimations && update < updates && lift != target; update++) lift = style.MoveCardAxis(lift, target);
            slots[i] = (card, style.PlayAnimations ? lift : target);
        }
    }
}
