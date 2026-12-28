namespace YAMI.Cards;

// "Every time a card is sent to the Graveyard, inflict 300 points of Direct Damage to its owner's Life
// Points per card." Any card going to a Graveyard while this is face-up: used Spells, discards, destroyed
// monsters and Spell/Trap cards; each card is its own trigger.
[CardId(1306)]
public sealed class SkullInvitation : TrapCard
{
    public override IEnumerable<EffectStep> OnDuelEvent(EffectContext ctx, DuelEventView e)
    {
        if (e.Kind == DuelEventKind.CardSentToGraveyard) yield return ctx.Damage(e.Side, 300);
    }
}

// "As long as this card remains face-up on the field, any card sent to the Graveyard is removed from play."
[CardId(1107)]
public sealed class BanisherOfTheLight : EffectMonster
{
    public override IReadOnlyList<FieldRuleEffect> FieldRules { get; } = [new(FieldRule.BanishInsteadOfGraveyard)];
}

// "For each Spell Card that you discard from your hand, inflict 500 points of Direct Damage to your
// opponent's Life Points." An effect its owner uses, as often as there are Spells: the discard is its cost. Native 005826D0 (a Set one
// can always be flipped; face-up it needs a Spell in the hand), 0057DA50 (flipped with a Spell in the hand: yes/no 0x10E for a human, never
// for the CPU; then OK 0x14 and the click on the Spell) and 0058F5D0 (500, while it is still there).
[CardId(1324)]
public sealed class TypeZeroMagicCrusher : TrapCard
{
    public override bool ActivatesAgainWhileFaceUp => true;

    private static bool HasSpell(EffectContext ctx) => ctx.Board.HandHas(ctx.Owner, card => card.IsSpell);

    public override bool CanActivate(EffectContext ctx) => ctx.SelfSpellTrap is { FaceDown: true } || HasSpell(ctx);

    public override bool CpuWantsToActivate(EffectContext ctx) => false;

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        if (!HasSpell(ctx)) yield break;
        if (!ctx.ActivatedWhileFaceUp)
        {
            var use = new Confirm(ctx.Owner) { Question = "Use the effect now?", CpuAccepts = false };
            yield return use;
            if (!use.Accepted) yield break;
        }
        var pick = ctx.ChooseDiscards(card => card.IsSpell, min: 1, max: 1, _ => 0) with
            { Prompt = "Please select a Spell Card to be discarded from your hand." };
        yield return pick;
        if (pick.Chosen.Count == 0) yield break;
        yield return ctx.Discard(pick.Chosen[0]);
        yield return ctx.Damage(ctx.Opponent, 500);
    }
}

// "You can inflict 500 points of damage per card to your opponent's Life Points when your opponent's cards
// are discarded to the Graveyard by the effects of Spell, Trap or Effect Monster Cards."
// Each discard that is not the End Phase hand limit; the owner is asked.
[CardId(1038)]
public sealed class MagicThorn : TrapCard
{
    public override IEnumerable<EffectStep> OnDuelEvent(EffectContext ctx, DuelEventView e)
    {
        if (e.Kind != DuelEventKind.CardSentToGraveyard || !e.Discarded || e.EffectOfSide is null || e.Side != ctx.Opponent) yield break;
        var ask = ctx.Confirm();
        yield return ask;
        if (ask.Accepted) yield return ctx.Damage(ctx.Opponent, 500);
    }
}

// "Every time you discard from your hand, your opponent must also discard the same number of cards from
// his/her hand." One card per discard, chosen by the opponent.
[CardId(1142)]
public sealed class ForcedRequisition : EventResponseTrap
{
    // 005818C0: turned up only in answer to a discard of its owner (event 0x1E), which it lets pass: it counts from the next one (demo
    // duels 1797969654 #31-39 and 1797951375 #322-330, Delinquent Duo).
    public override bool RespondsTo(EffectContext ctx, DuelEventView e) => e.Kind == DuelEventKind.CardSentToGraveyard && e.Discarded && e.Side == ctx.Owner;

    public override IEnumerable<EffectStep> OnEvent(EffectContext ctx, DuelEventView e) => [];

    public override IEnumerable<EffectStep> OnDuelEvent(EffectContext ctx, DuelEventView e)
    {
        if (e.Kind != DuelEventKind.CardSentToGraveyard || !e.Discarded || e.Side != ctx.Owner ||
            ctx.Board.HandCount(ctx.Opponent) == 0) yield break;
        var pick = ctx.ChooseFromHandOf(ctx.Opponent, _ => true, min: 1, max: 1, card => -card.Attack);
        yield return pick;
        foreach (var card in pick.Chosen) yield return ctx.Discard(card);
    }
}
