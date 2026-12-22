namespace Joey.Cards;

/// <summary>Card-specific turn-phase rules by DAT resource ID.
/// Core owns occurrence eligibility, traversal order, command admission and execution.
/// </summary>
public static class TurnPhaseEffects
{
    public const ushort DarkZebra = 1113;
    public const ushort WickedWormBeast = 22;
    public const ushort GoblinAttackForce = 1344;
    public const int GoblinPositionLockTurnOffset = 2;

    // The Standby Phase asks card by card in this order, not zone by zone (005A8090: the 27 functions of 005DD038). Dimensionhole,
    // Lightforce Sword and Dark Zebra come before it. Then the costs to keep a card (005A8040), and what is not in either list.
    private static readonly ushort[] StandbyOrder = [1437, 1438, 1441, 1446, 1533, 1417, 1419, 579, 416, 1536, 731, 474, 552, 1311, 1170, 735,
        1302, 1068, 1093, RevivalJam, 1426, 1161, 1064, 1517];
    private static readonly ushort[] StandbyCosts = [1099, 1131, 1146, 1154, 1420, 1424, 1431];
    private const ushort RevivalJam = 1405;

    /// <summary>The place of a card's effect in the Standby Phase.</summary>
    public static int StandbyPlace(ushort id) => Array.IndexOf(StandbyOrder, id) is >= 0 and var place ? place
        : StandbyOrder.Length + (StandbyCosts.Contains(id) ? 0 : 1);

    /// <summary>The place of a Revival Jam that comes back.</summary>
    public static int StandbyRevivalPlace => StandbyPlace(RevivalJam);
}
