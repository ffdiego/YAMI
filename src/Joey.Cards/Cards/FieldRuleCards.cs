namespace Joey.Cards;

// "As long as this card remains face-up on the field, all Trap Cards cannot be activated. The effects
// of all face-up Trap Cards are also negated."
[CardId(751), Limited(1)]
public sealed class Jinzo : EffectMonster
{
    public override IReadOnlyList<FieldRuleEffect> FieldRules { get; } =
        [new(FieldRule.CannotActivateTraps), new(FieldRule.NegateTrapEffects)];

    // Once summoned it announces its rule: 0x72 (20) right after the summon, in all 4 samples (replaycomrelinquishe
    // 275/317 Normal, 524/604 Special). The rule itself needs no step; the empty pause only lets the use be shown.
    public override IEnumerable<EffectStep> OnSummoned(EffectContext ctx, DuelEventView e)
    {
        yield return new Pause(ctx.Owner, 0);
    }
}

// "Negate all other Trap effects." Only a negation: 00598D70 sets the Trap-negation flag (bit 3 of 00A577EC) and
// 00598C40 marks face-up Traps negated, except Royal Decree itself. Trap activations stay allowed: the activation
// check 0057EAC0 refuses a Trap (message 0x14) only for Jinzo (0x2EF). perdi-por-cartas 1026: Joey activates Mirror
// Force under his own Royal Decree, and it destroys nothing (C19).
[CardId(1033)]
public sealed class RoyalDecree : TrapCard
{
    public override bool CpuWantsToActivate(EffectContext ctx) =>
        ctx.Board.SpellTrapsOf(ctx.Opponent).Count(card => !card.IsFieldSpell) >= 2;

    public override IReadOnlyList<FieldRuleEffect> FieldRules { get; } = [new(FieldRule.NegateTrapEffects)];
}

// "Negates the activation and effects of all Flip Effect monsters."
[CardId(1530)]
public sealed class RoyalCommand : TrapCard
{
    public override IReadOnlyList<FieldRuleEffect> FieldRules { get; } = [new(FieldRule.NegateFlipEffects)];
}

// "All Dragon-Type monsters cannot be targeted by Spell Cards, Trap Cards, or other effects that
// specifically designate a target." A face-up "Lord of D." on either field (005699C0) shields face-up
// Dragons in the candidate filters that call 0056C510 (Equip Spells and most targeted cards).
[CardId(740)]
public sealed class LordOfD : EffectMonster
{
    private const int Dragon = 1;

    public override IReadOnlyList<FieldRuleEffect> FieldRules { get; } =
        [new(FieldRule.ShieldTypeFromTargeting) { MonsterType = Dragon }];
}

// "As long as this card remains face-up on the field, negate the effects of all Spell Cards. Pay 700 Life
// Points during each of your Standby Phases. If you cannot, this card is destroyed."
// Spells can still be activated, but their effects do nothing; face-up Spells (Equip and Continuous) stop acting.
[CardId(1154), Limited(1)]
public sealed class ImperialOrder : TrapCard
{
    public override IReadOnlyList<FieldRuleEffect> FieldRules { get; } = [new(FieldRule.NegateSpellEffects)];

    // The CPU plays it when the opponent has more Spells face-up than it has itself.
    public override bool CpuWantsToActivate(EffectContext ctx) =>
        ctx.Board.SpellTrapsOf(ctx.Opponent).Count(card => !card.FaceDown && !card.IsFieldSpell) >
        ctx.Board.SpellTrapsOf(ctx.Owner).Count(card => !card.FaceDown && !card.IsFieldSpell);

    public override IEnumerable<EffectStep> OnStandbyPhase(EffectContext ctx)
    {
        if (ctx.Board.ActivePlayer != ctx.Owner || ctx.SelfSpellTrap is not { } self) yield break;
        yield return ctx.Board.LifePoints[ctx.Owner] > 700 ? ctx.LoseLifePoints(700) : ctx.Destroy(self);
    }
}

// "Negate the effects of all Equip Cards." Their bonuses and riders stop while this card is face-up.
[CardId(1537)]
public sealed class TheEmperorsHoliday : TrapCard
{
    public override IReadOnlyList<FieldRuleEffect> FieldRules { get; } = [new(FieldRule.NegateEquipEffects)];

