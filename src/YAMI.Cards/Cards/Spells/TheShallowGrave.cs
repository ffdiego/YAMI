namespace YAMI.Cards;

// "Each player takes 1 Monster Card from his/her respective Graveyard and Special Summons
// them on the field in face-down Defense Position."
// Native 00581C30: both players need a free zone and a monster that can come back. Each player picks on resolution; one who no longer
// can skips.
[CardId(1159)]
public sealed class TheShallowGrave : SpellCard
{
    public override bool CanActivate(EffectContext ctx) =>
        ctx.CanSpecialSummon && CanRevive(ctx, ctx.Owner) && CanRevive(ctx, ctx.Opponent);

    // 005B5490: the monster he would bring has more than 1700 ATK and a DEF that holds against what the opponent shows and brings
    // back, or it has an effect.
    public override bool CpuWantsToActivate(EffectContext ctx)
    {
        if (Best(ctx, ctx.Owner) is not { } mine) return false;
        int shown = ctx.Board.MonstersOf(ctx.Opponent).Where(monster => !monster.FaceDown).Select(monster => Math.Max(monster.Attack, monster.Defense))
            .Append(Best(ctx, ctx.Opponent) is { } theirs ? Math.Max(theirs.Attack, theirs.Defense) : 0).Max();
        return mine.Attack > 1700 && mine.Defense >= shown || mine.IsEffectMonster;
    }

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        foreach (int side in new[] { ctx.Owner, ctx.Opponent })
        {
            if (!CanRevive(ctx, side)) continue;
            var pick = ctx.ChooseFromGraveyardOf(side, card => card.CanBeSpecialSummoned, min: 1, max: 1,
                card => card.Attack);
            yield return pick;
            foreach (var card in pick.Chosen) yield return ctx.SpecialSummon(card, faceDownDefense: true);
        }
    }

    private static bool CanRevive(EffectContext ctx, int side) =>
        ctx.FreeMonsterZonesOf(side) > 0 && ctx.Board.GraveyardOf(side).Any(card => card.CanBeSpecialSummoned);

    // 005AF600, asked for either player's Graveyard, always against the other's field.
    private static CardInfo? Best(EffectContext ctx, int side) => CanRevive(ctx, side)
        ? ctx.Board.GraveyardOf(side).Where(card => card.CanBeSpecialSummoned).MaxBy(card => CpuRevival.Preference(ctx, card)) : null;
}
