using YAMI.AI;
using YAMI.Core;

/// <summary>I03: the order of Joey's turn and when he wants a card, as read from the original (ai-turn-order-2026-12-22.md).</summary>
internal static class NativeCpuTurnChecks
{
    private static readonly Card ChangeOfHeart = Spell(1027, "Change of Heart"), Typhoon = Spell(1079, "Mystical Space Typhoon", quick: true),
        Dice = Spell(1203, "Graceful Dice", quick: true), Pot = Spell(1010, "Pot of Greed"), Mirror = new(1056, 1056, "Mirror Force", "", 21u << 20);

    private static Card Spell(ushort id, string name, bool quick = false) => new(id, id, name, "", 22u << 20 | (quick ? 5u << 17 : 0));
    private static Card Monster(ushort id, string name, int attack) => new(id, id, name, "", 1u << 20 | (uint)(attack / 10) << 9);

    private static CpuAction Decide(Duel duel) => new CpuDuelController(0).Decide(duel).Choices[0].Action;

    private static Duel Table(Card[] hand, Card?[]? mine = null, Card?[]? theirs = null, Card?[]? theirSets = null) =>
        Duel.FromPartialObservation(0, hand, mine ?? new Card?[5], theirs ?? new Card?[5], 8000,
            checkpoint: new(3, DrawTaken: true, Side1SetSpells: theirSets));