    // The CPU plays it when the opponent has an Equip Card face-up and it has none.
    public override bool CpuWantsToActivate(EffectContext ctx) =>
        ctx.Board.SpellTrapsOf(ctx.Opponent).Any(card => !card.FaceDown && EquipmentEffects.For(card.Card.Id) is not null) &&
        !ctx.Board.SpellTrapsOf(ctx.Owner).Any(card => !card.FaceDown && EquipmentEffects.For(card.Card.Id) is not null);
}

// "As long as this card remains face-up on the field, both players must first Set Spell Cards when they use them and
// cannot activate them until their next turn." Native callback 00583F30 is empty: the rule is checked by the hand
// activation gate 0057E650 and by 005686E0, which leaves out the "usable this turn" flag of a Spell Set meanwhile.
[CardId(1180)]
public sealed class AntiSpellFragrance : TrapCard
{
    public override IReadOnlyList<FieldRuleEffect> FieldRules { get; } = [new(FieldRule.SpellsMustBeSetFirst)];
}

// "Monster Cards cannot be played face-down. Monsters Set in Defense Position are played face-up on the field and are
// considered summoned." Native rule id 0x47F (005699C0): 00570AC0 gates, 005754A0 skips turning a monster face-down, and
// the placement routines 005AD740/005ADB10 force the face-up bit, so a Set lands as a face-up Defense Position summon.
[CardId(1151)]
public sealed class LightOfIntervention : TrapCard
{
    public override IReadOnlyList<FieldRuleEffect> FieldRules { get; } = [new(FieldRule.MonstersCannotBeFaceDown)];
}

// "As long as this card remains face-up on the field, both you and your opponent must pay 500 Life Points per card to
// play or Set cards from your respective hands." Native callback 00583F30 is empty: the rule is the count 005699C0(0x436)
// read by the hand-play gates 00570A10/0057EAC0 and paid by 0059D040 at each placement from the hand.
[CardId(1078)]
public sealed class ChainEnergy : SpellCard
{
    public override IReadOnlyList<FieldRuleEffect> FieldRules { get; } = [new(FieldRule.HandPlaysCostLifePoints)];
}

// "As long as this card remains face-up on the field, your opponent must show his/her hand. Your opponent increases his/her
// Life Points by 1000 points at each of his/her Standby Phases if he/she has a Spell Card in his/her hand."
// Native 0056D3F0: 005699A0(1 - side, 0x445) shows the hand of the controller's opponent.
[CardId(1093)]
public sealed class TheEyeOfTruth : TrapCard
{
    public override IReadOnlyList<FieldRuleEffect> FieldRules { get; } = [new(FieldRule.HandRevealed, RuleScope.Opponent)];

    public override IEnumerable<EffectStep> OnStandbyPhase(EffectContext ctx)
    {
        if (ctx.Board.ActivePlayer != ctx.Opponent || !ctx.Board.HandHas(ctx.Opponent, card => card.IsSpell)) yield break;
        yield return ctx.GainLifePoints(ctx.Opponent, 1000);
    }
}

// "During their respective turns, each player must show their opponent their hand." Native 0056D3F0 count 0x480, only
// for the turn player.
[CardId(1152)]
public sealed class RespectPlay : TrapCard
{
    public override IReadOnlyList<FieldRuleEffect> FieldRules { get; } = [new(FieldRule.ActivePlayerHandRevealed)];
}

// "As long as this card remains face-up on the field, you and your opponent must show your respective hands to each other."
// Native 0056D3F0 count 0x461 (either side).
[CardId(1121)]
public sealed class CeremonialBell : EffectMonster
{
    public override IReadOnlyList<FieldRuleEffect> FieldRules { get; } = [new(FieldRule.HandRevealed)];
}

// "At the cost of 500 Life Points per monster, a player is allowed an extra Normal Summon or Set." Native: the cost table
// 0057C450 returns 500 for 0x3F9. Modeled for the controller in its own Main Phase: once the turn's Normal Summon is used,
// each further Normal Summon or Set costs 500 Life Points.
[CardId(1017)]
public sealed class UltimateOffering : TrapCard
{
    public override bool OpensWindowAtBattleEnd => true;

    public override IReadOnlyList<FieldRuleEffect> FieldRules { get; } =
        [new(FieldRule.ExtraNormalSummonForLifePoints, RuleScope.Controller)];
}
