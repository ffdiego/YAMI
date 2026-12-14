namespace Joey.Cards;

// "Select 2 Monster Card Attributes. Your opponent then selects 1 of the 2 Attributes and destroys all face-up monsters with
// that Attribute on the field."
// Native (scratch/ghidra-attribute-choice.zip): availability 00581740 (a face-up monster on either side); primary 0058A690
// counts down: 0x80 the controller picks 2 of all (005BCF80(side, 2, 0xFF)), 0x7F the opponent picks 1 of those two,
// 0x7E dlg 0x108 names it (only for a human controller), 0x7D every face-up monster with it is destroyed (opponent's side
// first, zones 0-4, one 00576940 batch). The Attribute compared is the current one (0056F9E0).
[CardId(1097)]
public sealed class Earthshaker : TrapCard
{
    public override bool CanActivate(EffectContext ctx) => ctx.Board.Monsters.Any(m => !m.FaceDown);

    public override bool CpuWantsToActivate(EffectContext ctx) => ctx.Board.MonstersOf(ctx.Opponent).Any(m => !m.FaceDown);

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        var two = new ChooseAttributes(ctx.Owner, 2, ChooseAttributes.All);
        yield return two;
        var one = new ChooseAttributes(ctx.Opponent, 1, two.Chosen);
        yield return one;
        var attribute = ChooseAttributes.Lowest(one.Chosen);
        if (attribute == CardAttribute.None) yield break;
        foreach (int side in new[] { ctx.Opponent, ctx.Owner })
            foreach (var monster in ctx.Board.MonstersOf(side).Where(m => !m.FaceDown && m.Card.Attribute == attribute)
                         .OrderBy(m => m.Slot).ToList())
                yield return ctx.Destroy(monster);
    }
}
