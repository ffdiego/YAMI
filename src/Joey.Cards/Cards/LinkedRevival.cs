namespace Joey.Cards;

// Revive a monster from the own Graveyard in face-up Attack Position and stay linked to it. Native
// availability 005816E0 (a free zone, Special Summons allowed, a monster in the Graveyard: 00599E30);
// the shared primary 0058A4A0 summons through 005ADA20 (fixed position), then links the card:
// 005747E0 for Call of the Haunted, the equipment 00574990 for Premature Burial. The link destroys
// the card when the monster is destroyed; Premature Burial, an Equip Card, also when it leaves in any other way.
internal static class LinkedRevival
{
    public static bool CanActivate(EffectContext ctx) =>
        ctx.CanSpecialSummon && ctx.FreeMonsterZones > 0 && ctx.Board.GraveyardOf(ctx.Owner).Any(Revivable);

    // 005B55A0, Call Of The Haunted: a monster that at least matches what the opponent shows, or one with an effect other than FLIP.
    public static bool CpuWants(EffectContext ctx) =>
        ctx.Board.GraveyardOf(ctx.Owner).Where(Revivable).MaxBy(card => card.Attack) is { } best && CpuRevival.Worthwhile(ctx, best, orEqual: true);

    public static IEnumerable<EffectStep> Revive(EffectContext ctx)
    {
        var pick = ctx.ChooseFromGraveyard(Revivable, min: 1, max: 1, card => card.Attack);
        yield return pick;
        foreach (var card in pick.Chosen)
        {
            var summon = new SpecialSummon(card);
            yield return summon;
            if (summon.Summoned is { } monster) yield return ctx.EquipSelfTo(monster);
        }
    }

    public static bool Revivable(CardInfo card) => card.IsMonster && card.CanBeSpecialSummoned;
}

// "Pay 800 Life Points. Select 1 Monster Card from your Graveyard, Special Summon it on the field in
// face-up Attack Position, and equip it with this card. When this card is destroyed, the monster is
// also destroyed." Availability 00581C90 also needs more than 800 Life Points; the preparation
// 0057C5C0 pays them on activation.
[CardId(1160), Limited(1)]
public sealed class PrematureBurial : SpellCard
{
    public override bool CanActivate(EffectContext ctx) => ctx.Board.LifePoints[ctx.Owner] > 800 && LinkedRevival.CanActivate(ctx);

    // 005B53E0. The monster is the one with the most ATK (005AF600, case 0x488).
    public override bool CpuWantsToActivate(EffectContext ctx) =>
        ctx.Board.GraveyardOf(ctx.Owner).Where(LinkedRevival.Revivable).MaxBy(card => card.Attack) is { } best && CpuRevival.Worthwhile(ctx, best);

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        yield return ctx.LoseLifePoints(800).OnActivation();
        foreach (var step in LinkedRevival.Revive(ctx)) yield return step;
    }

    public override IEnumerable<EffectStep> OnLeftField(EffectContext ctx)
    {
        if (ctx.Destroyed && ctx.LinkedMonster is { } monster) yield return ctx.Destroy(monster);
    }
}

// "Select 1 monster from your Graveyard and Special Summon it in face-up Attack Position. When this
// card is destroyed or removed from the field, the summoned monster is destroyed. If the summoned
// monster is destroyed, this card is also destroyed."
[CardId(1095), Limited(1)]
public sealed class CallOfTheHaunted : TrapCard
{
    // Its monster was Tributed and the card stayed (demo duel 1797924445 #236, still there at #445).
    public override bool OutlivesUndestroyedMonster => true;

    public override bool CanActivate(EffectContext ctx) => LinkedRevival.CanActivate(ctx);

    public override bool CpuWantsToActivate(EffectContext ctx) => LinkedRevival.CpuWants(ctx);

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx) => LinkedRevival.Revive(ctx);

    public override IEnumerable<EffectStep> OnLeftField(EffectContext ctx)
    {
        if (ctx.LinkedMonster is { } monster) yield return ctx.Destroy(monster);
    }
}
