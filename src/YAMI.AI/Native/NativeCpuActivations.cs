namespace YAMI.AI;

/// <summary>
/// The original's own lists of the Spell and Trap Cards Joey plays by himself, in the order he tries them (joey_pc.exe
/// db8fe7b7…, table at VA 005DD0A8..005DD980: resource ID and the function that says whether he wants to, called by
/// <c>005B5E00</c>). A card in none of the three turn lists is never activated in his Main Phase: Graceful Dice, say, is only
/// an answer. Evidence: RE/docs/research/ai-turn-order-2026-12-22.md.
/// </summary>
public static class NativeCpuActivations
{
    /// <param name="Always">Its function is <c>00581040</c>, which always says yes: he plays it whenever the rules let him.
    /// The others have a function of their own; ours stand in for those not read yet.</param>
    public readonly record struct Entry(ushort Card, bool Always = false);

    /// <summary>Stage 1, <c>005B62F0</c>: at the start of the Main Phase, before the Normal Summon (<c>005DD3C8</c>).</summary>
    public static IReadOnlyList<Entry> BeforeSummon { get; } =
    [
        new(1312), new(671), new(1061), new(1009), new(1004), new(1545), new(1079), new(1080), new(1157), new(1158),
        new(337), new(338), new(339), new(340), new(341), new(1006), new(1315), new(346), new(345, true),
        new(344, true), new(342, true), new(343, true), new(1007, true), new(1070, true), new(1071, true),
        new(1077, true), new(1081, true), new(1024), new(1177), new(657), new(1429),
    ];

    /// <summary>Stage 2, <c>005B6630</c>: once there is no monster worth summoning first (<c>005DD4C0</c>).</summary>
    public static IReadOnlyList<Entry> AfterSummon { get; } =
    [
        new(1010, true), new(1065, true), new(968, true), new(1040, true), new(349, true), new(335), new(336),
        new(652), new(655), new(659), new(661), new(662), new(663), new(1036), new(1037), new(1027), new(1220),
        new(1168), new(1023), new(1451), new(1059), new(1001, true), new(1213), new(1008), new(1160), new(1159),
        new(1095), new(1091), new(329), new(330), new(331), new(332), new(333), new(334), new(1069), new(1125),
        new(1126), new(1127), new(1128), new(1129), new(1130), new(1003, true), new(1034, true), new(1547),
        new(672, true), new(670, true), new(669, true), new(673, true), new(675, true), new(676, true),
        new(678, true), new(693, true), new(691, true), new(696, true), new(695, true), new(699, true),
        new(698, true), new(720, true), new(958), new(656), new(300), new(301), new(302), new(303), new(304),
        new(305), new(306), new(307), new(308), new(309), new(310), new(311), new(312), new(313), new(314), new(315),
        new(316), new(318), new(320), new(321), new(322), new(323), new(324), new(325), new(326), new(327), new(651),
        new(653), new(657), new(667), new(962), new(1012), new(1013), new(1042), new(1058), new(1060), new(1182),
        new(1313), new(1420), new(1422), new(1449), new(1450), new(1540), new(1550), new(1043), new(967), new(1221),
        new(1205), new(1539, true), new(1067), new(1046), new(1047), new(1419), new(1548),
    ];

    /// <summary>The effects of his own face-up monsters, <c>005B6690</c> (<c>005DD858</c>), whatever the order of the zones: he never
    /// uses the effect of a monster that is not here (Catapult Turtle, Bazoo).</summary>
    public static IReadOnlyList<Entry> MonsterEffects { get; } =
    [
        new(730, true), new(1334, true), new(742, true), new(81, true), new(390, true), new(428, true), new(511), new(15), new(1510),
        new(1432), new(1433), new(1444), new(1112), new(845), new(419),
    ];

    /// <summary>When he is about to enter the Battle Phase to attack, <c>005B6660</c> (<c>005DD850</c>): Limiter Removal.</summary>
    public static IReadOnlyList<Entry> BeforeBattle { get; } = [new(1314)];

    /// <summary>Stage 7, <c>005B69D0</c>: after the Battle Phase, before the Sets (<c>005DD8D0</c>).</summary>
    public static IReadOnlyList<Entry> EndOfTurn { get; } =
    [
        new(337), new(338), new(339), new(340), new(341), new(1006), new(1315), new(1054), new(1421), new(347),
        new(1230), new(970), new(1063, true), new(1320), new(1311), new(1538), new(1352), new(1427), new(1426, true),
        new(1417), new(954), new(1078, true),
    ];

    /// <summary>In answer to an event or an attack, <c>005B3B50</c> (<c>005DD0A8</c>). In a chain it comes after <see cref="ChainResponses"/>.</summary>
    public static IReadOnlyList<Entry> Responses { get; } =
    [
        new(685), new(990), new(1317), new(1529), new(1055), new(1056), new(1424), new(1099), new(960), new(1214),
        new(1098), new(348), new(1323), new(1245), new(1902), new(1095), new(945), new(650), new(1203), new(1204),
        new(1015), new(1075), new(1415), new(1016), new(1076), new(1082), new(1534), new(370), new(371), new(372),
        new(680, true), new(681, true), new(1002, true), new(1140, true), new(1304, true), new(1141, true),
        new(1142, true), new(1325, true), new(1134), new(1135), new(950), new(1301), new(1179), new(969), new(1425),
        new(1079), new(1094), new(1045, true), new(1147, true), new(1151, true), new(1303, true), new(1423, true),
        new(1528, true), new(1305, true), new(1152, true), new(1306, true), new(660, true), new(1038, true),
        new(1302, true), new(964, true), new(1145, true), new(1447), new(1090), new(1418), new(1527), new(1097),
        new(1146), new(1536), new(1533), new(939), new(1032), new(1092), new(1150), new(1178), new(1005), new(1532),
    ];

    /// <summary>In answer to a card just activated, <c>005B3B90</c> (<c>005DD308</c>).</summary>
    public static IReadOnlyList<Entry> ChainResponses { get; } =
    [
        new(1019, true), new(1022, true), new(1021, true), new(1062, true), new(689, true), new(1079), new(1094),
        new(1091), new(1154), new(1033), new(1525), new(1321), new(1029), new(1033), new(1531), new(1015), new(1016),
        new(1075), new(1076), new(1082), new(1203), new(1204), new(1447), new(1090),
    ];
}
