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

    private static void Equip(Duel duel, int side)
    {
        duel.TryCaptureCardTarget(0, DuelZone.Hand, 0, out var source);
        duel.Submit(new EquipmentIntent(source, duel.QueuedEquipmentCandidates(source).First(at => at.Target.Side == side).Target), out _, ActionOrigin.Test);
        for (int i = 0; i < 200 && duel.Actions.IsBusy; i++) duel.Actions.Tick();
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
        Equip(blade, 1);
        check(blade.AttackValue(1, 0) == 1500 && blade.AttackValue(0, 0) == 3600, "Stats: Buster Blader counts a monster treated as a Dragon");

        // 0056FD40 checks the Type each time: Legendary Sword gives nothing to the Warrior now treated as a Dragon; Dragonic Attack
        // leaves its own change out and goes on giving 500.
        var swords = Table([Spell(300, 3), Spell(1550, 3)], [Monster(14, 1000, Warrior)], [Monster(30, 1000)]);
        Equip(swords, 0);
        check(swords.AttackValue(0, 0) == 1300, "Stats: Legendary Sword on a Warrior");
        Equip(swords, 0);
        check(swords.AttackValue(0, 0) == 1500 && swords.DefenseValue(0, 0) == 1500, "Stats: treated as a Dragon it loses Legendary Sword's bonus");

        // Megamorph by Life Points, United We Stand by face-up monsters, Mage Power by Spell and Trap Cards.
        var grown = Table([Spell(656, 3), Spell(1449, 3), Spell(1450, 3)], [Monster(14, 1000, Warrior), Monster(15, 100)], []);
        grown.Life[0] = 1000;
        Equip(grown, 0);
        check(grown.AttackValue(0, 0) == 2000, "Stats: Megamorph doubles the ATK of who is behind");
        grown.Life[1] = 500;
        check(grown.AttackValue(0, 0) == 500, "Stats: Megamorph halves the ATK of who is ahead");
        Equip(grown, 0);
        check(grown.AttackValue(0, 0) == 2100 && grown.DefenseValue(0, 0) == 2600, "Stats: United We Stand counts two monsters");
        Equip(grown, 0);
        check(grown.AttackValue(0, 0) == 3600, "Stats: Mage Power counts the three Equip Cards");

        // Lightning Blade: 800 for its Warrior, -500 for every WATER monster, not for one Spell Cards do not affect.
        var storm = Table([Spell(1422, 3)], [Monster(14, 1000, Warrior), Monster(1326, 1800, Warrior, 3)], [Monster(33, 900, 14, 3)]);
        Equip(storm, 0);
        check(storm.AttackValue(0, 0) == 1800 && storm.AttackValue(0, 1) == 1300 && storm.AttackValue(1, 0) == 400, "Stats: Lightning Blade");
        storm.FieldSpells[0] = Spell(333, 2);
        check(storm.AttackValue(0, 1) == 1800, "Stats: under Umi Lightning Blade does not reach The Legendary Fisherman");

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