    public static void Run(Action<bool, string> check)
    {
        int Lists(ushort card) => new[] { NativeCpuActivations.BeforeSummon, NativeCpuActivations.AfterSummon, NativeCpuActivations.EndOfTurn }
            .Count(list => list.Any(entry => entry.Card == card));
        check(NativeCpuActivations.BeforeSummon.Count == 31 && NativeCpuActivations.AfterSummon.Count == 114 && NativeCpuActivations.EndOfTurn.Count == 22 &&
            NativeCpuActivations.Responses.Count == 76 && NativeCpuActivations.ChainResponses.Count == 24 && Lists(Dice.Id) == 0 && NativeCpuActivations.Responses.Any(entry => entry.Card == Dice.Id) &&
            Lists(ChangeOfHeart.Id) == 1, "I03 the original's activation lists, and Graceful Dice only as an answer");

        var strong = Monster(3, "Strong", 1500);

        // 005AB106: The Fiend Megacyber is Special Summoned by its own condition, also after the turn's Normal Summon.
        var megacyber = new Card(1350, 1350, "The Fiend Megacyber", "", 1u << 20 | 6u << 25 | 220u);
        Duel Facing(int monsters) => Table([strong, megacyber], theirs: [.. Enumerable.Repeat<Card?>(strong, monsters), .. new Card?[5 - monsters]]);
        var outnumbered = Facing(3);
        var placing = outnumbered.CreatePrimitiveActionQueue();
        bool placed = outnumbered.TryQueueNormalPlacement(0, 0, faceDown: false, out _);
        for (int i = 0; i < 100 && placing.IsBusy; i++) placing.Tick();
        check(!Facing(1).SummonsAsSpecial(1) && !Facing(1).CanSummonFromHand(1) && placed && outnumbered.SummonsAsSpecial(0) &&
            outnumbered.CanSummonFromHand(0) && !outnumbered.CanSetFromHand(0) && outnumbered.SummonTributesFor(0) == 0,
            "C the Fiend Megacyber is a Special Summon with two monsters fewer, even after the Normal Summon");

        // 005B48D0: the cards that heal wait for Fire Princess when he holds her.
        Card heal = Spell(338, "Red Medicine"), princess = Monster(1434, "Fire Princess", 1300);
        check(NativeCpuWishes.Wants(Table([heal]), 0, heal) == true && NativeCpuWishes.Wants(Table([heal, princess]), 0, heal) == false &&
            NativeCpuWishes.Wants(Table([heal, princess], mine: [princess with { }, null, null, null, null]), 0, heal) == true, "I07 healing waits for Fire Princess");
        // 005B4B30: Limiter Removal for two Machines. 005DD858: the monsters whose effect he uses.
        Card limiter = Spell(1314, "Limiter Removal", quick: true), machine = new(7, 7, "Machine", "", 7u << 20 | 100u << 9);
        check(NativeCpuWishes.Wants(Table([limiter], mine: [machine, machine with { }, null, null, null]), 0, limiter) == true &&
            NativeCpuWishes.Wants(Table([limiter], mine: [machine, strong, null, null, null]), 0, limiter) == false, "I07 Limiter Removal needs two Machines");
        check(NativeCpuActivations.MonsterEffects.Count == 15 && NativeCpuActivations.MonsterEffects.All(entry => entry.Card is not (88 or 1430 or 1513)),
            "I07 Joey never uses the effect of Catapult Turtle, Lady Panther or Bazoo");
        var enemy = new Card?[] { Monster(141, "Weak", 1000), null, null, null, null };
        // Nothing in the hand needs a Tribute: Joey does not take the monster just to attack with it.
        check(NativeCpuWishes.Wants(Table([ChangeOfHeart, strong], theirs: enemy), 0, ChangeOfHeart) == false,
            "I03 Change of Heart waits for a monster to Tribute Summon");
        var hidden = Table([Typhoon], theirSets: [Mirror, null, null, null, null]);
        bool waits = NativeCpuWishes.Wants(hidden, 0, Typhoon) == false;
        hidden.SpellFaceDown[1, 0] = false;
        check(waits && NativeCpuWishes.Wants(hidden, 0, Typhoon) == true, "I03 Mystical Space Typhoon goes for a face-up card");

        check(Decide(Table([Pot, strong, Mirror])) == CpuAction.Summon, "I03 the Normal Summon comes before the second list and the Sets");
        check(Decide(Table([Mirror], mine: [strong, null, null, null, null])) is CpuAction.BeginBattle &&
            Decide(Table([Mirror])) == CpuAction.Set, "I03 Traps are Set after the Battle Phase, or when there is none");
        check(Decide(Table([Dice])) == CpuAction.Set, "I03 a Quick-Play Spell is Set, not activated");

        // 005AF370: the weakest Normal Monster goes, or the strong one when he can bring it back; never a card he keeps.
        Card dragon = new(81, 81, "Red-Eyes B. Dragon", "", 1u << 20 | 7u << 25 | 240u << 9 | 200), elf = new(531, 531, "Gemini Elf", "", 1u << 20 | 4u << 25 | 190u << 9 | 90),
            reborn = Spell(1008, "Monster Reborn");
        int Discarded(params Card[] hand) => new NativeCpuPicks(Table(hand), 0).EndDiscard();
        check(Discarded(Pot, dragon, elf) == 2 && Discarded(reborn, dragon, elf) == 1 && Discarded(Pot, ChangeOfHeart, Dice) == 2 && Discarded(Pot, ChangeOfHeart) == -1,
            "I07 Joey's discard: the weakest Normal Monster, or his strongest with Monster Reborn at hand");

        // 0056B7D0: Panther Warrior attacks only by offering another monster, so alone it is no threat.
        Card panther = Monster(744, "Panther Warrior", 2000), fighter = Monster(3, "Strong", 1500);
        bool FaceUp(params Card[] theirs) => new CpuDuelController(0).Decide(Table([fighter], theirs: [.. theirs, .. new Card?[5 - theirs.Length]])).Choices[0].Intent is NormalPlacementIntent { FaceDown: false };
        check(FaceUp(panther) && !FaceUp(panther, Monster(4, "Other", 1600)), "I07 a lone Panther Warrior does not keep his monster face-down");

        // The same function stops Zombyra the Dark against an empty field; the monster summoned there goes face-up.
        check(FaceUp(Monster(1523, "Zombyra the Dark", 2100) with { Name = "Zombyra the Dark" }) && !FaceUp(Monster(7, "Huge", 2500)), "I07 Zombyra the Dark is no threat to an empty field");
        // 005B0330 counts 1000 for each empty zone of the opponent: with few Life Points he feels pressed and lets go of Copycat.
        var copycat = Table([Monster(1246, "Copycat", 0)]);
        bool kept = Decide(copycat) == CpuAction.EndTurn;
        copycat.Life[0] = 1200;
        check(kept && new CpuDuelController(0).Decide(copycat).Choices[0].Intent is NormalPlacementIntent, "I07 Copycat stays in the hand until he is pressed");
        // 1797961488 #93: with The Last Warrior from Another Planet in play he still chooses for the battle he cannot have, and Sets that monster.
        Card Fighter(ushort id, int attack, int defense) => new(id, id, $"M{id}", "", 1u << 20 | 4u << 25 | (uint)(attack / 10) << 9 | (uint)(defense / 10));
        var locked = Table([Fighter(1401, 500, 1200), Fighter(1113, 1800, 400)], theirs: [Fighter(1526, 2350, 2300), Fighter(1413, 2000, 800), null, null, null]);
        locked.MonsterFaceDown[1, 1] = locked.DefensePosition[1, 1] = true;
        check(new CpuDuelController(0).Decide(locked).Choices[0].Intent is NormalPlacementIntent { HandIndex: 1, FaceDown: true }, "I07 when nobody may summon, he Sets the monster he would attack with");
        // A monster Set after the battle was ruled out does not bring the battle back (Panther Warrior's Tribute).
        var late = Table([Monster(9, "Fodder", 100) with { Properties = 1u << 20 | 10u << 9 | 100u }], mine: [panther, null, null, null, null], theirs: enemy);
        late.ConfigureActionQueue(new OpenGate());
        var patient = new CpuDuelController(0);
        for (int step = 0; step < 6 && late.ActivePlayer == 0 && patient.Step(late).Status == CpuStepStatus.Acted; step++)
            for (int tick = 0; tick < 200 && late.Actions.IsBusy; tick++) late.Actions.Tick();
        check(late.Monsters[0, 1] is not null && late.Monsters[1, 0] is not null, "I07 no battle after the monster of the end of the turn");

        // Demo duels: the first list belongs to the start of the turn, and the second one not to the duel's first turn.
        var trunade = Spell(1080, "Giant Trunade");
        var clear = Table([trunade], mine: [strong, null, null, null, null], theirSets: [Mirror, null, null, null, null]);
        bool opens = Decide(clear) == CpuAction.Spell;
        var summoned = Table([strong, trunade], theirSets: [Mirror, null, null, null, null]);
        summoned.ConfigureActionQueue(new OpenGate());
        var joey = new CpuDuelController(0);
        for (int step = 0; step < 6 && summoned.Phase == DuelPhase.Main && joey.Step(summoned).Status == CpuStepStatus.Acted; step++)
            for (int tick = 0; tick < 200 && summoned.Actions.IsBusy; tick++) summoned.Actions.Tick();
        check(opens && summoned.Monsters[0, 0] is not null && summoned.Hand.Any(card => card.Id == trunade.Id), "I07 Giant Trunade is not played after the summon it would have helped");
        CpuAction PotOnTurn(int turn) => Decide(Duel.FromPartialObservation(0, [Pot], new Card?[5], new Card?[5], 8000,
            side0Deck: [strong, strong, strong], side1Deck: [strong, strong, strong], checkpoint: new(turn, DrawTaken: true)));
        check(PotOnTurn(1) == CpuAction.EndTurn && PotOnTurn(3) == CpuAction.Spell, "I07 no Spell of the second list in the duel's first turn");

        Battles(check);
        Summons(check);
        SpellbindingCircle(check);
        Revivals(check);
        BoardWishes(check);
        Answers(check);
    }

