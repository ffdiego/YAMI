using YAMI.Core;

/// <summary>Rules found by replaying duels of the original's own demo (demo-duels-as-oracle-2026-12-22.md).</summary>
internal static class DemoDuelRuleChecks
{
    private static Card Monster(ushort id, int attack, int defense = 0, uint level = 4) =>
        new(id, id, $"M{id}", "", 1u << 20 | (uint)(attack / 10) << 9 | (uint)(defense / 10) | level << 25);
    private static Card Spell(ushort id, uint subtype = 0) => new(id, id, $"S{id}", "", 22u << 20 | subtype << 17);
    private static Card Trap(ushort id) => new(id, id, $"T{id}", "", 21u << 20);
    private static Card?[] Row(params Card?[] cards) => [.. cards, .. new Card?[5 - cards.Length]];

    private sealed class OpenGate : IPresentationGate
    {
        public bool CanAdvance => true;
        public bool CanComplete(QueuedDuelCommand command, CommandResult result) => true;
    }

    private static Duel Table(int active, Card[] hand, Card?[] mine, Card?[] theirs, DuelPhase phase, Card?[]? mySets = null, Card?[]? theirSets = null,
        Card[]? myGrave = null, Card[]? theirGrave = null)
    {
        Card[] deck = [Monster(20, 100), Monster(21, 100), Monster(22, 100)];
        var duel = Duel.FromPartialObservation(active, hand, Row(mine), Row(theirs), 8000, equipmentContextResolved: true, side0Graveyard: myGrave, side1Graveyard: theirGrave, side0Deck: deck, side1Deck: [.. deck],
            checkpoint: new(active + 3, phase, DrawTaken: true, Side0SetSpells: Row(mySets ?? []), Side1SetSpells: Row(theirSets ?? [])));
        duel.ConfigureActionQueue(new OpenGate());
        return duel;
    }

    /// <summary>Runs the queue, saying yes to the questions of <paramref name="yes"/>; returns the cards offered.</summary>
    private static List<ushort> Play(Duel duel, DuelIntent intent, params ushort[] yes)
    {
        var offered = new List<ushort>();
        duel.Submit(intent, out _, ActionOrigin.Test);
        for (int tick = 0; tick < 400 && (duel.Actions.IsBusy || duel.PendingCardChoice is not null); tick++)
        {
            if (duel.PendingCardChoice is { } choice)
                duel.Submit(new CardChoiceIntent(choice.Id, (choice.Options.FirstOrDefault(option => option.Target.Side == duel.ActivePlayer) ?? choice.Options[0]).Target), out _, ActionOrigin.Test);
            if (duel.Actions.PendingDecision is { } request)
            {
                var choices = (request.Choices ?? []).Select(at => (At: at, Id: duel.TryResolveCardTarget(at, out _, out var card) ? card.Id : (ushort)0)).ToArray();
                offered.AddRange(choices.Select(choice => choice.Id));
                var pick = choices.FirstOrDefault(choice => yes.Contains(choice.Id));
                if (request.Kind == EffectDecisionKind.OptionalEffect)
                {
                    duel.Actions.SubmitDecision(request.Id, yes.Contains(request.Source.Id) ? EffectDecisionAnswer.Accept : EffectDecisionAnswer.Decline);
                    duel.Actions.Tick();
                    continue;
                }
                duel.Actions.SubmitDecision(request.Id, pick.Id != 0 ? EffectDecisionAnswer.Accept : EffectDecisionAnswer.Decline, pick.Id != 0 ? pick.At : null);
            }
            duel.Actions.Tick();
        }
        return offered;
    }

    /// <summary>The same, picking the first card of a Deck or Graveyard list when one opens.</summary>
    private static void Search(Duel duel, DuelIntent intent, params ushort[] yes)
    {
        Play(duel, intent, yes);
        while (duel.PendingCardSelection is { } list) Play(duel, new ZoneChoiceIntent([list.EligibleCards[0].SourceIndex]), yes);
    }

