namespace YAMI.Cards;

// "FLIP: Destroys all opponent's face-up "Swords of Revealing Light" on the field. If "Swords of Revealing Light" is
// destroyed, you can perform your Battle Phase twice this turn (or your next turn, if activated during opponent's turn)."
// Native primary 00585F50 (scratch/ghidra-weather-report.zip): the opponent's face-up Spell/Trap zones holding 0x15B are
// destroyed together (00576940); when any was, a player effect of type 3 is recorded (00579790, opcode 0x86) for this turn,
// the next one when it is the opponent's turn. Modeled: the second Battle Phase is entered from Main Phase 2.
[CardId(582)]
public sealed class WeatherReport : FlipMonster
{
    public override bool FlipActivates(EffectContext ctx) => Swords(ctx).Any();

    private const ushort SwordsOfRevealingLight = 347;

    public override IEnumerable<EffectStep> OnFlip(EffectContext ctx)
    {
        foreach (var card in Swords(ctx).ToList()) yield return ctx.Destroy(card);
        yield return new GrantExtraBattlePhase(ctx.Owner);
    }

    private static IEnumerable<FieldSpellTrap> Swords(EffectContext ctx) => ctx.Board.SpellTrapsOf(ctx.Opponent)
        .Where(card => !card.FaceDown && !card.IsFieldSpell && card.Card.Id == SwordsOfRevealingLight);
}
