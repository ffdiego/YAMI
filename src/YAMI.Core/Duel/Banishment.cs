namespace YAMI.Core;

/// <summary>Observation of a successful BanishCommand. The graveyard
/// is public; other sources are conservatively masked until the rules
/// carry an explicit banished face-up/face-down fact.</summary>
/// <remarks><see cref="Moved"/> and <see cref="Index"/> say which card of the hand left, for its flight: only its owner may see its face.</remarks>
public sealed record DuelBanishment(int Side,DuelZone Source,Card? VisibleCard)
{
    public Card? Moved { get; init; }
    public int Index { get; init; } = -1;
}
