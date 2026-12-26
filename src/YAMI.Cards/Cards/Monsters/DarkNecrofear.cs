namespace YAMI.Cards;

// "... When this card is destroyed in battle or by your opponent's card effect, it is treated as an Equip Spell Card at
// the end of the turn. Equip 1 of your opponent's monsters with this card. As long as it is equipped with this card,
// you control the equipped monster." (Its Special Summon by banishing 3 Fiends is GraveyardBanishSummonRules.)
// Native: a destruction by battle (00576F40) or by an effect of the opponent's side (00577CF0), with its effects not
// negated (0056B440), shows the card (005783C0) and registers an end-of-turn record (00579790, type 0xB). At the end of
// the turn 005A4E00 runs, for a card still in the Graveyard, the primary 005906B0: with the card in its owner's
// Graveyard (00568AD0) and a free Spell & Trap Zone (0056A400), a face-up monster of the opponent is equipped with it
// (00576110 from the Graveyard, 00574990 link). Control follows the link, as for Snatch Steal: when this card leaves
// the field the monster goes back. The CPU takes the strongest monster (heuristic).
[CardId(1514)]
public sealed class DarkNecrofear : EffectMonster
{
    public override IEnumerable<EffectStep> OnSentToGraveyard(EffectContext ctx)
    {
        if (ctx.Destroyed && (ctx.DestroyedByBattle || ctx.EffectOfSide is int side && side != ctx.Owner))
            yield return ctx.ActAtEndPhaseInGraveyard();
    }

    public override IEnumerable<EffectStep> OnEndPhaseInGraveyard(EffectContext ctx, ZoneCard self)
    {
        if (ctx.FreeSpellTrapZonesOf(ctx.Owner) == 0) yield break;
        var target = ctx.ChooseMonster(monster => monster.Side == ctx.Opponent && !monster.FaceDown, monster => monster.Attack);
        yield return target;
        if (target.Chosen is not { } chosen) yield break;
        yield return ctx.EquipFromGraveyard(self, chosen);
        yield return ctx.GiveControl(chosen, ctx.Owner);
    }

    public override IEnumerable<EffectStep> OnLeftField(EffectContext ctx)
    {
        if (ctx.LinkedMonster is { } monster && monster.Side == ctx.Owner) yield return ctx.GiveControl(monster, ctx.Opponent);
    }
}
