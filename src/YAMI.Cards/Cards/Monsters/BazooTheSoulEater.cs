namespace YAMI.Cards;

// "You can remove up to 3 cards in your Graveyard from play to increase the ATK of this monster by 300 points for
// each card removed from play until the end of your opponent's next turn. This effect can only be used once during
// your turn."
// The removed cards are the cost, chosen on activation; only monsters are listed (00599E30, case 0x5E9). The CPU removes as many as it can.
// Under Spirit Elimination (RE/docs/evidence/c-spirit-elimination-consumers.txt): availability 00582FA0 needs more
// than one monster on the owner's field (00569D50 > 1); prep 0057DE30 shows dlg 0x50 and the owner clicks up to 3 of
// its own monsters, each removed from play at once (00577950); a right click ends after the first. The CPU path has no
// pick of its own there, so the CPU does not use it then.
[CardId(1513)]
public sealed class BazooTheSoulEater : EffectMonster
{
    private const int Limit = 3;

    public override bool OncePerTurn => true;

    public override bool CanActivate(EffectContext ctx) => ctx.SelfOnField is not null &&
        ctx.Board.CanBanishFromGraveyards(ctx.Owner) && (ctx.Board.BanishesFromFieldInstead(ctx.Owner)
            ? ctx.Board.MonstersOf(ctx.Owner).Count() > 1
            : ctx.Board.GraveyardOf(ctx.Owner).Any(card => card.IsMonster));

    public override bool CpuWantsToActivate(EffectContext ctx) => !ctx.Board.BanishesFromFieldInstead(ctx.Owner);

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        int removed;
        if (ctx.Board.BanishesFromFieldInstead(ctx.Owner))
        {
            // ctx.Board is the field at activation: the removed slots are tracked here.
            var gone = new List<int>();
            int selfSlot = ctx.SelfOnField?.Slot ?? -1;
            while (gone.Count < Limit)
            {
                removed = gone.Count;
                var pick = ctx.ChooseMonster(monster => monster.Side == ctx.Owner && monster.Slot != selfSlot &&
                        !gone.Contains(monster.Slot),
                    monster => -monster.Attack) with
                    { Optional = removed > 0, IgnoresShield = true, Prompt = removed == 0 ? SpiritEliminationText.SelectOwnMonster : ChooseMonster.SilentPick };
                yield return pick.OnActivation();
                if (pick.Chosen is not { } substitute) break;
                yield return ctx.Banish(substitute).OnActivation();
                gone.Add(substitute.Slot);
            }
            removed = gone.Count;
        }
        else
        {
            var pick = ctx.ChooseFromGraveyard(card => card.IsMonster, min: 1, max: Limit, _ => 1).OnActivation();
            yield return pick;
            foreach (var card in pick.Chosen) yield return ctx.Banish(card).OnActivation();
            removed = pick.Chosen.Count;
        }
        if (ctx.SelfOnField is { } self && removed > 0)
            yield return ctx.ChangeStatsThroughNextTurn(self, 300 * removed);
    }
}
