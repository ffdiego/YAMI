namespace YAMI.Cards;

// "During your opponent's Standby Phase, you can randomly select 1 card in your opponent's hand and look at it at the cost of
// 500 Life Points." A Continuous Spell: played without effect, it acts while face-up.
// Native availability 00581CD0: from the hand always; face-up on the field (state 0x1000) only in a Standby Phase
// (0xA577FA & 0xE == 2) of the opponent's turn, with more than 500 Life Points (cmp 0x1F4; ja) and a card in the opponent's
// hand. Primary 0058C2E0: a random index 005BDDB0(hand count), the card read by 00570230(opponent, 0xB, index), then 0x21,
// 0x08 on that hand card and 0x1F. Hypothesis, not observed: the offer is a question to the owner when the opponent's
// Standby Phase effects run (no capture shows how the original opens that window), and the 500 is paid before the look.
[CardId(1161)]
public sealed class Inspection : SpellCard
{
    public override IEnumerable<EffectStep> OnStandbyPhase(EffectContext ctx)
    {
        if (ctx.Board.ActivePlayer != ctx.Opponent || ctx.Board.LifePoints[ctx.Owner] <= 500 ||
            ctx.Board.HandCount(ctx.Opponent) == 0) yield break;
        // Choice, not native: the CPU gains nothing from the look, so it keeps its Life Points.
        var ask = ctx.Confirm() with { CpuAccepts = false };
        yield return ask;
        if (!ask.Accepted) yield break;
        yield return ctx.LoseLifePoints(500);
        yield return ctx.LookAtRandomHandCard(ctx.Opponent);
    }
}
