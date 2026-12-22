namespace Joey.Cards;

// "FLIP: See the 5 cards from the top of your Deck, arrange them in any order desired, and replace them on top of the Deck."
// Native primary 00584390 (no availability condition beyond 0057F610): state 0x80 does nothing for an empty Deck or a CPU
// owner; for the human it shows dlg 0xF5 ("Switch the order of your cards.") and goes to 0x7F, which opens the Deck list
// 0040C940(side, 0xB, 0xAA): 00599E30 case 0xAA lists Deck entries 0-4 (the top). State 0x7E then sends command 0x6C
// (zone 0xD) for each listed card from the last to the first (005792A0), putting them back on the Deck.
// Hypothesis: the order is the order of the picks, the first on top (how the 0xAA list collects that order is not
// decoded). The CPU keeps the order (its picks follow the list), as the native CPU skips the step.
[CardId(170)]
public sealed class BigEye : FlipMonster
{
    public override bool FlipActivates(EffectContext ctx) => ctx.Board.DeckCount(ctx.Owner) > 0;

    public override IEnumerable<EffectStep> OnFlip(EffectContext ctx)
    {
        int count = Math.Min(5, ctx.Board.DeckCount(ctx.Owner));
        if (count == 0) yield break;
        var order = ctx.ChooseFromDeck(_ => true, min: count, max: count, _ => 0) with
        {
            FromTopOfDeck = count, Prompt = "Switch the order of your cards.",
        };
        yield return order;
        if (order.Chosen.Count == count) yield return ctx.ArrangeTopOfDeck(order.Chosen);
    }
}
