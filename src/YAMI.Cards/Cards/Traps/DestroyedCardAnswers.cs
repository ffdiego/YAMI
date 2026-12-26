namespace YAMI.Cards;

// Gust: "You can activate this card when 1 or more of your Spell Cards are destroyed and sent from the field to the
// Graveyard by a card effect your opponent controls. Destroy 1 Spell or Trap Card on the field."
// Driving Snow: the same for "your Trap Cards".
// Native availability 00581790 (shared with Major Riot): a card-moved event (0x1C, 00576B30) whose card left a Spell &
// Trap or Field Zone of the activator (zone bits >= 5, side bit 8) for the Graveyard (destination 0xE, not banished
// afterwards: bit 22 clear) by an effect of the opponent (bit 17); Gust wants a card that is not a Trap (class 21),
// Driving Snow a Trap. The window line is dlg 0x10B. Primary 00585C80 destroys the Spell/Trap picked on activation
// (candidates 0057B530: an occupied Spell & Trap or Field Zone); this card is not offered as its own target.
public abstract class DestroyedCardAnswer : EventResponseTrap
{
    protected abstract bool Answers(CardInfo destroyed);

    public override bool RespondsTo(EffectContext ctx, DuelEventView e) =>
        e is { Kind: DuelEventKind.CardSentToGraveyard, FieldSide: int field, Card: { } card } && field == ctx.Owner &&
        e.EffectOfSide == ctx.Opponent && Answers(card) && ctx.Board.SpellTraps.Any(target => Other(ctx, target));

    // Choice, not native: the CPU answers when the opponent has a Spell/Trap to destroy.
    public override bool CpuWantsToActivate(EffectContext ctx) =>
        ctx.Board.SpellTraps.Any(card => Other(ctx, card) && card.Side == ctx.Opponent);

    public override IEnumerable<EffectStep> OnEvent(EffectContext ctx, DuelEventView e)
    {
        var target = ctx.ChooseSpellTrap(card => Other(ctx, card),
            card => card.Side == ctx.Opponent ? card.FaceDown ? 2 : 1 : -1).OnActivation();
        yield return target;
        if (target.Chosen is { } chosen) yield return ctx.Destroy(chosen);
    }

    private static bool Other(EffectContext ctx, FieldSpellTrap card) =>
        ctx.SelfSpellTrap is not { } self || (card.Side, card.Slot, card.IsFieldSpell) != (self.Side, self.Slot, false);
}

[CardId(1134)]
public sealed class Gust : DestroyedCardAnswer
{
    protected override bool Answers(CardInfo destroyed) => !destroyed.IsTrap;
}

[CardId(1135)]
public sealed class DrivingSnow : DestroyedCardAnswer
{
    protected override bool Answers(CardInfo destroyed) => destroyed.IsTrap;
}