    public static void Run(Action<bool, string> check)
    {
        const ushort dice = 1203, rocket = 1231, ladybug = 1338, sword = 1449, typhoon = 1079;
        // 1797924499 #90: the attacked player may use a Set Quick-Play Spell.
        var defended = Table(1, [], Row(Monster(3, 1500)), Row(Monster(4, 1000)), DuelPhase.Battle, mySets: Row(Spell(dice, 5)));
        check(Play(defended, new AttackIntent(0, 0)).Contains(dice), "Demo: the defender is asked about a Set Quick-Play Spell");

        // 1797924616 #32, 1797924445 #107: Rocket Warrior is not hurt when it attacks, and its cut comes after the battle.
        var losing = Table(0, [], Row(Monster(rocket, 1500)), Row(Monster(5, 1800)), DuelPhase.Battle);
        Play(losing, new AttackIntent(0, 0));
        check(losing.Monsters[0, 0]?.Id == rocket && losing.Life[0] == 8000 && losing.AttackValue(1, 0) == 1300, "Demo: Rocket Warrior survives its own attack on a stronger monster");
        var winning = Table(0, [], Row(Monster(rocket, 1500)), Row(Monster(5, 1300)), DuelPhase.Battle);
        Play(winning, new AttackIntent(0, 0));
        check(winning.Monsters[1, 0] is null && winning.Life[1] == 7800, "Demo: Rocket Warrior's battle uses the ATK from before its cut");
        var attacked = Table(1, [], Row(Monster(rocket, 1500)), Row(Monster(5, 1800)), DuelPhase.Battle);
        Play(attacked, new AttackIntent(0, 0));
        check(attacked.Monsters[0, 0] is null && attacked.Life[0] == 7700, "Demo: Rocket Warrior has no protection in the opponent's turn");

        // 1797924400 #174: a FLIP effect with nothing to point at does not activate.
        bool Flips(uint level)
        {
            var duel = Table(1, [], Row(Monster(ladybug, 800, 1200)), Row(Monster(6, 2400, 0, level)), DuelPhase.Battle);
            duel.MonsterFaceDown[0, 0] = duel.DefensePosition[0, 0] = true;
            Play(duel, new AttackIntent(0, 0));
            return duel.Monsters[1, 0] is null;
        }
        check(Flips(4) && !Flips(7), "Demo: the Ladybug of Doom acts only on a Level 4 monster");

        // 1797925032 #152: an Equip Spell is link 1 of a chain, and one destroyed there equips nothing.
        var equipping = Table(0, [Spell(sword, 3)], Row(Monster(7, 1000) with { Properties = Monster(7, 1000).Properties | 1u << 29 }), [], DuelPhase.Main, theirSets: Row(Spell(typhoon, 5)));
        equipping.TryCaptureCardTarget(0, DuelZone.Hand, 0, out var source);
        var fits = equipping.QueuedEquipmentCandidates(source);
        if (fits.Count > 0)
        {
            var asked = Play(equipping, new EquipmentIntent(source, fits[0].Target), typhoon);
            check(asked.Contains(typhoon) && equipping.Graveyard(0).Any(card => card.Id == sword) && equipping.AttackValue(0, 0) == 1000,
                "Demo: the opponent may chain to an Equip Spell");
        }
        else check(false, "Demo: the Equip Spell fixture fits its monster");

        // 1797925694 #440: Penguin Soldier returns two monsters, one of them with an Equip Card, which goes to the Graveyard.
        const ushort penguin = 601;
        var pair = Table(0, [Spell(sword, 3)], Row(Monster(12, 1200), Monster(7, 1000)), Row(Monster(penguin, 750, 500)), DuelPhase.Main);
        pair.MonsterFaceDown[1, 0] = pair.DefensePosition[1, 0] = true;
        pair.TryCaptureCardTarget(0, DuelZone.Hand, 0, out var blade);
        Play(pair, new EquipmentIntent(blade, pair.QueuedEquipmentCandidates(blade)[1].Target));
        Play(pair, new BattlePhaseIntent(true));
        Play(pair, new AttackIntent(0, 0), penguin);
        check(pair.Monsters[0, 0] is null && pair.Monsters[0, 1] is null && pair.HandFor(0).Count == 2 && pair.Graveyard(0).Any(card => card.Id == sword),
            "Demo: Penguin Soldier returns two monsters even when one is equipped");

        // 005976F0: a Set Trap with no event of its own is not asked about at a summon, unless another card opens the window.
        var quiet = Table(1, [Monster(8, 1000)], [], [], DuelPhase.Main, mySets: Row(Trap(1447)));
        check(!Play(quiet, new NormalPlacementIntent(0, 0, false)).Any(), "Demo: a summon asks nothing about Jar of Greed");
        var opened = Table(1, [Monster(8, 1000)], [], [], DuelPhase.Main, mySets: Row(Trap(1447), Trap(1425)));
        check(Play(opened, new NormalPlacementIntent(0, 0, false)).Contains((ushort)1447), "Demo: Torrential Tribute opens the window for the others");

        // The same gate: the CPU is asked at the end of its own turn too (1797924740 #219), a player is not.
        var own = Table(0, [], [], [], DuelPhase.Main, mySets: Row(Trap(1447)));
        bool player = Play(own, new EndTurnIntent()).Contains((ushort)1447);
        var cpu = Table(0, [], [], [], DuelPhase.Main, mySets: Row(Trap(1447)));
        cpu.UseCpuPlayer(0);
        check(!player && Play(cpu, new EndTurnIntent()).Contains((ushort)1447), "Demo: only the CPU is asked at the end of its own turn");

        // Magic-Arm Shield needs a monster of its owner (00569D50), and gives the borrowed one back when the Battle Phase ends.
        const ushort shield = 990;
        var bare = Table(1, [], [], Row(Monster(9, 1000), Monster(10, 1500)), DuelPhase.Battle, mySets: Row(Trap(shield)));
        check(!Play(bare, new AttackIntent(0, -1)).Contains(shield), "Demo: Magic-Arm Shield is not offered to a player with no monsters");
        var borrowed = Table(1, [], Row(Monster(11, 500)), Row(Monster(9, 1000), Monster(10, 1500)), DuelPhase.Battle, mySets: Row(Trap(shield)));
        Play(borrowed, new AttackIntent(0, 0), shield);
        bool taken = borrowed.Monsters[0, 1]?.Id == 10 && borrowed.Monsters[1, 0] is null;
        Play(borrowed, new BattlePhaseIntent(false));
        check(taken && borrowed.Monsters[0, 1] is null && Enumerable.Range(0, 5).Any(z => borrowed.Monsters[1, z]?.Id == 10), "Demo: the monster taken by Magic-Arm Shield goes back after the Battle Phase");

        // A pick holds what comes after it. 1797925572 #546-566: Sangan is tributed and the opponent answers the summon with Torrential
        // Tribute, which destroys the field while Sangan's search is still to come.
        const ushort sangan = 47, torrential = 1425, panther = 744, haunted = 1095;
        var flooded = Table(0, [Monster(13, 2500, 1600, 5)], Row(Monster(sangan, 1000, 600, 3)), Row(Monster(14, 1900)), DuelPhase.Main, theirSets: Row(Trap(torrential)));
        Search(flooded, new NormalPlacementIntent(0, 0, false, [0]), torrential);
        check(flooded.Monsters[0, 0] is null && flooded.Monsters[1, 0] is null && flooded.HandFor(0).Count == 1 && flooded.Graveyard(1).Any(card => card.Id == torrential),
            "Demo: Torrential Tribute resolves although the Tribute's search is pending");
        // 1797930429 #96-108: the same for the monster given to Panther Warrior's attack.
        var given = Table(0, [], Row(Monster(panther, 2000, 1600), Monster(sangan, 1000, 600, 3)), Row(Monster(14, 1900)), DuelPhase.Battle);
        Search(given, new AttackIntent(0, 0));
        check(given.HandFor(0).Count == 1 && given.Monsters[1, 0] is null && given.Life[1] == 7900, "Demo: the search of Panther Warrior's Tribute comes before the battle");

        // 1797924445 #236-446: Call Of The Haunted stays when its monster is tributed, and goes when it is destroyed.
        Duel Revived()
        {
            var duel = Table(0, [Monster(13, 2500, 1600, 5)], [], Row(Monster(14, 1900)), DuelPhase.Main, mySets: Row(Trap(haunted)), myGrave: [Monster(15, 1500)]);
            Search(duel, new ActivationIntent(0, true));
            return duel;
        }
        var kept = Revived();
        bool back = kept.Monsters[0, 0]?.Id == 15;
        Play(kept, new NormalPlacementIntent(0, 0, false, [0]));
        var gone = Revived();
        Play(gone, new BattlePhaseIntent(true));
        Play(gone, new AttackIntent(0, 0));
        check(back && kept.Monsters[0, 0]?.Id == 13 && kept.Spells[0, 0]?.Id == haunted && gone.Monsters[0, 0] is null && gone.Spells[0, 0] is null,
            "Demo: Call Of The Haunted outlives a tributed monster only");

        // 1797929090 #84: the Tribute of a direct attack that a revival called off is not asked again.
        var twice = Table(0, [], Row(Monster(panther, 2000, 1600), Monster(16, 100)), [], DuelPhase.Battle, theirSets: Row(Trap(haunted)), theirGrave: [Monster(17, 1000)]);
        Search(twice, new DirectAttackIntent(0), haunted);
        bool interrupted = twice.Life[1] == 8000 && twice.Monsters[0, 1] is null && twice.Monsters[1, 0]?.Id == 17;
        Play(twice, new AttackIntent(0, 0));
        check(interrupted && twice.Monsters[1, 0] is null && twice.Life[1] == 7000, "Demo: a called-off attack's Tribute still counts that turn");

        // 0xB2 comes when the Equip Spell resolves: the monster gains nothing while the opponent may still answer it.
        var gaining = Table(0, [Spell(sword, 3)], Row(Monster(7, 1000) with { Properties = Monster(7, 1000).Properties | 1u << 29 }), [], DuelPhase.Main, theirSets: Row(Spell(typhoon, 5)));
        gaining.Submit(new EquipmentAtIntent(DuelZone.Hand, 0, 0, 0), out _, ActionOrigin.Test);
        for (int tick = 0; tick < 100 && gaining.Actions.PendingDecision is null; tick++) gaining.Actions.Tick();
        int waiting = gaining.AttackValue(0, 0);
        if (gaining.Actions.PendingDecision is { } answer) gaining.Actions.SubmitDecision(answer.Id, EffectDecisionAnswer.Decline);
        for (int tick = 0; tick < 100 && gaining.Actions.IsBusy; tick++) gaining.Actions.Tick();
        check(waiting == 1000 && gaining.AttackValue(0, 0) > 1000, "Demo: an Equip Spell gives its bonus when it resolves");

        // 1797963271 #429-455: a called-off direct attack is declared again at once or not at all.
        foreach (bool other in new[] { false, true })
        {
            var called = Table(0, [], Row(Monster(18, 1900), Monster(16, 1800)), [], DuelPhase.Battle, theirSets: Row(Trap(haunted)), theirGrave: [Monster(17, 1000)]);
            Search(called, new DirectAttackIntent(0), haunted);
            bool waits = called.CalledOffAttack == 0 && called.Monsters[1, 0]?.Id == 17;
            Play(called, new AttackIntent(other ? 1 : 0, 0));
            Play(called, new DirectAttackIntent(0));
            Play(called, new DirectAttackIntent(1));
            // First the called-off one: 900 and then 1800; the other one first: 800 and nothing more.
            check(waits && called.CalledOffAttack == -1 && called.Life[1] == (other ? 7200 : 5300), $"Demo: a called-off direct attack {(other ? "is spent once another monster attacks" : "may be aimed at the new monster")}");
        }

        // 1797965240 #198-211: a card may answer the effect of an attacked Blast Sphere before the monster is equipped.
        const ushort sphere = 735, skullDice = 1204;
        var trapped = Table(0, [], Row(Monster(14, 1900)), Row(Monster(sphere, 1400, 1400)), DuelPhase.Battle, theirSets: Row(Trap(skullDice)));
        trapped.MonsterFaceDown[1, 0] = trapped.DefensePosition[1, 0] = true;
        int offers = Play(trapped, new AttackIntent(0, 0)).Count(id => id == skullDice);
        check(offers > 0 && trapped.Spells[1, 0]?.Id == skullDice && Enumerable.Range(0, 5).Any(zone => trapped.Spells[1, zone]?.Id == sphere), "Demo: Skull Dice may answer the effect of Blast Sphere");
        trapped = Table(0, [], Row(Monster(14, 1900)), Row(Monster(sphere, 1400, 1400)), DuelPhase.Battle, theirSets: Row(Trap(skullDice)));
        trapped.MonsterFaceDown[1, 0] = trapped.DefensePosition[1, 0] = true;
        Play(trapped, new AttackIntent(0, 0), skullDice);
        check(trapped.AttackValue(0, 0) < 1900 && Enumerable.Range(0, 5).Any(zone => trapped.Spells[1, zone]?.Id == sphere), "Demo: and Blast Sphere is still equipped after it");

        // 1797972248 #121-136: so may a card made for the battle step only, Mask of Weakness, which then leaves the field.
        const ushort weakness = 1415;
        var masked = Table(0, [], Row(Monster(14, 1900)), Row(Monster(sphere, 1400, 1400)), DuelPhase.Battle, theirSets: Row(Trap(weakness)));
        masked.MonsterFaceDown[1, 0] = masked.DefensePosition[1, 0] = true;
        bool declared = false;
        masked.Submit(new AttackIntent(0, 0), out _, ActionOrigin.Test);
        for (int tick = 0; tick < 400 && masked.Actions.IsBusy; tick++)
        {
            if (masked.Actions.PendingDecision is { } ask)
            {
                bool chain = ask.Prompt?.Event == ActivationPromptEvent.ChainLink;
                declared |= chain;
                masked.Actions.SubmitDecision(ask.Id, chain ? EffectDecisionAnswer.Accept : EffectDecisionAnswer.Decline, chain ? ask.Choices![0] : null);
            }
            masked.Actions.Tick();
        }
        check(declared && masked.AttackValue(0, 0) == 1200 && masked.Graveyard(1).Any(card => card.Id == weakness), "Demo: Mask of Weakness joins the chain of Blast Sphere");

        // 1797947798 #146-160: destroyed on the chain, Call Of The Haunted brings no monster.
        var answered = Table(0, [], [], [], DuelPhase.Main, mySets: Row(Trap(haunted) with { Properties = 21u << 20 | 4u << 17 }), theirSets: Row(Spell(typhoon, 5)), myGrave: [Monster(15, 1500)]);
        Search(answered, new ActivationIntent(0, true), typhoon);
        check(answered.Monsters[0, 0] is null && answered.Spells[0, 0] is null && answered.Graveyard(0).Count == 2 && answered.Graveyard(1).Count == 1,
            "Demo: Call Of The Haunted destroyed on the chain brings no monster");

        // 1797947033 #603: Lightforce Sword needs only a card in the opponent's hand, not their draw.
        const ushort lightforce = 964, nuvia = 1413;
        var ending = Table(1, [Monster(18, 100)], [], [], DuelPhase.Main, mySets: Row(Trap(lightforce)));
        Play(ending, new EndTurnIntent(), lightforce);
        check(ending.HandFor(1).Count == 0 && ending.Spells[0, 0] is null, "Demo: Lightforce Sword may be used at the end of a turn");

        // 1797947882 #185: Nuvia the Wicked is weaker once the monster the CPU plans would be there; the field itself stays as it was.
        var wicked = Table(0, [], Row(Monster(3, 1000)), Row(Monster(nuvia, 2000, 800)), DuelPhase.Main);
        int now = wicked.BattleProspectOf(1, 0).Stats.Attack;
        check(wicked.BattleProspectBeside(1, 0, 0, 1, Monster(4, 1200), [])?.Stats.Attack == now - 200 &&
            wicked.BattleProspectBeside(1, 0, 0, 1, Monster(4, 1200), [0])?.Stats.Attack == now &&
            wicked.BattleProspectOf(1, 0).Stats.Attack == now && wicked.Monsters[0, 1] is null && wicked.Monsters[0, 0] is not null,
            "Demo: a planned summon changes the ATK the CPU expects from the others");

        // 0056B730, 1797947292 #435: a monster in Defense Position or face-down has no attack ahead.
        var ahead = Table(0, [], Row(Monster(3, 1000), Monster(4, 1200), Monster(5, 900)), [], DuelPhase.Battle);
        ahead.DefensePosition[0, 1] = ahead.DefensePosition[0, 2] = ahead.MonsterFaceDown[0, 2] = true;
        check(Enumerable.Range(0, 5).Where(zone => ahead.AttackStillAhead(0, zone)).SequenceEqual([0]), "Demo: only a monster in Attack Position has its attack ahead");

        // 1797952948 #52-111: Goblin Attack Force turns to Defense Position only when its attack was not stopped at the declaration.
        const ushort goblin = 1344, cylinder = 1214;
        foreach (bool stopped in new[] { false, true })
        {
            var raid = Table(0, [], Row(Monster(goblin, 2300)), Row(Monster(14, 1900)), DuelPhase.Battle, theirSets: Row(Trap(cylinder)));
            Play(raid, new AttackIntent(0, 0), stopped ? [cylinder] : []);
            Play(raid, new BattlePhaseIntent(false));
            check(raid.DefensePosition[0, 0] == !stopped && raid.Life[0] == (stopped ? 5700 : 8000), $"Demo: Goblin Attack Force after an attack {(stopped ? "Magic Cylinder stopped" : "that went through")}");
        }

        // 1797952150 #987-1014: a monster taken from the opponent goes back to its owner's hand, and that is the hand shuffled.
        const ushort heart = 1027;
        var stolen = Table(0, [Spell(heart)], Row(Monster(12, 1200)), Row(Monster(18, 1000), Monster(penguin, 750, 500)), DuelPhase.Main);
        stolen.MonsterFaceDown[1, 1] = stolen.DefensePosition[1, 1] = true;
        Play(stolen, new ActivationIntent(0, false));
        Play(stolen, new BattlePhaseIntent(true));
        Play(stolen, new AttackIntent(0, 1), penguin);
        var shuffled = stolen.Actions.Trace.Where(entry => entry.Stage == ActionTraceStage.Executed).Select(entry => entry.Entry.Command).OfType<ShuffleHandCommand>().Select(command => command.Side);
        check(stolen.HandFor(1).Count == 1 && stolen.HandFor(0).Count == 1 && shuffled.Order().SequenceEqual([0, 1]), "Demo: Penguin Soldier shuffles the hand of each card's owner");

        // 0058C4C5: a token sent back by Morphing Jar #2 leaves no card in the Deck and brings no monster.
        const ushort jar = 1163, sheep = 1922;
        var herd = Table(0, [], Row(Monster(jar, 800, 700), Monster(sheep, 0)), Row(Monster(14, 1900)), DuelPhase.Main);
        herd.MonsterFaceDown[0, 0] = herd.DefensePosition[0, 0] = true;
        Play(herd, new ChangePositionIntent(0), jar);
        check(Enumerable.Range(0, 5).Count(z => herd.Monsters[0, z] is not null) == 1 && Enumerable.Range(0, 5).Count(z => herd.Monsters[1, z] is not null) == 1 &&
            herd.DeckCount(0) == 3 && !herd.DeckSnapshot(0).Any(card => card.Id == sheep), "Demo: Morphing Jar #2 gives nothing for a token");

        // 1797966459 #223-272, 1797967414 #380: an attacked Morphing Jar #2 the battle does not destroy goes back to the Deck too; one it
        // destroys stays, and its summons open no window, since the battle's own event comes after them.
        foreach (bool dies in new[] { false, true })
        {
            var flippedJar = Table(1, [], Row(Monster(jar, 800, 700)), Row(Monster(14, dies ? 1900 : 600)), DuelPhase.Battle, theirSets: Row(Trap(torrential)));
            flippedJar.MonsterFaceDown[0, 0] = flippedJar.DefensePosition[0, 0] = true;
            var windows = Play(flippedJar, new AttackIntent(0, 0));
            check(flippedJar.Graveyard(0).Any(card => card.Id == jar) == dies && Enumerable.Range(0, 5).Any(zone => flippedJar.Monsters[0, zone] is not null && flippedJar.MonsterFaceDown[0, zone]) != dies &&
                windows.Contains(torrential) != dies, $"Demo: Morphing Jar #2 attacked and {(dies ? "destroyed" : "alive")}");
        }

        // 005ABA3E, 1797961569 #184: Card of Safe Return answers a monster of its controller's Graveyard, not one of the opponent's.
        const ushort safeReturn = 1429, reborn = 1008;
        foreach (bool mineToRevive in new[] { true, false })
        {
            Card[] grave = [Monster(16, 1500)];
            var revival = Table(0, [Spell(reborn)], [], [], DuelPhase.Main, mySets: Row(Spell(safeReturn, 4)), myGrave: mineToRevive ? grave : null, theirGrave: mineToRevive ? null : grave);
            revival.SpellFaceDown[0, 0] = false;
            Search(revival, new ActivationIntent(0, false), safeReturn);
            check(revival.Monsters[0, 0]?.Id == 16 && revival.HandFor(0).Count == (mineToRevive ? 1 : 0), $"Demo: Card of Safe Return and a monster of {(mineToRevive ? "its own" : "the opponent's")} Graveyard");
        }

        // 1797971144 #240-259: Torrential Tribute joins the chain of Card of Safe Return, and the summon has no other window.
        {
            var revival = Table(0, [Spell(reborn)], Row(Monster(12, 1200)), [], DuelPhase.Main, mySets: Row(Spell(safeReturn, 4)), theirSets: Row(Trap(torrential)), myGrave: [Monster(16, 1500)]);
            revival.SpellFaceDown[0, 0] = false;
            var prompts = new List<ActivationPromptEvent?>();
            revival.Submit(new ActivationIntent(0, false), out _, ActionOrigin.Test);
            for (int tick = 0; tick < 400 && (revival.Actions.IsBusy || revival.PendingCardSelection is not null); tick++)
            {
                if (revival.PendingCardSelection is { } list) revival.Submit(new ZoneChoiceIntent([list.EligibleCards[0].SourceIndex]), out _, ActionOrigin.Test);
                if (revival.Actions.PendingDecision is { } ask)
                {
                    if (ask.Kind == EffectDecisionKind.ActivateCard) prompts.Add(ask.Prompt?.Event);
                    revival.Actions.SubmitDecision(ask.Id, ask.Kind == EffectDecisionKind.OptionalEffect ? EffectDecisionAnswer.Accept : EffectDecisionAnswer.Decline);
                }
                revival.Actions.Tick();
            }
            check(prompts.Count(at => at == ActivationPromptEvent.ChainLink) == 1 && !prompts.Contains(ActivationPromptEvent.SpecialSummoned) && revival.HandFor(0).Count == 1,
                "Demo: a card made for the summon answers Card of Safe Return's chain");
        }

        // 1797970077 #485-507: the two monsters of one Tribute Summon form one chain, the last one first.
        const ushort witch = 0x23D, fiend = 0x2F;
        var pairSummon = Table(0, [Monster(19, 2400, level: 7)], Row(Monster(witch, 1100, 1200), Monster(fiend, 1000, 600, 3)), [], DuelPhase.Main);
        Search(pairSummon, new NormalPlacementIntent(0, 2, false, [0, 1]));
        var shownLinks = pairSummon.Actions.Trace.Where(entry => entry.Stage == ActionTraceStage.Executed).Select(entry => entry.Entry.Command).OfType<ShowChainLinksCommand>().ToArray();
        check(shownLinks is [{ Links.Count: 2 }] && pairSummon.HandFor(0).Count == 2, "Demo: Witch of the Black Forest and Sangan Tributed together are links 1 and 2");

        // Forced Requisition is turned up after a discard an effect made (1797969654 #25-39), not one paid as a cost (1797952789 #518-527).
        const ushort requisition = 1142, doomed = 1023;
        var costly = Table(0, [Spell(doomed), Monster(16, 1500)], [], Row(Monster(14, 1900)), DuelPhase.Main, mySets: Row(Trap(requisition) with { Properties = 21u << 20 | 4u << 17 }));
        Search(costly, new ActivationIntent(0, false), requisition);
        check(costly.Monsters[1, 0] is null && costly.SpellFaceDown[0, 0], "Demo: a discard paid as a cost does not turn up Forced Requisition");

        // 1797969427 #467-498: the opponent's Field Spell goes when the new one resolves, and stays when that one is destroyed first.
        const ushort gate = 1547;
        foreach (bool stopped in new[] { false, true })
        {
            var fields = Table(0, [Spell(gate, 2)], [], [], DuelPhase.Main, theirSets: Row(Spell(typhoon, 5), Spell(gate, 2)));
            (fields.FieldSpells[1], fields.Spells[1, 1]) = (fields.Spells[1, 1], null);
            Search(fields, new ActivationIntent(0, false), stopped ? [typhoon] : []);
            check((fields.FieldSpells[1] is null) != stopped && (fields.FieldSpells[0] is null) == stopped, $"Demo: the opponent's Field Spell when the new one {(stopped ? "is destroyed on the chain" : "resolves")}");
        }

        // 005965E0, 1797924843 #405: Beast of Gilfer Tributed for a summon is shown and equips nothing.
        const ushort gilfer = 1242;
        var offering = Table(0, [Monster(19, 2000, level: 5)], Row(Monster(gilfer, 2200)), Row(Monster(14, 1900)), DuelPhase.Main);
        Play(offering, new NormalPlacementIntent(0, 0, false, [0]), gilfer);
        check(offering.Monsters[0, 0]?.Id == 19 && offering.Graveyard(0).Count == 1 && offering.Spells[0, 0] is null, "Demo: a Tributed Beast of Gilfer equips nothing");
        var hole = Table(1, [Spell(335)], Row(Monster(gilfer, 2200)), [], DuelPhase.Main);
        Play(hole, new ActivationIntent(0, false), gilfer);
        check(hole.Graveyard(0).Count == 1, "Demo: with no monster left Beast of Gilfer stays in the Graveyard");

        // 005A8090: the Standby Phase goes card by card (1797952121 #361-369: Mask of Dispel, Blast Sphere, then the cost of Mask of Brutality).
        ushort[] standby = [1420, 735, 1417, 1441];
        check(standby.OrderBy(YAMI.Cards.TurnPhaseEffects.StandbyPlace).SequenceEqual(new ushort[] { 1441, 1417, 735, 1420 }) &&
            YAMI.Cards.TurnPhaseEffects.StandbyPlace(1093) < YAMI.Cards.TurnPhaseEffects.StandbyRevivalPlace &&
            YAMI.Cards.TurnPhaseEffects.StandbyPlace(1426) > YAMI.Cards.TurnPhaseEffects.StandbyRevivalPlace, "Demo: the order of the Standby Phase");
    }
}
