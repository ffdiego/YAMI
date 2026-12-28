namespace YAMI.Cards;

// "Return 1 Fusion Monster Card on the field to the Fusion Deck. In addition, if all the Fusion-Material monsters
// for the returned Fusion Monster Card are in your Graveyard, you can Special Summon them all to the field in
// face-up Attack or Defense Position."
// Either player's face-up Fusion Monster may be picked. Native 005914A0: the materials are asked for (yes/no 0x59) only when the Fusion
// Monster is the activator's own card and was Fusion Summoned (00568BD0), Special Summons are allowed, the zones suffice, and the list
// 00599E30 (case 0x60A) finds one card per material in their Graveyard: a card sent there as a Fusion Material with that name, the last
// material first, or once a Fusion Substitute in place of one. Those cards come back, and only the position is asked.
[CardId(1546)]
public sealed class DeFusion : SpellCard
{
    public override bool TargetsOneMonster => true;

    private static bool IsFusion(FieldMonster monster) => monster.Card.Kind == MonsterKind.Fusion && !monster.FaceDown;

    public override bool CanActivate(EffectContext ctx) =>
        ctx.Board.MonstersOf(ctx.Owner).Concat(ctx.Board.MonstersOf(ctx.Opponent)).Any(IsFusion);

    // The CPU undoes the opposing Fusion Monster that is strongest.
    public override bool CpuWantsToActivate(EffectContext ctx) => ctx.Board.MonstersOf(ctx.Opponent).Any(IsFusion);

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        var target = ctx.ChooseMonster(IsFusion, monster => monster.Side == ctx.Opponent ? monster.Attack : -monster.Attack).OnActivation();
        yield return target;
        if (target.Chosen is not { } fusion) yield break;
        int needed = fusion.Card.FusionMaterials.Count;
        yield return ctx.ReturnToDeck(fusion);

        var materials = Materials(ctx, fusion.Card.FusionMaterials);
        int free = ctx.FreeMonsterZones + (fusion.Side == ctx.Owner ? 1 : 0);
        if (needed == 0 || fusion.Owner != ctx.Owner || !fusion.CanBeRevived || free < needed || !ctx.CanSpecialSummon ||
            materials.Count != needed) yield break;

        var ask = ctx.Confirm() with { Question = "Do you wish to @3Special Summon@0 a @2Fusion material monster@0 to the @2Field@0?" };
        yield return ask;
        if (!ask.Accepted) yield break;
        var graveyard = ctx.Board.GraveyardOf(ctx.Owner);
        for (int i = 0; i < materials.Count; i++)
        {
            int index = materials[i] - materials.Take(i).Count(earlier => earlier < materials[i]); // those already out of the pile
            yield return ctx.SpecialSummonAskingPosition(new ZoneCard(ctx.Owner, CardZone.Graveyard, index, graveyard[materials[i]]), toSide: ctx.Owner);
        }
    }

    // The places in the owner's Graveyard of the cards that come back, in the order they do.
    private static List<int> Materials(EffectContext ctx, IReadOnlyList<ushort> recipe)
    {
        var graveyard = ctx.Board.GraveyardOf(ctx.Owner);
        var offered = Enumerable.Range(0, graveyard.Count).Where(index => graveyard[index].CanBeSpecialSummoned &&
            ctx.Board.SentAsFusionMaterial(ctx.Owner, index)).ToList();
        var found = new List<int>();
        bool substituted = false;
        foreach (ushort id in recipe.Reverse())
        {
            int at = offered.FindIndex(index => Matches(graveyard[index], id) && !found.Contains(index));
            if (at < 0 && !substituted)
            {
                at = offered.FindIndex(index => CardRegistry.For(graveyard[index].Id) is MonsterCard { FusionSubstitute: true } && !found.Contains(index));
                substituted = at >= 0;
            }
            if (at >= 0) found.Add(offered[at]);
        }
        return found;
    }

    // The alternate-art copy (+2000) is the same card.
    private static bool Matches(CardInfo card, ushort id) => card.IsMonster && (card.Id == id || card.Id == id + 2000);
}
