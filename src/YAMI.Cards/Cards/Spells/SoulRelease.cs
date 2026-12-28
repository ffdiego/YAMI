namespace YAMI.Cards;

// "Select up to 5 cards from either you or your opponent's Graveyard and remove them from the current Duel."
// The opponent's Graveyard is offered first, then the rest of the 5 from your own (optional).
// Under Spirit Elimination (RE/docs/evidence/c-spirit-elimination-consumers.txt): availability 00580D60 needs a
// monster on the owner's field; prep 00594F00 shows dlg 0x50 and the owner clicks up to 5 of its own monsters (a right
// click ends after the first); the primary 00588830 removes them from play (00577950). The native CPU has no pick of
// its own there, so the CPU does not use it then.
[CardId(1024)]
public sealed class SoulRelease : SpellCard
{
    private const int Limit = 5;

    public override bool CanActivate(EffectContext ctx) =>
        ctx.Board.CanBanishFromGraveyards(ctx.Owner) && (ctx.Board.BanishesFromFieldInstead(ctx.Owner)
            ? ctx.Board.MonstersOf(ctx.Owner).Any()
            : ctx.Board.GraveyardOf(ctx.Owner).Count + ctx.Board.GraveyardOf(ctx.Opponent).Count > 0);

    // The CPU clears the opponent's monsters from the Graveyard.
    public override bool CpuWantsToActivate(EffectContext ctx) => !ctx.Board.BanishesFromFieldInstead(ctx.Owner) &&
        ctx.Board.GraveyardOf(ctx.Opponent).Count(card => card.IsMonster) >= 2;

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        if (ctx.Board.BanishesFromFieldInstead(ctx.Owner))
        {
            foreach (var step in FieldSubstitutes.Remove(ctx, Limit, minimum: 1)) yield return step;
            yield break;
        }
        var taken = new List<ZoneCard>();
        if (ctx.Board.GraveyardOf(ctx.Opponent).Count > 0)
        {
            var theirs = new ChooseFromZone(ctx.Owner, ctx.Opponent, CardZone.Graveyard, _ => true, 1, Limit,
                card => card.IsMonster ? card.Attack : -1) { ExcludeSource = true };
            yield return theirs.OnActivation();
            taken.AddRange(theirs.Chosen);
        }
        if (taken.Count < Limit && ctx.Board.GraveyardOf(ctx.Owner).Count > 0)
        {
            // Optional: the CPU keeps its own Graveyard.
            var mine = ctx.ChooseFromGraveyard(_ => true, 0, Limit - taken.Count, _ => -1) with { ExcludeSource = true };
            yield return mine.OnActivation();
            taken.AddRange(mine.Chosen);
        }
        // 00588830: the last picked first, so that each leaves from the top of its Graveyard.
        foreach (var card in taken.AsEnumerable().Reverse()) yield return ctx.Banish(card);
    }
}
