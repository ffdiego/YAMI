namespace YAMI.Core;

/// <summary>Observation of a successful BanishCommand. The graveyard
/// is public; other sources are conservatively masked until the rules
/// carry an explicit banished face-up/face-down fact.</summary>
/// <remarks><see cref="Moved"/> and <see cref="Index"/> say which card of the hand left, for its flight: only its owner may see its face.</remarks>
public sealed record DuelBanishment(int Side,DuelZone Source,Card? VisibleCard)
{
    public Card? Moved { get; init; }
    public int Index { get; init; } = -1;
    /// <summary>How a card removed from the field without breaking lay there.</summary>
    public DuelFieldDeparture? Departure { get; init; }
}

/// <summary>A card that leaves its zone on the field whole (native 0x8F): where and how it lay, and where it goes.</summary>
public sealed record DuelFieldDeparture(int Side, DuelZone Zone, int Slot, Card Card, bool FaceDown, bool Defense, DuelZone To, int ToSide, RemovalCause Cause)
{
    /// <summary>Its place in the hand it returns to.</summary>
    public int HandIndex { get; init; } = -1;
}
