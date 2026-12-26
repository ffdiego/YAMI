namespace YAMI.Cards;

// "When this card is Special Summoned, destroy all monsters on your side of the field except this card. As long as this card
// remains face-up on the field, both player cannot Summon (including Flip Summon or Special Summon) any monster."
// Native primary 00590B60: 00576940 with the mask of the owner's five Monster Zones minus this card's own (its other
// monsters are destroyed). The lock: the Normal Summon check 00570A70 and the Special Summon check 00570AF0 both refuse
// while a face-up 0x5F6 is on the field (005699C0), for either player.
[CardId(1526)]
public sealed class TheLastWarriorFromAnotherPlanet : EffectMonster
{
    public override IReadOnlyList<FieldRuleEffect> FieldRules { get; } = [new(FieldRule.CannotSummon)];

    public override IEnumerable<EffectStep> OnSummoned(EffectContext ctx, DuelEventView e)
    {
        if (!e.SpecialSummon || ctx.SelfOnField is not { } self) yield break;
        foreach (var monster in ctx.Board.MonstersOf(ctx.Owner).Where(m => m.Slot != self.Slot).ToList())
            yield return ctx.Destroy(monster);
    }
}
