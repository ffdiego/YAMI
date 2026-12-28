namespace YAMI.Cards;

// "FLIP: Gives you control of one of your opponent's Machine-Type monsters until your next End Phase. Any monster
// which destroys this card during battle has their ATK and DEF reduced by 500 points."
// Native 0058E950: a mark of 2 turns in its owner's turn, of 1 in the opponent's, counted down at the end of every turn (0056AEA0) and
// gone at the end of the one after 0: either way the monster stays through the end of its new controller's next turn.
[CardId(1255)]
public sealed class ElectromagneticBagworm : FlipMonster
{
    public override bool FlipActivates(EffectContext ctx) => ctx.Board.MonstersOf(ctx.Opponent).Any(monster => !monster.FaceDown && monster.Card.MonsterType == Machine);

    private const int Machine = 7;

    public override IEnumerable<EffectStep> OnFlip(EffectContext ctx)
    {
        if (ctx.Board.MonstersOf(ctx.Owner).Count() >= 5) yield break; // needs a free Monster Zone
        var pick = ctx.ChooseMonster(monster => monster.Side == ctx.Opponent && monster.Card.MonsterType == Machine && !monster.FaceDown,
            monster => monster.Attack).OnActivation();
        yield return pick;
        if (pick.Chosen is { } target) yield return new TakeControlUntilEndOfTurn(target, ctx.Owner)
            { TurnsLater = ctx.Board.ActivePlayer == ctx.Owner ? 2 : 1 };
    }

    public override bool CpuWantsToFlip(EffectContext ctx) => FlipActivates(ctx);

    public override (int Attack, int Defense) StatChangeForDestroyer => (-500, -500);
}
