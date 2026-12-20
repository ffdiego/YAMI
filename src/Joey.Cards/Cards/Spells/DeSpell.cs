namespace Joey.Cards;

// "Destroys 1 Spell Card on the field. If this card's target is face-down, flip it face-up. If the card is a Spell Card, it is
// destroyed. If not, it is returned to its face-down position. The flipped card is not activated."
// Native P067, shared with Armed Ninja: candidates 0057A6E0 take an occupied Spell & Trap or Field Zone of either side holding a
// face-down card or a face-up card that is not a Trap (class 21), never De-Spell itself; the target is picked on activation
// (00597570). Primary 005859E0: a face-up target is destroyed (00577880); a face-down one is turned face-up (00575160), shown
// (00578430, 0xF1 15), then destroyed unless it is a Trap, which is turned face-down again.
[CardId(1009)]
public sealed class DeSpell : SpellCard
{
    public override bool CanActivate(EffectContext ctx) => ctx.Board.SpellTraps.Any(card => Eligible(ctx, card));

    // Choice, not native: the CPU aims at the opponent's cards only.
    public override bool CpuWantsToActivate(EffectContext ctx) =>
        ctx.Board.SpellTraps.Any(card => Eligible(ctx, card) && card.Side == ctx.Opponent);

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        var target = ctx.ChooseSpellTrap(card => Eligible(ctx, card),
            card => card.Side == ctx.Opponent ? card.FaceDown ? 1 : 2 : -1).OnActivation();
        yield return target;
        if (target.Chosen is not { } chosen) yield break;
        if (chosen.FaceDown) yield return ctx.RevealSetCard(chosen, turnBack: chosen.Card.IsTrap);
        if (!chosen.Card.IsTrap) yield return ctx.Destroy(chosen);
    }

    private static bool Eligible(EffectContext ctx, FieldSpellTrap card) =>
        (card.FaceDown || !card.Card.IsTrap) &&
        (ctx.SelfSpellTrap is not { } self || (card.Side, card.Slot, card.IsFieldSpell) != (self.Side, self.Slot, false));
}
