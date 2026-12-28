namespace YAMI.Cards;

// "Any damage inflicted by an opponent's monster is decreased to 0 during the turn this card is activated."
// Native 005897B0 sets the owner's flag 0x16 (00579930), with no condition of its own: it is offered wherever any Trap is. In answer to an
// attack, the attack goes on and monsters are still destroyed. Only Battle Damage is prevented (effect damage from a monster is not).
[CardId(1055)]
public sealed class Waboku : TrapCard
{
    public override bool CanActivate(EffectContext ctx) => true;
    public override bool CpuWantsToActivate(EffectContext ctx) => false; // only in answer to an attack (NativeCpuResponses)

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        yield return ctx.PreventBattleDamageThisTurn();
    }
}
