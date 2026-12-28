namespace YAMI.Cards;

// "You can activate this card when your opponent designates 1 monster on your side of the field as the
// target of a Spell, Trap, or battle attack. Change the target to a different monster on your side of the
// field."
// Native 00582590: a chain link of the opponent, no monster's, on the single-target list 00567C90 that targets a monster of this
// side while that card could target another one of this side (00582520); or an attack of the opponent on a monster of this side.
// Primary 0058F140: the first goes through Fairy's Hand Mirror's (00589C00), the second through the attack's new target.
[CardId(1317)]
public sealed class Shift : TrapCard, IAttackResponse
{
    public override bool CanActivate(EffectContext ctx) => Linked(ctx).Any();

    public bool RespondsToAttack(EffectContext ctx, AttackView attack) =>
        attack.Attacker.Side == ctx.Opponent && attack.Target is { } target && Others(ctx, target).Any();

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        if (ctx.PreviousLink is not { } link) yield break;
        var others = Linked(ctx).ToList();
        var pick = new ChooseMonster(ctx.Owner, monster => others.Any(other => other.Side == monster.Side && other.Slot == monster.Slot),
            monster => 5 - monster.Slot)
        {
            IgnoresShield = true,
            Prompt = $"Designate a monster to switch places as target for '@2{link.Card.Name}@0'.",
        }.OnActivation();
        yield return pick;
        if (pick.Chosen is { } target) yield return ctx.RedirectPreviousLink(target);
    }

    public IEnumerable<EffectStep> OnOpponentAttack(EffectContext ctx, AttackView attack)
    {
        // In a chain of the attack's window it answers the card activated last, when it can.
        if (Linked(ctx).Any())
        {
            foreach (var step in OnActivate(ctx)) yield return step;
            yield break;
        }
        if (attack.Target is not { } target) yield break;
        // The CPU shifts the blow to its sturdiest monster in Defense, else the strongest.
        var pick = ctx.ChooseMonster(monster => Others(ctx, target).Any(other => other.Slot == monster.Slot && other.Side == monster.Side),
            monster => monster.Defense) with { Prompt = ReplacementPrompt };
        yield return pick;
        if (pick.Chosen is { } to) yield return ctx.RedirectAttack(to);
    }

    // 00596910 (Shift and Dreamsprite): dlg 0x0F before the new target is picked.
    internal const string ReplacementPrompt = "As a replacement, select one of your monsters as a target for attack.";

    // The other monsters of this side the card just activated could target instead of the one it does.
    private static IEnumerable<FieldMonster> Linked(EffectContext ctx) =>
        ctx.PreviousLink is { IsMonsterEffect: false, TargetMonsters: [var target] } link && link.Side == ctx.Opponent && target.Side == ctx.Owner
            ? link.OtherTargets.Where(monster => monster.Side == ctx.Owner) : [];

    private static IEnumerable<FieldMonster> Others(EffectContext ctx, FieldMonster target) =>
        ctx.Board.MonstersOf(ctx.Owner).Where(monster => monster.Slot != target.Slot);
}
