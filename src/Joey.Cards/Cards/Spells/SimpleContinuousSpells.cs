namespace Joey.Cards;

// "This card is activated by paying 1000 of your Life Points." Toons are summoned only while it is
// face-up (ToonMonster); when it leaves the field the face-up Toons of both players are destroyed.
[CardId(954)]
public sealed class ToonWorld : SpellCard
{
    public override bool CanActivate(EffectContext ctx) => ctx.Board.LifePoints[ctx.Owner] > 1000;

    // The CPU plays it only to summon a Toon it holds (its hand is not in card code, so never).
    public override bool CpuWantsToActivate(EffectContext ctx) => false;

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        yield return ctx.LoseLifePoints(1000).OnActivation();
    }

    public override IEnumerable<EffectStep> OnLeftField(EffectContext ctx)
    {
        foreach (int side in new[] { ctx.Owner, ctx.Opponent })
            foreach (var toon in ctx.Board.MonstersOf(side).Where(ToonMonster.IsToon).ToArray())
                yield return ctx.Destroy(toon);
    }
}

// "Both players can only attack with 1 monster during each Battle Phase."
[CardId(1538)]
public sealed class TheDarkDoor : SpellCard
{
    public override IReadOnlyList<FieldRuleEffect> FieldRules { get; } = [new(FieldRule.OneAttackerPerBattle)];
}

// "There is no limit to the number of cards in the hands of both players."
[CardId(1427)]
public sealed class InfiniteCards : SpellCard
{
    public override IReadOnlyList<FieldRuleEffect> FieldRules { get; } = [new(FieldRule.NoHandLimit)];
}

// "Destroys all Field Spell Cards on the field. In addition, both players take 500 points of
// Direct Damage during each of their respective Standby Phases."
[CardId(1311)]
public sealed class BurningLand : SpellCard
{
    public override bool CanActivate(EffectContext ctx) => true;

    // The CPU plays it to remove the opponent's Field Spell when it has more Life Points.
    public override bool CpuWantsToActivate(EffectContext ctx) =>
        ctx.Board.SpellTrapsOf(ctx.Opponent).Any(card => card.IsFieldSpell) &&
        ctx.Board.LifePoints[ctx.Owner] > ctx.Board.LifePoints[ctx.Opponent];

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        foreach (var field in ctx.Board.SpellTraps.Where(card => card.IsFieldSpell).ToArray())
            yield return ctx.Destroy(field);
    }

    public override IEnumerable<EffectStep> OnStandbyPhase(EffectContext ctx)
    {
        yield return ctx.Damage(ctx.Board.ActivePlayer, 500);
    }
}
