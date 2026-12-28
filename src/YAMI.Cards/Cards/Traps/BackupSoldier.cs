namespace YAMI.Cards;

// "You can activate this card when there are 5 or more Monster Cards in your Graveyard.
// Take up to 3 Monster Cards (except monsters with effects) with an ATK of 1500 points or
// less from your Graveyard and add them to your hand."
// The list 00599E30 leaves out the monsters 00567990 says have an effect; a Fusion or Ritual Monster without one is offered.
[CardId(1147)]
public sealed class BackupSoldier : TrapCard
{
    public override bool CanActivate(EffectContext ctx) =>
        ctx.Board.GraveyardOf(ctx.Owner).Count(card => card.IsMonster) >= 5 &&
        ctx.Board.GraveyardOf(ctx.Owner).Any(Eligible);

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        var pick = ctx.ChooseFromGraveyard(Eligible, min: 1, max: 3, card => card.Attack);
        yield return pick;
        // From the last pick to the first, then one shuffle (demo duel 1797924740 #223-237).
        foreach (var card in pick.Chosen.Reverse()) yield return ctx.AddToHand(card, shufflesHand: ReferenceEquals(card, pick.Chosen[0]));
    }

    private static bool Eligible(CardInfo card) => card.IsMonster && !card.HasMonsterEffect && card.Attack <= 1500;
}
