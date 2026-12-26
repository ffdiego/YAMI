namespace YAMI.Cards;

/// <summary>
/// The Spirit Elimination substitutes of Soul Release and Kycoo (native 00594F00 state 10, 00588830): dlg 0x50, then
/// the owner clicks distinct monsters of its own field, up to <c>limit</c> (a right click ends once
/// <c>minimum</c> are picked); they are removed from play together afterwards.
/// </summary>
internal static class FieldSubstitutes
{
    public static IEnumerable<EffectStep> Remove(EffectContext ctx, int limit, int minimum)
    {
        var picked = new List<FieldMonster>();
        while (picked.Count < limit)
        {
            var pick = ctx.ChooseMonster(monster => monster.Side == ctx.Owner &&
                    picked.All(chosen => chosen.Slot != monster.Slot), monster => -monster.Attack) with
                {
                    Optional = picked.Count >= minimum, IgnoresShield = true,
                    Prompt = picked.Count == 0 ? SpiritEliminationText.SelectOwnMonster : ChooseMonster.SilentPick
                };
            yield return pick;
            if (pick.Chosen is not { } substitute) break;
            picked.Add(substitute);
        }
        foreach (var substitute in picked) yield return ctx.Banish(substitute);
    }
}
