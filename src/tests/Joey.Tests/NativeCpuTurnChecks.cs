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
    }
}
