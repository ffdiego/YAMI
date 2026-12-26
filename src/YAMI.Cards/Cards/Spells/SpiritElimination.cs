namespace YAMI.Cards;

// "When monsters in the Graveyard are removed from play, remove monsters on your side of the field from play as
// substitutes. This card remains active until the end of the turn that it is activated. The substitutes remain removed
// from play." Native (RE/docs/evidence/c-spirit-elimination-fake-trap.txt): no availability callback; the primary
// 00591890 registers 0x60F for the owner until the end of the turn (00579790 type 3). 005709D0(side, 0x60F) is read by
// the Graveyard-removal cards and the summon procedure, which then count (00569D50) and remove (00577950) the side's
// own field monsters instead (RE/docs/evidence/c-spirit-elimination-consumers.txt).
[CardId(1551)]
public sealed class SpiritElimination : SpellCard
{
    public override bool CanActivate(EffectContext ctx) => true;

    // The CPU has no use for it (no native preference decoded).
    public override bool CpuWantsToActivate(EffectContext ctx) => false;

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        yield return ctx.BanishFieldInsteadOfGraveyardThisTurn();
    }
}