    private sealed class OpenGate : IPresentationGate
    {
        public bool CanAdvance => true;
        public bool CanComplete(QueuedDuelCommand command, CommandResult result) => true;
    }

    private static Duel InBattle(Card?[] mine, Card?[] theirs)
    {
        var duel = Table([], mine, theirs);
        duel.ConfigureActionQueue(new OpenGate());
        duel.Submit(new BattlePhaseIntent(true), out _, ActionOrigin.Test);
        for (int tick = 0; tick < 100 && duel.Actions.IsBusy; tick++) duel.Actions.Tick();
        return duel;
    }

    private static void Battles(Action<bool, string> check)
    {
        // 005B0B90: the weakest attacker goes first. 005B0D90: it takes the target with the best score.
        var duel = InBattle([Monster(3, "Strong", 1900), Monster(4, "Middle", 1500), null, null, null],
            [Monster(5, "Frail", 1000), Monster(6, "Tough", 1400), null, null, null]);
        check(duel.Phase == DuelPhase.Battle && new CpuDuelController(0).Decide(duel).Choices[0].Intent is AttackIntent { AttackerSlot: 1, DefenderSlot: 0 },
            "I05 the weakest attacker goes first, at the target that costs the opponent most");
        // 005B05A0: a monster that could turn to Defense does not attack beside one with 1000 ATK more.
        var exposed = Table([], [Monster(4, "Middle", 1500), null, null, null, null], [Monster(5, "Frail", 1000), Monster(7, "Huge", 2500), null, null, null]);
        check(Decide(exposed) != CpuAction.BeginBattle, "I05 no attack that would leave the monster exposed to 1000 ATK more");
    }

