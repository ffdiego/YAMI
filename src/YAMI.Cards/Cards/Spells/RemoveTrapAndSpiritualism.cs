namespace YAMI.Cards;

// "Destroys 1 face-up Trap Card on the field."
// Native candidates 0057B270: an occupied Spell & Trap Zone of either side holding a face-up Trap (class 21); primary 005885A0.
[CardId(1004)]
public sealed class RemoveTrap : SpellCard
{
    public override bool CanActivate(EffectContext ctx) => ctx.Board.SpellTraps.Any(Eligible);

    // Choice, not native: the CPU aims at the opponent's Traps only.
    public override bool CpuWantsToActivate(EffectContext ctx) =>
        ctx.Board.SpellTraps.Any(card => Eligible(card) && card.Side == ctx.Opponent);

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        var target = ctx.ChooseSpellTrap(Eligible, card => card.Side == ctx.Opponent ? 1 : -1).OnActivation();
        yield return target;
        if (target.Chosen is { } chosen) yield return ctx.Destroy(chosen);
    }

    private static bool Eligible(FieldSpellTrap card) => !card.FaceDown && card.Card.IsTrap && !card.IsFieldSpell;
}

// "Return 1 Spell or Trap Card on your opponent's side of the field to his/her hand. This card's activation and effect cannot
// be negated by any other card."
// Native P262 (candidates 0057C250, primary 005912B0): an opposing Spell & Trap or Field Zone card goes back to its owner's hand.
// Not modeled: the protection from negation.
[CardId(1539)]
public sealed class Spiritualism : SpellCard
{
    public override bool CanActivate(EffectContext ctx) => ctx.Board.SpellTraps.Any(card => card.Side == ctx.Opponent);

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        var target = ctx.ChooseSpellTrap(card => card.Side == ctx.Opponent, card => card.FaceDown ? 2 : 1).OnActivation();
        yield return target;
        if (target.Chosen is { } chosen) yield return ctx.ReturnToHand(chosen);
    }
}
