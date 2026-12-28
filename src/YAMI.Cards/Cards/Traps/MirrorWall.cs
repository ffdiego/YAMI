namespace YAMI.Cards;

// "Decrease the ATK of all your opponent's attacking monsters by half. You must pay 2000 Life Points
// during each of your Standby Phases. If you cannot, this card is destroyed."
// Native 0058D860: while face-up, each opponent monster that declares an attack is linked to it once;
// 0056DD30 halves ATK once per link, after every other change, and the link lasts while Mirror Wall
// stays on the field (not only during that battle). It has no condition of its own, so it is offered
// wherever any Trap is. Hypothesis: activated in answer to an attack, it also links that attacker. The Standby payment follows Messenger of Peace: paid when possible.
[CardId(1099)]
public sealed class MirrorWall : TrapCard
{
    public override bool HalvesOpponentAttackers => true;

    public override bool CanActivate(EffectContext ctx) => true;
    public override bool CpuWantsToActivate(EffectContext ctx) => false; // only in answer to an attack (NativeCpuResponses)

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        if (ctx.Board.Attack is { Attacker: var attacker } && attacker.Side == ctx.Opponent) yield return ctx.HalveAttack(attacker);
    }

    public override IEnumerable<EffectStep> OnStandbyPhase(EffectContext ctx)
    {
        if (ctx.Board.ActivePlayer != ctx.Owner || ctx.SelfSpellTrap is not { } self) yield break;
        yield return ctx.Board.LifePoints[ctx.Owner] > 2000 ? ctx.LoseLifePoints(2000) : ctx.Destroy(self);
    }
}
