using YAMI.Core;

/// <summary>The monster that inflicted battle damage acts between the Life Points and the battle explosion (00578540).</summary>
internal static class BattleDamageInflictedChecks
{
    private static Card Monster(ushort id, int attack, int defense = 0) =>
        new(id, id, $"M{id}", "", 3u << 20 | 4u << 25 | 2u << 29 | (uint)(attack / 10) << 9 | (uint)(defense / 10));
    private static Card?[] Row(params Card?[] cards) => [.. cards, .. new Card?[5 - cards.Length]];

    private sealed class Open : IPresentationGate
    {
        public bool CanAdvance => true;
        public bool CanComplete(QueuedDuelCommand command, CommandResult result) => true;
    }

    // Side 0 attacks with its first monster; returns the names of the commands that were applied.
    private static (Duel Duel, List<string> Ran) Attack(Card attacker, Card? defender, Card[]? theirHand = null, Card[]? myDeck = null,
        bool accept = true, Card[]? theirGrave = null, bool defense = false)
    {
        var duel = Duel.FromPartialObservation(1, theirHand ?? [], Row(attacker), Row(defender), 8000, equipmentContextResolved: true,
            side1Graveyard: theirGrave, side0Deck: myDeck ?? [Monster(20, 100), Monster(21, 100), Monster(22, 100)], side1Deck: [Monster(23, 100), Monster(24, 100), Monster(25, 100)],
            checkpoint: new(4, DuelPhase.Main, DrawTaken: true));
        duel.ConfigureActionQueue(new Open());
        if (defense) duel.DefensePosition[1, 0] = true;
        void Drain()
        {
            for (int tick = 0; tick < 400 && (duel.Actions.IsBusy || duel.PendingCardSelection is not null); tick++)
            {
                if (duel.PendingCardSelection is { } list)
                    duel.Submit(new ZoneChoiceIntent([list.EligibleCards[0].SourceIndex]), out _, ActionOrigin.Test);
                if (duel.Actions.PendingDecision is { } request)
                    duel.Actions.SubmitDecision(request.Id, accept && request.Kind == EffectDecisionKind.OptionalEffect ? EffectDecisionAnswer.Accept : EffectDecisionAnswer.Decline);
                duel.Actions.Tick();
            }
        }
        duel.Submit(new EndTurnIntent(), out _, ActionOrigin.Test); Drain();
        duel.Submit(new BattlePhaseIntent(true), out _, ActionOrigin.Test); Drain();
        int from = duel.Actions.Trace.Count;
        duel.Submit(defender is null ? new DirectAttackIntent(0) : new AttackIntent(0, 0), out _, ActionOrigin.Test); Drain();
        return (duel, duel.Actions.Trace.Skip(from).Where(entry => entry.Stage == ActionTraceStage.Executed && entry.Result?.Outcome == CommandOutcome.Applied)
            .Select(entry => entry.Entry.Command.GetType().Name).ToList());
    }

    private static bool InOrder(List<string> ran, params string[] names)
    {
        int at = -1;
        return names.All(name => (at = ran.FindIndex(at + 1, one => one == name)) >= 0);
    }

    public static void Run(Action<bool, string> check)
    {
        const ushort hat = 113, sorcerer = 219, butcher = 522, drill = 1328, kycoo = 1511, paracide = 762, kuriboh = 57;
        var (taken, ran) = Attack(Monster(hat, 1000), Monster(30, 500), theirHand: [Monster(31, 100), Monster(32, 100)]);
        check(taken.HandFor(1).Count == 1 && taken.Life[1] == 7500 &&
            InOrder(ran, nameof(DamageCommand), nameof(ShowCardEffectCommand), nameof(PickRandomFromHandCommand), nameof(DiscardCommand), nameof(FinishBattleRemovalCommand)),
            "Battle damage: White Magical Hat takes a random card before the battle explosion");

        var (drawn, _) = Attack(Monster(sorcerer, 900), Monster(30, 500));
        check(drawn.HandFor(0).Count == 1 && drawn.DeckCount(0) == 2, "Battle damage: Masked Sorcerer draws one");
        var (fed, _) = Attack(Monster(butcher, 1800), null);
        check(fed.HandFor(1).Count == 2 && fed.Life[1] == 6200, "Battle damage: The Bistro Butcher makes the opponent draw two, in a direct attack too");

        Card[] deck = [Monster(20, 100), Monster(21, 100), Monster(paracide, 500), Monster(22, 100)];
        var (placed, _) = Attack(Monster(drill, 1100), Monster(30, 500), myDeck: deck);
        check(placed.DeckSnapshot(0)[0].Id == paracide && placed.DeckCount(0) == 4, "Battle damage: Drill Bug puts Parasite Paracide on top");
        var (kept, shown) = Attack(Monster(drill, 1100), Monster(30, 500));
        check(kept.DeckCount(0) == 3 && !shown.Contains(nameof(ShowCardEffectCommand)), "Battle damage: without Parasite Paracide Drill Bug shows nothing");

        // 00578540 runs before the explosion: the monster Kycoo destroys is not in the Graveyard yet.
        var (removed, order) = Attack(Monster(kycoo, 1800), Monster(30, 500), theirGrave: [Monster(33, 100)]);
        check(removed.Graveyard(1).Count == 1 && removed.Graveyard(1)[0].Id == 30 && InOrder(order, nameof(BanishCommand), nameof(FinishBattleRemovalCommand)),
            "Battle damage: Kycoo chooses before the destroyed monster reaches the Graveyard");

        // No damage, no effect: a Defense Position target, or Kuriboh discarded.
        var (wall, _) = Attack(Monster(hat, 1000), Monster(30, 500), theirHand: [Monster(31, 100)], defense: true);
        check(wall.HandFor(1).Count == 1, "Battle damage: no damage, no effect");
        var (guarded, _) = Attack(Monster(hat, 1000), Monster(30, 500), theirHand: [Monster(kuriboh, 300), Monster(31, 100)]);
        check(guarded.Life[1] == 8000 && guarded.HandFor(1).Count == 1 && guarded.Graveyard(1).Count == 2, "Battle damage: Kuriboh answers White Magical Hat too");
    }
}
