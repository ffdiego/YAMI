using Joey.AI;
using Joey.Core;

/// <summary>Reinforcements, Castle Walls, Rush Recklessly, The Reliable Guardian and Snake Fang, and the window of the battle step.</summary>
internal static class BattleStatChecks
{
    private static Card Monster(ushort id, int attack, int defense) => new(id, id, $"M{id}", "", 4u << 25 | 3u << 20 | (uint)(attack / 10) << 9 | (uint)(defense / 10));
    private static Card?[] Row(params Card?[] cards) => [.. cards, .. new Card?[5 - cards.Length]];

    private static Duel Table(int active, Card[] hand, Card mine, Card theirs, DuelPhase phase, Card? mySet = null)
    {
        Card[] deck = [Monster(20, 100, 100), Monster(21, 100, 100), Monster(22, 100, 100)];
        var duel = Duel.FromPartialObservation(active, hand, Row(mine), Row(theirs), 8000, equipmentContextResolved: true, side0Deck: deck, side1Deck: [.. deck],
            checkpoint: new(active + 3, phase, DrawTaken: true, Side0SetSpells: Row(mySet), Side1SetSpells: new Card?[5]));
        duel.ConfigureActionQueue();
        return duel;
    }

    /// <summary>Plays the intent; <paramref name="answer"/> decides each question, and picks fall on side 0's monster unless told otherwise.</summary>
    private static List<ActivationPromptEvent?> Play(Duel duel, DuelIntent intent, Func<PendingEffectDecision, bool> answer, int pickSide = 0)
    {
        var asked = new List<ActivationPromptEvent?>();
        duel.Submit(intent, out _, ActionOrigin.Test);
        for (int tick = 0; tick < 400 && (duel.Actions.IsBusy || duel.PendingCardChoice is not null); tick++)
        {
            if (duel.PendingCardChoice is { } choice)
                duel.Submit(new CardChoiceIntent(choice.Id, choice.Options.First(option => option.Target.Side == pickSide).Target), out _, ActionOrigin.Test);
            if (duel.Actions.PendingDecision is { } request)
            {
                asked.Add(request.Prompt?.Event);
                duel.Actions.SubmitDecision(request.Id, answer(request) ? EffectDecisionAnswer.Accept : EffectDecisionAnswer.Decline);
            }
            duel.Actions.Tick();
        }
        return asked;
    }

