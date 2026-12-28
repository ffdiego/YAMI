namespace YAMI.Cards;

// "Each time this card inflicts battle damage to your opponent's Life Points, you can remove up to 2 cards in your
// opponent's Graveyard from play. In addition, as long as this card remains face-up on the field, your opponent
// cannot remove any cards in either Graveyard from play."
// Native: the battle damage routine 00578540 hands the damage to Kycoo (0x5E7); prep 00594F00 asks dlg 0x4F
// ("remove from play a monster from your opponent's Graveyard?", the CPU always accepts) and then picks up to 2
// monsters there (dlg 0x56), as Gravedigger Ghoul does. 00570BB0 is the lock: the Graveyard-banish cards and the
// summon procedure 005AB640 are unavailable to the opponent of a face-up Kycoo.
// Under Spirit Elimination (RE/docs/evidence/c-spirit-elimination-consumers.txt) its owner removes monsters of its own
// field instead: 005807F0 needs one there (00569D50); the CPU declines (DAT_00a558b4 = 0); the human, asked dlg 0x4F as
// usual, gets dlg 0x50 and clicks up to 2 of its own monsters (a right click ends at once), removed by 00588830.
[CardId(1511)]
public sealed class KycooTheGhostDestroyer : EffectMonster
{
    public override IReadOnlyList<FieldRuleEffect> FieldRules { get; } =
        [new(FieldRule.CannotBanishFromGraveyards, RuleScope.Opponent)];

    public override IEnumerable<EffectStep> OnBattleDamageInflicted(EffectContext ctx)
    {
        bool substitute = ctx.Board.BanishesFromFieldInstead(ctx.Owner);
        if (!ctx.Board.CanBanishFromGraveyards(ctx.Owner) || (substitute
                ? !ctx.Board.MonstersOf(ctx.Owner).Any()
                : !ctx.Board.GraveyardOf(ctx.Opponent).Any(card => card.IsMonster))) yield break;
        var ask = ctx.Confirm() with
            { Question = "Do you wish to remove from play a monster from your opponent's Graveyard?", CpuAccepts = !substitute };
        yield return ask;
        if (!ask.Accepted) yield break;
        if (substitute)
        {
            foreach (var step in FieldSubstitutes.Remove(ctx, 2, minimum: 0)) yield return step;
            yield break;
        }
        var pick = ctx.ChooseFromOpponentGraveyard(card => card.IsMonster, min: 1, max: 2, card => card.Attack);
        yield return pick;
        foreach (var card in pick.Chosen.Reverse()) yield return ctx.Banish(card); // 00588830: the last picked first
    }
}
