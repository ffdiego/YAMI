namespace YAMI.Core;

/// <summary>Observation of a successful BanishCommand. A card from the Graveyard or the Deck lies face-up outside the game (the original
/// turns the latter over on its way: Nobleman of Crossout, demo-1797969560); one from the hand is masked.</summary>
/// <remarks><see cref="Moved"/> and <see cref="Index"/> say which card of the hand left, for its flight: only its owner may see its face.</remarks>
public sealed record DuelBanishment(int Side,DuelZone Source,Card? VisibleCard)
{
    public Card? Moved { get; init; }
    public int Index { get; init; } = -1;
    /// <summary>How a card removed from the field without breaking lay there.</summary>
    public DuelFieldDeparture? Departure { get; init; }
}

/// <summary>A monster back from outside the game, in the zone and position it left; <paramref name="Owner"/> is whose removed cards it was among.</summary>
public sealed record DuelMonsterReturn(int Side, int Slot, Card Card, bool Defense, bool FaceDown, int Owner);

/// <summary>A card that leaves its zone on the field whole (native 0x8F): where and how it lay, and where it goes.</summary>
public sealed record DuelFieldDeparture(int Side, DuelZone Zone, int Slot, Card Card, bool FaceDown, bool Defense, DuelZone To, int ToSide, RemovalCause Cause)
{
    /// <summary>Its place in the hand it returns to.</summary>
    public int HandIndex { get; init; } = -1;
}
