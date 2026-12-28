namespace YAMI.Cards;

// "When 1 monster is sent to the Graveyard as a result of battle, you can return it to the field
// in the same battle position as a Special Summon."
// Either player's monster; it returns face-up to the field it was on. Native 005801C0: exactly 1 monster sent there by that battle, one
// that can come back, and its owner may Special Summon. Hypothesis: "that monster" is the latest copy of it in its owner's Graveyard
// when the Trap resolves.
[CardId(950)]
public sealed class TimeMachine : EventResponseTrap
{
    public override bool RespondsTo(EffectContext ctx, DuelEventView e) =>
        e is { Kind: DuelEventKind.MonsterSentToGraveyard, ByBattle: true, BothDestroyedInBattle: false, FieldSide: int field, Card: { } monster } &&
        ctx.CanSpecialSummon && ctx.Board.MonstersOf(field).Count() < 5 &&
        ctx.Board.GraveyardOf(e.Side).LastOrDefault(card => card.Id == monster.Id) is { CanBeSpecialSummoned: true };

    public override IEnumerable<EffectStep> OnEvent(EffectContext ctx, DuelEventView e)
    {
        if (e is not { FieldSide: int field, Card: { } monster }) yield break;
        var grave = ctx.Board.GraveyardOf(e.Side);
        for (int i = grave.Count - 1; i >= 0; i--)
            if (grave[i].Id == monster.Id)
            {
                yield return ctx.SpecialSummonTo(new ZoneCard(e.Side, CardZone.Graveyard, i, grave[i]), field, e.WasInDefense);
                yield break;
            }
    }
}
