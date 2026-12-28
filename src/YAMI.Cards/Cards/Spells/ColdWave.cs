namespace YAMI.Cards;

// "Activate only during your Main Phase 1. Until your next Draw Phase, neither player can Set or activate Spell/Trap Cards."
// Native 00582400: Main Phase 1, and only while its owner has done nothing yet in it (bit 0x13, set by 005B8C00 after any action of
// the menu but looking into a pile; the CPU does not go through the menu, so it never loses it).
// Jam replay 1092-1099: a Normal Spell whose resolution writes records 072, 086 (twice) and 08F.
[CardId(1312)]
public sealed class ColdWave : SpellCard
{
    public override bool CanActivate(EffectContext ctx) => ctx.Board.IsMainPhase1 && !ctx.Board.ActedThisMainPhase;

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        yield return ctx.LockSpellTrapsUntilNextDrawPhase();
    }
}
