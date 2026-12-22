namespace Joey.Cards;

// "Counting from your opponent's turn, none of your opponent's monsters can attack for 3 turns of his/her own.
// When this card is activated, opponent's face-down monsters at that time are turned face-up, but remain in
// Defense Position. Any effects the monsters may have are immediately activated."
[CardId(347), Limited(1)]
public sealed class SwordsOfRevealingLight : SpellCard
{
    // The CPU plays it when the opponent's strongest monster beats its own.
    public override bool CpuWantsToActivate(EffectContext ctx) =>
        Strongest(ctx, ctx.Opponent) > Strongest(ctx, ctx.Owner);

    public override bool StaysFaceUpAfterResolving => true;

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        foreach (var monster in ctx.Board.MonstersOf(ctx.Opponent).Where(monster => monster.FaceDown))
            yield return new RevealFaceUp(monster, ActivateFlip: true);
    }

    public override bool PreventsAttack(EffectContext ctx, FieldMonster attacker) => attacker.Side != ctx.Owner;

    public override IEnumerable<EffectStep> OnEndPhase(EffectContext ctx)
    {
        // Native: every End Phase of the opponent adds one turn counter (0x8B); the third also sends it away (0x79).
        if (ctx.Board.ActivePlayer != ctx.Opponent || ctx.SelfSpellTrap is not { } self) yield break;
        yield return new AddSpellTrapCounter(self);
        if (ctx.TurnsOf(ctx.Opponent) >= 3) yield return ctx.Destroy(self);
    }

    private static int Strongest(EffectContext ctx, int side) =>
        ctx.Board.MonstersOf(side).Where(monster => !monster.FaceDown).Select(monster => monster.Attack)
            .DefaultIfEmpty(0).Max();
}
