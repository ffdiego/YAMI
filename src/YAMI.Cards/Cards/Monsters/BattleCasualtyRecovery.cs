namespace YAMI.Cards;

// "Offer this face-up card as a Tribute to return 1 of your monsters destroyed in battle during this
// turn to <destination>." An ignition effect whose cost is the Tribute. Native 00582D80, 0057CE10 and 005901A0: it asks for no monster
// yet and leaves a mark on its owner (OK 0x9C); for the rest of the turn their Graveyard can be activated once it holds a monster
// destroyed in battle this turn. What was not used by the End Phase is used then.
public abstract class BattleCasualtyRecovery : EffectMonster
{
    protected abstract IEnumerable<EffectStep> Return(EffectContext ctx, ZoneCard monster);

    protected virtual string Prompt => "Select a @2Monster@0 to be returned to your @2Deck@0.";

    internal const string UseLater = "If the conditions are met, you may activate it from the graveyard.";

    public override bool CanActivate(EffectContext ctx) => ctx.SelfOnField is { FaceDown: false } && ctx.CanTribute;

    public override bool CpuWantsToActivate(EffectContext ctx) => CanUseFromPile(ctx);

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        if (ctx.SelfOnField is not { } self) yield break;
        yield return ctx.Tribute(self).OnActivation();
        yield return new WaitInPile(CardZone.Graveyard);
        yield return ctx.Announce(UseLater);
    }

    public override bool CanUseFromPile(EffectContext ctx) => ctx.Board.DestroyedInBattleThisTurn[ctx.Owner] > 0;
    public override bool UsedFromPileAtEndPhase => true;

    public override IEnumerable<EffectStep> OnUsedFromPile(EffectContext ctx)
    {
        var pick = ctx.ChooseFromGraveyard(card => card.IsMonster, min: 1, max: 1, card => card.Attack)
            with { OnlyDestroyedInBattleThisTurn = true, Prompt = Prompt };
        yield return pick;
        foreach (var card in pick.Chosen)
            foreach (var step in Return(ctx, card)) yield return step;
    }
}

[CardId(1433)] // Crimson Sentry: "...to the bottom of your Deck."
public sealed class CrimsonSentry : BattleCasualtyRecovery
{
    protected override IEnumerable<EffectStep> Return(EffectContext ctx, ZoneCard monster) => [ctx.PutInDeck(monster, onTop: false)];
}

[CardId(1444)] // The Forgiving Maiden: "...to your hand."
public sealed class TheForgivingMaiden : BattleCasualtyRecovery
{
    protected override string Prompt => "Select a @2Monster@0 to be returned to your @2hand@0.";
    protected override IEnumerable<EffectStep> Return(EffectContext ctx, ZoneCard monster) => [ctx.AddToHand(monster)];
}

[CardId(1430)] // Lady Panther: "...to the top of your Deck."
public sealed class LadyPanther : BattleCasualtyRecovery
{
    protected override IEnumerable<EffectStep> Return(EffectContext ctx, ZoneCard monster) => [ctx.PutInDeck(monster, onTop: true)];
}

// "Offer this face-up card as a Tribute to return 1 Spell Card sent to your Graveyard by your opponent
// during this turn to the bottom of your Deck." Used in two parts, as those above; the list 00599E30 (case 0x59F) holds Spells only.
[CardId(1439)]
public sealed class FairyGuardian : EffectMonster
{
    public override bool CanActivate(EffectContext ctx) =>
        ctx.SelfOnField is { FaceDown: false } && ctx.CanTribute;

    public override bool CpuWantsToActivate(EffectContext ctx) => CanUseFromPile(ctx);

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        if (ctx.SelfOnField is not { } self) yield break;
        yield return ctx.Tribute(self).OnActivation();
        yield return new WaitInPile(CardZone.Graveyard);
        yield return ctx.Announce(BattleCasualtyRecovery.UseLater);
    }

    public override bool CanUseFromPile(EffectContext ctx) => ctx.Board.SpellsSentByOpponentEffectThisTurn[ctx.Owner] > 0;
    public override bool UsedFromPileAtEndPhase => true;

    public override IEnumerable<EffectStep> OnUsedFromPile(EffectContext ctx)
    {
        var pick = ctx.ChooseFromGraveyard(card => card.IsSpell, min: 1, max: 1, card => card.Level)
            with { OnlySentByOpponentEffectThisTurn = true, Prompt = "Select a @2Spell@0 card to be returned your @2Deck@0." };
        yield return pick;
        foreach (var card in pick.Chosen) yield return ctx.PutInDeck(card, onTop: false);
    }
}
