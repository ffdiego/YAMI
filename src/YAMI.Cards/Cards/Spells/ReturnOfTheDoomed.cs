namespace YAMI.Cards;

// "Discard 1 Monster Card from your hand to the Graveyard. Return 1 of your monsters that is sent to your
// Graveyard during this turn as a result of battle to your hand at the end of this turn."
// The discard is the cost (chosen on activation). Native 00590080: resolving, it goes to the Graveyard and leaves a mark on its owner,
// and in the End Phase (005A4C00) returns one of the monsters they lost in battle that turn (their pick).
[CardId(1421)]
public sealed class ReturnOfTheDoomed : SpellCard
{
    public override bool CanActivate(EffectContext ctx) => ctx.Board.HandHas(ctx.Owner, card => card.IsMonster);

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        var pick = ctx.ChooseDiscards(card => card.IsMonster, min: 1, max: 1, card => card.Attack).OnActivation();
        yield return pick;
        foreach (var card in pick.Chosen) yield return ctx.Discard(card).OnActivation();
        yield return ctx.ActAtEndPhaseInGraveyard();
    }

    public override IEnumerable<EffectStep> OnEndPhaseInGraveyard(EffectContext ctx, ZoneCard self)
    {
        if (ctx.Board.DestroyedInBattleThisTurn[ctx.Owner] == 0) yield break;
        var pick = ctx.ChooseFromGraveyard(card => card.IsMonster, min: 1, max: 1, card => card.Attack)
            with { OnlyDestroyedInBattleThisTurn = true, Prompt = "Select a @2Monster@0 to be returned to your @2hand@0." };
        yield return pick;
        foreach (var card in pick.Chosen) yield return ctx.AddToHand(card);
    }
}
