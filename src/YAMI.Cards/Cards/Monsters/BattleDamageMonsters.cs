namespace YAMI.Cards;

// Effects of the monster that inflicted battle damage (native 00578540), between the Life Points and the battle explosion.

// The opponent discards 1 random card.
[CardId(113)]
public sealed class WhiteMagicalHat : EffectMonster
{
    public override IEnumerable<EffectStep> OnBattleDamageInflicted(EffectContext ctx)
    {
        yield return new DiscardRandomFromHand(ctx.Opponent, 1);
    }
}

// Its controller draws 1 card.
[CardId(219)]
public sealed class MaskedSorcerer : EffectMonster
{
    public override IEnumerable<EffectStep> OnBattleDamageInflicted(EffectContext ctx)
    {
        yield return new Draw(ctx.Owner, 1);
    }
}

// The opponent draws 2 cards.
[CardId(522)]
public sealed class TheBistroButcher : EffectMonster
{
    public override IEnumerable<EffectStep> OnBattleDamageInflicted(EffectContext ctx)
    {
        yield return new Draw(ctx.Opponent, 2);
    }
}

// "...you may place 1 "Parasite Paracide" from your Deck on top of it." Native 0058F640: a human is asked dlg 0x47 with the
// card's name; the CPU always places it (DAT_00a558b4 = 1). With no Paracide left in the Deck there is no use at all (jam).
[CardId(1328)]
public sealed class DrillBug : EffectMonster
{
    private const ushort ParasiteParacide = 762;

    public override IEnumerable<EffectStep> OnBattleDamageInflicted(EffectContext ctx)
    {
        if (!ctx.Board.DeckHas(ctx.Owner, card => card.Id == ParasiteParacide)) yield break;
        var ask = new Confirm(ctx.Owner) { Question = "Do you wish to place @2Parasite Paracide@0 at the top of the Deck?" };
        yield return ask;
        if (ask.Accepted) yield return new PlaceOnDeckTop(ctx.Owner, ParasiteParacide);
    }
}
