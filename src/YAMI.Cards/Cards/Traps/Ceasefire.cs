namespace YAMI.Cards;

// "Flip all face-down Monster Cards on the field face-up (Flip Effects are not activated).
// Inflict 500 points of Direct Damage to your opponent's Life Points for each Effect
// Monster Card on the field."
// Native 00581B80: a face-down monster in Defense Position or a face-up one with an effect. 0058BF40 turns the opponent's monsters first.
[CardId(1150), Limited(1)]
public sealed class Ceasefire : TrapCard
{
    public override bool CanActivate(EffectContext ctx) =>
        ctx.Board.Monsters.Any(monster => monster.FaceDown ? monster.InDefensePosition : monster.Card.HasMonsterEffect);

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        foreach (var monster in ctx.Board.MonstersOf(ctx.Opponent).Concat(ctx.Board.MonstersOf(ctx.Owner)).Where(monster => monster.FaceDown).ToList())
            yield return ctx.RevealFaceUp(monster);
        int effectMonsters = ctx.Board.Monsters.Count(monster => monster.Card.HasMonsterEffect);
        if (effectMonsters > 0) yield return ctx.Damage(ctx.Opponent, 500 * effectMonsters);
    }
}
