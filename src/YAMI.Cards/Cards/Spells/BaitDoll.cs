namespace YAMI.Cards;

// "Force the activation of 1 face-down Trap Card. If the timing of the activation of the Trap Card is incorrect, negate the
// effect and destroy it. If it is not a Trap Card, it is returned to its original position."
// Native primary 005912F0: the chosen card is turned face-up and shown; a Trap (class 0x15) whose own availability passes
// now (0057ED20 → 0057E650) is activated for its controller (005BA860), any other Trap is destroyed (00577880), and a
// card that is not a Trap is turned back (00574F40). The candidates (0057C310) are the Set cards of both sides but itself. "Could be activated now" is the engine's test for a Trap that
// chains freely (not an attack or event response).
[CardId(1545)]
public sealed class BaitDoll : SpellCard
{
    // Perdi-por-cartas 42-62: after the effect the card goes back to its owner's Deck and the Deck is shuffled (record 060 with a seed).
    public override bool ShufflesIntoDeckAfterResolving => true;

    public override bool CanActivate(EffectContext ctx) => ctx.Board.SpellTraps.Any(card => Aimable(ctx, card));

    public override bool CpuWantsToActivate(EffectContext ctx) =>
        ctx.Board.SpellTraps.Any(card => card.Side == ctx.Opponent && Aimable(ctx, card));

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        var target = ctx.ChooseSpellTrap(card => Aimable(ctx, card), card => card.Side == ctx.Opponent ? 1 : -1).OnActivation();
        yield return target;
        if (target.Chosen is not { } chosen) yield break;
        // Perdi-por-cartas: the chosen card is turned face-up and shown (0x80, 0x75, 0xF1 15); a Trap is destroyed (0x79),
        // anything else is turned back (0x80).
        yield return ctx.RevealSetCard(chosen, turnBack: !chosen.Card.IsTrap);
        if (!chosen.Card.IsTrap) yield break;
        var force = new ForceTrapActivation(chosen);
        yield return force;
        if (!force.Activated) yield return ctx.Destroy(chosen);
    }

    private static bool Aimable(EffectContext ctx, FieldSpellTrap card) => card.FaceDown && !card.IsFieldSpell &&
        !(ctx.SelfSpellTrap is { } self && self.Side == card.Side && self.Slot == card.Slot);
}
