namespace Joey.Cards;

// "FLIP: Return all Monster Cards on the field to their respective Decks and shuffle them.
// You and your opponent then pick up cards until you both have the same number of Monster
// Cards (Level 4 or lower) that were returned to each Deck. Special Summon the monsters on
// the field in face-down Defense Position. Any other cards picked up are discarded to the Graveyard."
[CardId(1163), Limited(2)]
public sealed class MorphingJar2 : FlipMonster
{
    private static bool Summonable(CardInfo card) =>
        card.IsMonster && card.Level is >= 1 and <= 4 && card.CanBeSpecialSummoned && !card.RequiresSpecialSummon;

    public override IEnumerable<EffectStep> OnFlip(EffectContext ctx)
    {
        int[] returned = [0, 0];
        foreach (var monster in ctx.Board.Monsters)
        {
            // Destroyed by the battle that flipped it, the Jar itself stays and goes to the Graveyard (esgota-cartas-2 428-445: 07C of its
            // slot, one summon per side). Otherwise it goes back too and counts: Flip Summoned (relinquished 862-926: seven 08F, four
            // summons on its side) or alive after the attack (demo duel 1797966459 #223-272).
            if (ctx.DestroyedByBattle && ctx.SelfOnField is { } self && (self.Side, self.Slot) == (monster.Side, monster.Slot)) continue;
            var back = ctx.ReturnToDeck(monster);
            yield return back;
            if (back.ToMainDeck) returned[back.Owner]++; // whatever its Level (0058C4C5)
        }
        // The turn player's side first, whoever controls the Jar.
        foreach (int side in ctx.Board.SidesInTurnOrder)
            if (returned[side] > 0) yield return ctx.ShuffleDeck(side);
        foreach (int side in ctx.Board.SidesInTurnOrder)
            if (returned[side] > 0) yield return new ExcavateUntilMonsters(side, returned[side], Summonable);
        // Monsters Set by the effect swap zones, like after Cyber Jar (the maintainer observed it for Morphing Jar).
        for (int side = 0; side < 2; side++) yield return new ShuffleFaceDownMonsters(side);
    }
}
