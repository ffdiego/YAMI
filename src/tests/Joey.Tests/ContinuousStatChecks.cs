using Joey.Core;

/// <summary>ATK/DEF recalculated on demand by the card classes (native 0056DD30, 005B7DA2).</summary>
internal static class ContinuousStatChecks
{
    private const int Dragon = 1, Machine = 7, Warrior = 15;

    private static Card Monster(ushort id, int attack, int type = 3, int attribute = 2, uint subtype = 0) =>
        new(id, id, $"M{id}", "", (uint)type << 20 | 4u << 25 | (uint)attribute << 29 | subtype << 18 | (uint)(attack / 10) << 9 | 100u);
    private static Card Spell(ushort id, uint subtype = 0) => new(id, id, $"S{id}", "", 22u << 20 | subtype << 17);
    private static Card?[] Row(params Card?[] cards) => [.. cards, .. new Card?[5 - cards.Length]];

    private static Duel Table(Card[] hand, Card?[] mine, Card?[] theirs, Card[]? myGrave = null, Card[]? theirGrave = null,
        DuelPhase phase = DuelPhase.Main, int active = 0)
    {
        var duel = Duel.FromPartialObservation(active, hand, Row(mine), Row(theirs), 8000, equipmentContextResolved: true,
            side0Graveyard: myGrave, side1Graveyard: theirGrave, checkpoint: new(active + 3, phase, DrawTaken: true));
        duel.ConfigureActionQueue(new Open());
        return duel;
    }

    private sealed class Open : IPresentationGate
    {
        public bool CanAdvance => true;
        public bool CanComplete(QueuedDuelCommand command, CommandResult result) => true;
    }

    public static void Run(Action<bool, string> check)
    {
        // Counts on the field, in the hands and in the Graveyards.
        var kings = Table([Spell(900), Spell(901)], [Monster(406, 2200, Machine), Monster(515, 600), Monster(367, 1600)], [Monster(30, 1000, Machine), Monster(1413, 2000)],
            myGrave: [Monster(31, 100), Spell(902)]);
        check(kings.AttackValue(0, 0) == 2400 && kings.AttackValue(0, 1) == 1200 && kings.DefenseValue(0, 1) == 1600 && kings.AttackValue(0, 2) == 1700 &&
            kings.AttackValue(1, 1) == 1400, "Stats: Machine King, Muka Muka, Shadow Ghoul and Nuvia follow their counts");
        kings.MonsterFaceDown[1, 0] = true;
        check(kings.AttackValue(0, 0) == 2300 && kings.AttackValue(1, 1) == 1400, "Stats: a face-down Machine is not counted as one");

        // Dragonic Attack makes the opposing Warrior a Dragon: 00569BF0 counts the Type it is treated as.
        var blade = Table([Spell(1550, 3)], [Monster(808, 2600, Warrior)], [Monster(14, 1000, Warrior)], theirGrave: [Monster(32, 100, Dragon)]);
        check(blade.AttackValue(0, 0) == 3100, "Stats: Buster Blader counts the Dragon in the Graveyard");
        blade.TryCaptureCardTarget(0, DuelZone.Hand, 0, out var source);
        blade.Submit(new EquipmentIntent(source, blade.QueuedEquipmentCandidates(source)[^1].Target), out _, ActionOrigin.Test);
        for (int i = 0; i < 200 && blade.Actions.IsBusy; i++) blade.Actions.Tick();
        check(blade.AttackValue(1, 0) == 1500 && blade.AttackValue(0, 0) == 3600, "Stats: Buster Blader counts a monster treated as a Dragon");

        // Battle Phase effects of the elemental monsters.
        var spirits = Table([], [Monster(1516, 1000), Monster(1518, 1000)], [Monster(1515, 1000)], phase: DuelPhase.Battle);
        check(spirits.AttackValue(0, 0) == 1000 && spirits.AttackValue(0, 1) == 700 && spirits.AttackValue(1, 0) == 1000,
            "Stats: Spirit of Flames, The Rock Spirit and Soul of Purity and Light in the Battle Phase");

        // 0056E48A: under Umi, The Legendary Fisherman is left out of the elemental auras.
        const int water = 3;
        var sea = Table([], [Monster(1326, 1800, Warrior, water), Monster(523, 500, 14, water)], []);
        check(sea.AttackValue(0, 0) == 2300 && sea.AttackValue(0, 1) == 1000, "Stats: Star Boy raises WATER monsters");
        sea.FieldSpells[0] = Spell(333, 2);
        check(sea.AttackValue(0, 0) == 1800 && sea.AttackValue(0, 1) == 1200, "Stats: under Umi the aura does not reach The Legendary Fisherman");
    }
}
