namespace YAMI.Cards;

// "FLIP: Destroys all face-up Level 4 monsters on your opponent's side of the field."
[CardId(1338)]
public sealed class FourStarredLadybugOfDoom : FlipMonster
{
    public override bool FlipActivates(EffectContext ctx) => ctx.Board.MonstersOf(ctx.Opponent).Any(Doomed);

    private static bool Doomed(FieldMonster monster) => !monster.FaceDown && monster.Card.Level == 4;

    public override IEnumerable<EffectStep> OnFlip(EffectContext ctx) =>
        ctx.Board.MonstersOf(ctx.Opponent).Where(Doomed).Select(ctx.Destroy).ToArray();

    public override bool CpuWantsToFlip(EffectContext ctx) => FlipActivates(ctx);
}