    private static void Summons(Action<bool, string> check)
    {
        // 005B1360 prefers the summon that wins the battle; 005AE270 decides the position of the others.
        var winning = Table([Monster(8, "Wall", 800) with { Properties = 1u << 20 | 80u << 9 | 200u }, Monster(3, "Strong", 1900)], theirs: [Monster(6, "Tough", 1400), null, null, null, null]);
        check(new CpuDuelController(0).Decide(winning).Choices[0].Intent is NormalPlacementIntent { HandIndex: 1, FaceDown: false }, "I05 the summon that raises the expected damage");
        var walled = Table([Monster(8, "Wall", 800) with { Properties = 1u << 20 | 80u << 9 | 200u }], theirs: [Monster(7, "Huge", 2500), null, null, null, null]);
        check(new CpuDuelController(0).Decide(walled).Choices[0].Intent is NormalPlacementIntent { FaceDown: true }, "I05 a wall goes face-down before a stronger monster");
        check(Decide(Table([new Card(16, 16, "Right Leg of the Forbidden One", "", 1u << 20 | 1u << 25)])) == CpuAction.EndTurn, "I05 the pieces of Exodia stay in the hand");
    }

    // Found by comparing with the replays: the Trap held the position, but the monster could still attack.
    private static void SpellbindingCircle(Action<bool, string> check)
    {
        var circle = new Card(348, 348, "Spellbinding Circle", "", 21u << 20 | 4u << 17);
        Card[] deck = [Monster(20, "A", 100), Monster(21, "B", 100), Monster(22, "C", 100)];
        var duel = Duel.FromPartialObservation(0, [], [Monster(3, "Strong", 1900), null, null, null, null], new Card?[5], 8000,
            side0Deck: deck, side1Deck: [.. deck], checkpoint: new(3, DrawTaken: true, Side1SetSpells: [circle, null, null, null, null]));
        var queue = duel.ConfigureActionQueue(new OpenGate());
        bool Play(DuelIntent intent)
        {
            bool admitted = duel.Submit(intent, out _, ActionOrigin.Test);
            for (int tick = 0; tick < 300 && (queue.IsBusy || duel.PendingCardChoice is not null); tick++)
            {
                if (duel.PendingCardChoice is { } choice) duel.Submit(new CardChoiceIntent(choice.Id, choice.Options[0].Target), out _, ActionOrigin.Test);
                else if (queue.PendingDecision is { } request) queue.SubmitDecision(request.Id, EffectDecisionAnswer.Accept, request.Choices is { Count: > 0 } offered ? offered[0] : null);
                queue.Tick();
            }
            return admitted && !queue.IsBusy;
        }
        check(Play(new BattlePhaseIntent(true)) && Play(new AttackIntent(0, -1)) && !duel.SpellFaceDown[1, 0] && duel.Life[1] == 8000, "Spellbinding Circle stops the attack");
        bool later = Play(new BattlePhaseIntent(false)) && Play(new EndTurnIntent());
        if (duel.CanDraw) later &= Play(new TurnDrawIntent());
        later &= Play(new EndTurnIntent());
        if (duel.CanDraw) later &= Play(new TurnDrawIntent());
        check(later && duel.ActivePlayer == 0 && !duel.CouldAttackInBattle(0) && !duel.CanChangePosition(0),
            "Spellbinding Circle holds the monster on later turns: no attack, no change of position");
    }

