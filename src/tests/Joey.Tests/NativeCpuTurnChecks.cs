using Joey.AI;
using Joey.Core;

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
            NativeCpuActivations.Responses.Count == 100 && Lists(Dice.Id) == 0 && NativeCpuActivations.Responses.Any(entry => entry.Card == Dice.Id) &&
            Lists(ChangeOfHeart.Id) == 1, "I03 the original's activation lists, and Graceful Dice only as an answer");

        var strong = Monster(3, "Strong", 1500);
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

        Battles(check);
        Summons(check);
        SpellbindingCircle(check);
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
}
