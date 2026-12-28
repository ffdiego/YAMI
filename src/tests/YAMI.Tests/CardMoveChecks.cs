using YAMI.Core;

/// <summary>V73: the four card moves forced in the original (28/12/2026), as the Core tells them to the presentation.</summary>
internal static class CardMoveChecks
{
    static Card Monster(ushort id) => new(id, id, $"Monster {id}", "", (1u << 20) | (4u << 25) | (150u << 9) | 100u);
    static Card Spell(ushort id) => new(id, id, $"Spell {id}", "", 22u << 20);
    static readonly Card[] catalogue = [Monster(901), Monster(902), Spell(1158), Spell(1205), Spell(1316), Spell(1319), Spell(1545)];

    static (Duel Duel, List<object> Moves, Func<string, bool> Do) Lab(params string[] setup)
    {
        var duel = DuelConsoleSession.EmptyLabDuel();
        var session = new DuelConsoleSession(duel, cards: catalogue);
        var moves = new List<object>();
        bool Do(string line)
        {
            bool ok = session.Execute(line) is { Success: true };
            for (int i = 0; i < 200 && session.Queue.IsBusy && session.Queue.PendingDecision is null; i++) session.Queue.Tick();
            return ok;
        }
        foreach (string line in setup)
            if (!Do(line)) throw new InvalidOperationException(line);
        duel.HandTransferred += moves.Add;
        duel.CardLeftField += moves.Add;
        duel.CardBanished += moves.Add;
        duel.MonsterReturned += moves.Add;
        duel.SpellTrapDestroyed += moves.Add;
        return (duel, moves, Do);
    }

    public static void Run(Action<bool, string> check)
    {
        string[] decks = [.. Enumerable.Repeat("spawn 902 0 deck", 5), .. Enumerable.Repeat("spawn 902 1 deck", 5)];

        var (duel, moves, act) = Lab([.. decks, "spawn 1545 1 spell 2 set", "spawn 1158 0 hand"]);
        check(act("activate hand 0") && act("select-flip 1 st 2"), "V73: Nobleman of Extermination takes a Set card");
        check(moves.OfType<DuelBanishment>().Single().Departure is { Side: 1, Zone: DuelZone.SpellTrap, Slot: 2, FaceDown: false, To: DuelZone.Banished, ToSide: 1 } &&
            !moves.OfType<DuelSpellTrapDestruction>().Any() && duel.Banished(1).Single().Id == 1545, "V73: the card leaves its zone whole and face-up, without breaking");

        (duel, moves, act) = Lab([.. decks, "spawn 901 0 monster 3 attack", "spawn 1319 0 hand"]);
        check(act("activate hand 0") && act("select-flip 0 3") && duel.Monsters[0, 3] is null, "V73: Dimensionhole removes the monster");
        moves.Clear();
        foreach (string line in new[] { "turn end", "turn draw", "turn end" }) check(act(line), "V73: " + line);
        check(!moves.OfType<DuelMonsterReturn>().Any(), "V73: it stays away through the opponent's turn");
        act("turn draw");
        check(moves.OfType<DuelMonsterReturn>().Single() is { Side: 0, Slot: 3, Owner: 0, FaceDown: false, Defense: false, Card.Id: 901 } && duel.Monsters[0, 3]?.Id == 901,
            "V73: the return is told, with the zone and the position");

        (duel, moves, act) = Lab([.. decks, "spawn 901 0 monster 0 attack", "spawn 1205 0 hand", "spawn 1545 0 hand", "spawn 1316 0 hand", "spawn 901 1 hand"]);
        check(act("activate hand 0") && act("select-hand 0") && act("select-hand 0"), "V73: Exchange takes a card from each hand");
        var swaps = moves.OfType<DuelHandTransfer>().Where(move => move is { From: DuelZone.Hand, To: DuelZone.Hand }).ToArray();
        check(swaps is [{ Player: 1, ToSide: 0, Card.Id: 901 }, { Player: 0, ToSide: 1, Card.Id: 1545 }], "V73: the activator's pick moves first, then the opponent's");
        check(duel.Actions.Trace.Where(entry => entry.Stage == ActionTraceStage.Executed).Select(entry => entry.Entry.Command).OfType<ShuffleHandCommand>()
            .Select(command => command.Side).SequenceEqual([0, 1]), "V73: both hands are shuffled, the turn player's first");
        int recovery = duel.HandFor(0).ToList().FindIndex(card => card.Id == 1316);
        check(!act($"activate hand {recovery}"), "V73: Monster Recovery is not offered with a card of the opponent's in the hand (00582440)");

        (duel, moves, act) = Lab([.. decks, "spawn 901 0 monster 0 attack", "spawn 1316 0 hand", "spawn 1545 0 hand", "spawn 1545 0 hand"]);
        check(act("activate hand 0") && act("select-flip 0 0"), "V73: Monster Recovery takes an own monster");
        check(moves.OfType<DuelHandTransfer>().Count(move => move is { From: DuelZone.Hand, To: DuelZone.Deck, Player: 0, ToSide: 0 }) == 2 && duel.HandFor(0).Count == 2 &&
            duel.DeckCount(0) == 6, "V73: each hand card goes back to the Deck, and as many are drawn");
    }
}
