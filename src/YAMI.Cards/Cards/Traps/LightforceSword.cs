namespace YAMI.Cards;

// "Select 1 card at random from your opponent's hand. Keep it face-down and place it outside of the field.
// During your opponent's 4th turn, the card is returned to his/her hand in the Standby Phase."
// Usable whenever the opponent has a card in the hand (00581000): Joey does it after the opponent's draw (exodia replay: 0x91 type 7), or
// at the end of his own turn when Jinzo kept him from it until then (demo duel 1797947033 #603-613). The card comes back in the Standby
// Phase of the 4th turn of the opponent counted from the activation turn (record 308).
[CardId(964)]
public sealed class LightforceSword : TrapCard
{
    public override bool CanActivate(EffectContext ctx) => ctx.Board.HandCount(ctx.Opponent) > 0;

    // Not in his Main Phase: it is on his list of answers only.
    public override bool CpuWantsToActivate(EffectContext ctx) => ctx.Board.ActivePlayer == ctx.Opponent;

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx) => [ctx.SetAsideRandomFromHand(ctx.Opponent, 4)];
}
