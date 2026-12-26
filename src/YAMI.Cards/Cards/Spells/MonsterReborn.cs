namespace YAMI.Cards;

// "Select 1 monster from either your Graveyard or your opponent's Graveyard. Special Summon the
// selected monster to your side of the field. You can select Attack or Defense position."
// Availability 00580710 (a free zone, Special Summons allowed, a candidate: 00599E30). The target
// preparation 00593530 picks from one list, the own Graveyard first and then the opponent's (00599E30
// case 0x3F0, each entry checked by 00568BD0); the primary 005886C0 summons it to the activating
// player's field through 005ADB10 (position window 0xF7). The monster keeps its owner: when it leaves
// the field it goes to its owner's Graveyard, hand or Deck.
[CardId(1008), Limited(1)]
public sealed class MonsterReborn : SpellCard
{
    public override bool CanActivate(EffectContext ctx) =>
        ctx.CanSpecialSummon && ctx.FreeMonsterZones > 0 && Candidates(ctx).Any();

    // 005B5300: nor does Joey take a monster of the opponent whose effect works for its owner's Graveyard or Deck (005AE8F0).
    public override bool CpuWantsToActivate(EffectContext ctx) =>
        Candidates(ctx).MaxBy(card => CpuRevival.Preference(ctx, card)) is { } best && CpuRevival.Worthwhile(ctx, best) &&
        (ctx.Board.GraveyardOf(ctx.Owner).Contains(best) || !ServesItsOwner(best.Id));

    // Sangan, Immortal of Thunder, Cockroach Knight, Witch of the Black Forest, Unhappy Maiden, Giant Rat, UFO Turtle, Giant Germ, Nimble
    // Momonga, Spear Cretin, Shining Angel, Mother Grizzly, Flying Kamakiri #1, Mystic Tomato, Beast of Gilfer, 0x4E9, Revival Jam.
    private static bool ServesItsOwner(ushort id) => id is 0x2F or 0x1CD or 0x1DE or 0x23D or 0x414 or 0x454 or 0x456 or 0x45A or 0x45B or 0x45C or
        0x45D or 0x45F or 0x460 or 0x463 or 0x4DA or 0x4E9 or 0x57D;

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        var pick = ctx.ChooseFromBothGraveyards(Revivable, min: 1, max: 1, card => CpuRevival.Preference(ctx, card)).OnActivation();
        yield return pick;
        foreach (var card in pick.Chosen) yield return ctx.SpecialSummonAskingPosition(card, toSide: ctx.Owner);
    }

    private static IEnumerable<CardInfo> Candidates(EffectContext ctx) =>
        ctx.Board.GraveyardOf(ctx.Owner).Concat(ctx.Board.GraveyardOf(ctx.Opponent)).Where(Revivable);

    private static bool Revivable(CardInfo card) => card.IsMonster && card.CanBeSpecialSummoned;
}