    // 00568BD0: a monster that only a Special Summon brings out is revived only after it came out once.
    private static void Revivals(Action<bool, string> check)
    {
        const uint light = 1u << 29;
        Card reborn = Spell(1008, "Monster Reborn"), wall = Monster(368, "Wall Shadow", 1600), soul = Monster(PurityId, "Soul of Purity and Light", 2000);
        Card first = Monster(20, "Light A", 1000), second = Monster(21, "Light B", 1000);
        first = first with { Properties = first.Properties | light };
        second = second with { Properties = second.Properties | light };
        const uint effect = 1u << 18;
        soul = soul with { Properties = soul.Properties | light | effect };
        wall = wall with { Properties = wall.Properties | effect };
        Duel With(Card[] hand, params Card[] graveyard)
        {
            var made = Duel.FromPartialObservation(0, hand, new Card?[5], new Card?[5], 8000, side0Graveyard: graveyard, checkpoint: new(3, DrawTaken: true));
            made.ConfigureActionQueue(new OpenGate());
            return made;
        }
        check(!With([reborn], wall).CanQueueFixedSpellActivation(DuelZone.Hand, 0) && With([reborn], first).CanQueueFixedSpellActivation(DuelZone.Hand, 0),
            "Monster Reborn cannot take a Wall Shadow that was never summoned");

        var duel = With([soul, reborn], first, second);
        var queue = duel.Actions;
        void Drain() { for (int tick = 0; tick < 300 && queue.IsBusy; tick++) queue.Tick(); }
        duel.TryCaptureCardTarget(0, DuelZone.Hand, 0, out var source);
        var cost = duel.QueuedGraveyardBanishSummonCandidates(source).Take(2).Select(candidate => candidate.Target).ToArray();
        bool summoned = duel.Submit(new GraveyardBanishSummonIntent(source, 0, cost, false), out _, ActionOrigin.Test);
        Drain();
        duel.TryCaptureCardTarget(0, DuelZone.Monster, 0, out var onField);
        queue.Enqueue(new DestroyCommand(0, onField), ActionOrigin.Test);
        Drain();
        check(summoned && duel.Graveyard(0).Any(card => card.Id == PurityId) && duel.CanQueueFixedSpellActivation(DuelZone.Hand, 0),
            "Monster Reborn may take a Special Summon monster that has been on the field");
    }

    private const ushort PurityId = 1515;