    public static void Run(Action<bool, string> check, string? datPath)
    {
        using var archive = datPath is null ? null : new Archive(datPath);
        var catalog = archive is null ? null : Catalog.Load(archive).ToArray();
        Card Of(ushort id, uint classCode, uint subtype = 0) => catalog?.First(card => card.Id == id) ?? new Card(id, id, $"C{id}", "", classCode << 20 | subtype << 17);
        Card reinforcements = Of(1015, 21), rush = Of(1075, 22, 5), dice = Of(1203, 22, 5), mirror = Of(1056, 21);

        foreach (var (card, attack, defense) in new[] { (reinforcements, 500, 0), (Of(1016, 21), 0, 500), (rush, 700, 0), (Of(1076, 22, 5), 0, 700), (Of(1082, 21), 0, -500) })
        {
            var duel = Table(0, card.ClassCode == 22 ? [card] : [], Monster(3, 1000, 800), Monster(4, 1200, 800), DuelPhase.Main, card.ClassCode == 21 ? card : null);
            Play(duel, new ActivationIntent(0, card.ClassCode == 21), _ => false);
            bool changed = duel.AttackValue(0, 0) == 1000 + attack && duel.DefenseValue(0, 0) == 800 + defense && duel.Graveyard(0).Any(spent => spent.Id == card.Id);
            Play(duel, new EndTurnIntent(), _ => false);
            check(changed && duel.AttackValue(0, 0) == 1000 && duel.DefenseValue(0, 0) == 800, $"{card.Name} changes one monster until the end of the turn");
        }

        // Final Destiny: five discards, then both sides of the field, the Equip Card with its monster included.
        Card destiny = Of(1067, 22);
        Card[] costs = [.. Enumerable.Range(30, 5).Select(id => Monster((ushort)id, 100, 100))];
        var ended = Table(0, [destiny, .. costs, Monster(40, 100, 100)], Monster(3, 1000, 800), Monster(4, 1200, 800), DuelPhase.Main, reinforcements);
        ended.Submit(new ActivationIntent(0, false), out _, ActionOrigin.Test);
        for (int tick = 0; tick < 400 && (ended.Actions.IsBusy || ended.PendingCardSelection is not null); tick++)
        {
            if (ended.PendingCardSelection is { } list) ended.Submit(new ZoneChoiceIntent([.. list.EligibleCards.Take(list.MinSelections).Select(card => card.SourceIndex)]), out _, ActionOrigin.Test);
            if (ended.Actions.PendingDecision is { } request) ended.Actions.SubmitDecision(request.Id, EffectDecisionAnswer.Decline);
            ended.Actions.Tick();
        }
        check(ended.HandFor(0).Count == 1 && ended.Monsters.Cast<Card?>().All(card => card is null) && ended.Spells.Cast<Card?>().All(card => card is null) &&
            ended.Graveyard(0).Count == 8 && ended.Graveyard(1).Count == 1, "Final Destiny discards five cards and destroys the whole field");
        check(!Table(0, [destiny, .. costs.Take(4)], Monster(3, 1000, 800), Monster(4, 1200, 800), DuelPhase.Main).CanQueueFixedSpellActivation(DuelZone.Hand, 0),
            "Final Destiny needs five other cards in the hand");

        // Asked at the declaration and again in the battle step: each answer still counts for the damage.
        foreach (var moment in new[] { ActivationPromptEvent.BattleDeclared, ActivationPromptEvent.BattleStep })
        {
            var duel = Table(1, [], Monster(3, 1000, 800), Monster(4, 1200, 800), DuelPhase.Battle, reinforcements);
            var asked = Play(duel, new AttackIntent(0, 0), request => request.Prompt?.Event == moment);
            check(asked.Contains(moment) && duel.Monsters[1, 0] is null && duel.Monsters[0, 0] is not null && duel.Life[1] == 7700,
                $"Reinforcements saves the attacked monster ({moment})");
        }
        var plain = Table(1, [], Monster(3, 1000, 800), Monster(4, 1200, 800), DuelPhase.Battle, mirror);
        check(Play(plain, new AttackIntent(0, 0), _ => false).SequenceEqual([ActivationPromptEvent.BattleDeclared]), "Mirror Force is offered at the declaration only");

        // Demo duel 1797930428 #195: a Set target is face-up by the battle step, so Graceful Dice can count it.
        Duel Hidden(Card set)
        {
            var duel = Table(1, [], Monster(3, 1000, 800), Monster(4, 900, 800), DuelPhase.Battle, set);
            duel.MonsterFaceDown[0, 0] = duel.DefensePosition[0, 0] = true;
            return duel;
        }
        var revealed = Hidden(dice);
        var questions = Play(revealed, new AttackIntent(0, 0), _ => true);
        check(questions.SequenceEqual([ActivationPromptEvent.BattleStep]) && revealed.Monsters[0, 0] is not null && revealed.DefenseValue(0, 0) > 800,
            "Graceful Dice answers once the attacked monster is revealed");

        // 005B2E60 answers event 0x13 only: Joey keeps the card at the declaration and uses it in the battle step, on his attacked monster.
        var cpu = Table(1, [], Monster(3, 1000, 800), Monster(4, 1200, 800), DuelPhase.Battle, reinforcements);
        var used = new List<ActivationPromptEvent?>();
        Play(cpu, new AttackIntent(0, 0), request =>
        {
            bool yes = CpuDuelController.DecideActivation(cpu, request).Answer == EffectDecisionAnswer.Accept;
            if (yes) used.Add(request.Prompt?.Event);
            return yes;
        });
        check(used.SequenceEqual([ActivationPromptEvent.BattleStep]) && cpu.Monsters[1, 0] is null, "Joey uses Reinforcements in the battle step");
    }
}
