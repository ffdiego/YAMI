namespace YAMI.Cards;

// "FLIP: Select 1 <Spell/Trap> Card from your Graveyard and return it to your hand."
public abstract class GraveyardRecoverer(Func<CardInfo, bool> filter) : FlipMonster
{
    public override IEnumerable<EffectStep> OnFlip(EffectContext ctx)
    {
        var pick = ctx.ChooseFromGraveyard(filter, min: 1, max: 1, card => 1);
        yield return pick;
        foreach (var card in pick.Chosen) yield return ctx.AddToHand(card);
    }

    // 00582860 → 00599E30: no candidate in the Graveyard, no activation (perdi-por-cartas record 233: Magician of Faith
    // attacked with no Spell in its Graveyard, 0x3C then 0x7C with no 0xAD/0x72).
    public override bool FlipActivates(EffectContext ctx) => ctx.Board.GraveyardOf(ctx.Owner).Any(filter);

    public override bool CpuWantsToFlip(EffectContext ctx) => FlipActivates(ctx);
}

[CardId(427)] public sealed class MagicianOfFaith() : GraveyardRecoverer(card => card.IsSpell);
[CardId(101)] public sealed class MaskOfDarkness() : GraveyardRecoverer(card => card.IsTrap);