    private static void BoardWishes(Action<bool, string> check)
    {
        bool? Wish(Duel duel, Card card) => NativeCpuWishes.Wants(duel, 0, card);
        Card swords = Spell(347, "Swords of Revealing Light"), megamorph = Spell(656, "Megamorph"), block = Spell(1043, "Block Attack"), share = Spell(1059, "Share the Pain");
        Card?[] Row(params Card?[] cards) => [.. cards, .. new Card?[5 - cards.Length]];
        var behind = Table([swords], Row(Monster(3, "Weak", 1000)), Row(Monster(4, "Huge", 2500)));
        var ahead = Table([swords], Row(Monster(4, "Huge", 2500)), Row(Monster(3, "Weak", 1000)));
        check(Wish(behind, swords) == true && Wish(ahead, swords) == false, "I03 Swords of Revealing Light only when he is behind");
        behind.Spells[0, 0] = swords;
        check(Wish(behind, behind.Hand[0]) == false, "I03 not a second copy of Swords of Revealing Light");
        check(Wish(ahead, megamorph) == false && Wish(ahead, share) == false, "I03 Megamorph waits until his Life Points are lower, Share the Pain until he has more monsters");
        ahead.Life[0] = 3000;
        check(Wish(ahead, megamorph) == true, "I03 Megamorph with lower Life Points and a monster of 1500 ATK");
        // Joey looks at the opponent's hand for these two, as the original does.
        Card destruction = Spell(1221, "Card Destruction"), exchange = Spell(1205, "Exchange");
        Duel Facing(params Card[] held) => Duel.FromPartialObservation(1, held, Row(), Row(), 8000, side0Deck: [Monster(20, "A", 100)], side1Deck: [Monster(21, "B", 100)]);
        var strong = Facing(Monster(3, "Weak", 1000), swords);
        var plain = Facing(Monster(3, "Weak", 1000), Monster(5, "Middle", 1500));
        check(Wish(strong, destruction) == true && Wish(strong, exchange) == true && Wish(plain, destruction) == false && Wish(plain, exchange) == false &&
            Wish(Facing(swords), destruction) == false && Wish(Facing(swords), exchange) == true, "I03 Card Destruction and Exchange when the opponent holds a strong card");
        check(Wish(behind, block) == true && Wish(ahead, block) == false, "I03 Block Attack for an attacker he could only beat in Defense Position");
    }

    /// <summary>What Joey (side 0) says to the first question the opponent's play opens; null when nothing is asked.</summary>
    private static bool? Answer(Card?[] sets, Card?[] mine, Card?[] theirs, Card[] hand, DuelPhase phase, DuelIntent play, Card? theirFaceUp = null)
    {
        Card[] deck = [Monster(20, "A", 100), Monster(21, "B", 100), Monster(22, "C", 100)];
        Card?[] Row(Card?[] cards) => [.. cards, .. new Card?[5 - cards.Length]];
        var duel = Duel.FromPartialObservation(1, hand, Row(mine), Row(theirs), 8000, side0Deck: deck, side1Deck: [.. deck],
            checkpoint: new(4, phase, DrawTaken: true, Side0SetSpells: Row(sets), Side1SetSpells: Row([theirFaceUp])));
        if (theirFaceUp is not null) duel.SpellFaceDown[1, 0] = false;
        var queue = duel.ConfigureActionQueue(new OpenGate());
        duel.Submit(play, out _, ActionOrigin.Test);
        for (int tick = 0; tick < 300 && queue.IsBusy; tick++)
        {
            if (queue.PendingDecision is { } request)
            {
                if (request is { Kind: EffectDecisionKind.ActivateCard, Owner: 0 })
                    return CpuDuelController.DecideActivation(duel, request).Answer == EffectDecisionAnswer.Accept;
                queue.SubmitDecision(request.Id, EffectDecisionAnswer.Decline);
            }
            queue.Tick();
        }
        return null;
    }

    // ai-responses-2026-12-22.md: a Trap waits for the case it was made for.
    private static void Answers(Action<bool, string> check)
    {
        Card torrential = new(1425, 1425, "Torrential Tribute", "", 21u << 20), decree = new(1033, 1033, "Royal Decree", "", 21u << 20 | 2u << 17);
        Card weak = Monster(3, "Weak", 1000), strong = Monster(4, "Strong", 2000), middle = Monster(5, "Middle", 1500);
        bool? Attacked(Card own, Card attacker, Card? faceUp = null) => Answer([Mirror], [own], [attacker], [], DuelPhase.Battle, new AttackIntent(0, 0), faceUp);
        check(Attacked(middle, strong) == true && Attacked(strong, middle) == false, "I03 Mirror Force answers only an attack that beats his monster");
        check(Attacked(middle, strong, decree) != true, "I03 no Trap is spent under Royal Decree");
        bool? Summoned(Card[] mine, Card[] theirs) => Answer([torrential], mine, theirs, [weak], DuelPhase.Main, new NormalPlacementIntent(0, theirs.Length, false));
        check(Summoned([], [strong]) == true && Summoned([strong, middle], []) == false, "I03 Torrential Tribute only when the opponent is ahead");
    }
}
