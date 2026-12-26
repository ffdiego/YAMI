namespace YAMI.Cards;

/// <summary>What Joey brings back from a Graveyard and when it is worth it (005AF600, 005B5300, 005B53E0). Evidence:
/// RE/docs/research/ai-battle-and-summon-2026-12-22.md.</summary>
internal static class CpuRevival
{
    /// <summary>The monsters that stand up to the opponent's field first, by the higher of ATK and DEF; without one, by ATK.</summary>
    public static int Preference(EffectContext ctx, CardInfo card)
    {
        var enemies = ctx.Board.MonstersOf(ctx.Opponent).ToArray();
        int attack = enemies.Select(monster => monster.Attack).Append(0).Max(), defense = enemies.Select(monster => monster.Defense).Append(0).Max();
        bool standsUp = attack <= card.Attack || defense < card.Attack || attack <= card.Defense;
        return standsUp ? 100_000 + Math.Max(card.Attack, card.Defense) : card.Attack;
    }

    /// <summary>A strong monster that beats what the opponent shows, or one with an effect other than FLIP.</summary>
    /// <param name="orEqual">Matching it is enough.</param>
    public static bool Worthwhile(EffectContext ctx, CardInfo card, bool orEqual = false)
    {
        int shown = ctx.Board.MonstersOf(ctx.Opponent).Where(monster => !monster.FaceDown).Select(monster => Math.Max(monster.Attack, monster.Defense)).Append(0).Max();
        return card.Attack > 1700 && (card.Attack > shown || orEqual && card.Attack == shown) || card.IsEffectMonster && !card.HasFlipEffect;
    }
}
