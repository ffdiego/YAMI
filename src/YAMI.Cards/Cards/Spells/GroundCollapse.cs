namespace YAMI.Cards;

// "Select 2 Monster Card Zones on the field (you cannot select a zone occupied by a Monster Card). The selected
// zones cannot be used as long as this card remains face-up on the field."
// Native 005826B0: 2 free zones on the whole field. 00596D70: a human reads OK 0x9B and clicks 2 free zones of either side; the CPU
// takes the first free ones, the opponent's before its own.
[CardId(1320)]
public sealed class GroundCollapse : SpellCard
{
    public override bool StaysFaceUpAfterResolving => true;

    public override bool CanActivate(EffectContext ctx) => FreeZones(ctx, ctx.Owner) + FreeZones(ctx, ctx.Opponent) >= 2;

    public override bool CpuWantsToActivate(EffectContext ctx) => FreeZones(ctx, ctx.Opponent) >= 2 && ctx.Board.MonstersOf(ctx.Opponent).Count() < 3;

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        var first = new ChooseFreeMonsterZone(ctx.Owner) { Prompt = "Select @32@0 monster zones to render unusable." }.OnActivation();
        yield return first;
        var second = new ChooseFreeMonsterZone(ctx.Owner) { Except = first.Chosen }.OnActivation();
        yield return second;
        yield return new BlockMonsterZones([.. new[] { first.Chosen, second.Chosen }.OfType<(int Side, int Slot)>()]);
    }

    private static int FreeZones(EffectContext ctx, int side) =>
        5 - ctx.Board.MonstersOf(side).Count() - ctx.Board.BlockedMonsterZones.Count(zone => zone.Side == side);
}
