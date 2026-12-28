namespace YAMI.Cards;

// The shared native routine 00589494 (primary 00589480) of The Stern Mystic and Seal of the Ancients: for the opponent's
// side, then the controller's, each occupied face-down zone (monsters 0-4, Spells/Traps, Field) is turned face-up without
// activating it (00575160 arg 1) with a 0xF-update wait (opcode 0xF1) after each; then a 0x3C wait; then the revealed cards
// are turned face-down again, the controller's side first, from the last zone to the first.
public static class RevealAllFaceDown
{
    private const int WaitPerCard = 0xF, WaitAfterAll = 0x3C;

    public static IEnumerable<EffectStep> Run(EffectContext ctx, bool includeOwnSide)
    {
        var sides = includeOwnSide ? new[] { ctx.Opponent, ctx.Owner } : [ctx.Opponent];
        var monsters = new List<FieldMonster>();
        var spells = new List<FieldSpellTrap>();
        foreach (int side in sides)
        {
            foreach (var monster in ctx.Board.MonstersOf(side).Where(m => m.FaceDown).OrderBy(m => m.Slot))
            {
                yield return ctx.RevealFaceUp(monster);
                yield return new Pause(side, WaitPerCard);
                monsters.Add(monster with { FaceDown = false });
            }
            foreach (var card in ctx.Board.SpellTrapsOf(side).Where(c => c.FaceDown)
                .OrderBy(c => c.IsFieldSpell ? 5 : c.Slot))
            {
                yield return new TurnSpellTrap(card, FaceDown: false);
                yield return new Pause(side, WaitPerCard);
                spells.Add(card with { FaceDown = false });
            }
        }
        if (monsters.Count + spells.Count == 0) yield break;
        yield return new Pause(ctx.Owner, WaitAfterAll);
        foreach (int side in sides.Reverse())
        {
            foreach (var card in spells.Where(c => c.Side == side).OrderByDescending(c => c.IsFieldSpell ? 5 : c.Slot))
                yield return new TurnSpellTrap(card, FaceDown: true);
            foreach (var monster in monsters.Where(m => m.Side == side).OrderByDescending(m => m.Slot))
                yield return ctx.TurnFaceDown(monster);
        }
    }
}

// "FLIP: All face-down cards on the field are turned face-up, and then returned to their original positions. No card
// effects are activated when cards are turned face-up."
[CardId(1048)]
public sealed class TheSternMystic : FlipMonster
{
    public override IEnumerable<EffectStep> OnFlip(EffectContext ctx) => RevealAllFaceDown.Run(ctx, includeOwnSide: true);
}

// "At the cost of 1000 of your own Life Points, flip all of your opponent's face-down cards face-up. After seeing the cards,
// return them to their original positions (card effects are not activated)." Native 00589494 skips the controller's whole
// side when the source is the Seal (0x49F), so only the opponent's cards are revealed.
[CardId(1183)]
public sealed class SealOfTheAncients : SpellCard
{
    public override bool CanActivate(EffectContext ctx) => ctx.Board.LifePoints[ctx.Owner] > 1000 && OpponentHides(ctx); // 00581E10

    public override bool CpuWantsToActivate(EffectContext ctx) => OpponentHides(ctx);

    private static bool OpponentHides(EffectContext ctx) =>
        ctx.Board.MonstersOf(ctx.Opponent).Any(m => m.FaceDown) || ctx.Board.SpellTrapsOf(ctx.Opponent).Any(c => c.FaceDown);

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        yield return ctx.LoseLifePoints(1000).OnActivation();
        foreach (var step in RevealAllFaceDown.Run(ctx, includeOwnSide: false)) yield return step;
    }
}
