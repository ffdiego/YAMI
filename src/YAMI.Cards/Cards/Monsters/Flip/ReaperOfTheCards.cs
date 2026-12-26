namespace YAMI.Cards;

// "FLIP: Destroy 1 <Trap / Spell> Card on the field. If this card's target is face-down, flip it face-up. If the card is a
// <Trap / Spell> Card, it is destroyed. If not, it is returned to its face-down position."
// The controller picks a Set card or a face-up card of the named kind (exodia replay 251-263: 008 names it, 075 shows it,
// 079 destroys a Trap); a Set card of the other kind (exodia2 509-516) is only shown and turned face-down again, as Bait
// Doll does. Reaper of the Cards and Trap Master share the native profile P017 (primary 00584160); Armed Ninja is P067
// (primary 005859E0, shared with De-Spell).
public abstract class SetCardBreakerFlip(bool trap) : FlipMonster
{
    private bool OfKind(CardInfo card) => trap ? card.IsTrap : card.IsSpell;

    private bool Eligible(FieldSpellTrap card) => card.FaceDown ? !card.IsFieldSpell : OfKind(card.Card);

    public override bool FlipActivates(EffectContext ctx) => ctx.Board.SpellTraps.Any(Eligible);

    public override IEnumerable<EffectStep> OnFlip(EffectContext ctx)
    {
        var target = ctx.ChooseSpellTrap(Eligible, card => card.Side == ctx.Owner ? -1 : card.FaceDown ? 2 : 1);
        yield return target;
        if (target.Chosen is not { } chosen) yield break;
        // A Set target is turned face-up and shown (0x80, 0x75, 0xF1 15), then destroyed (0x79) or turned back (0x80).
        if (chosen.FaceDown) yield return ctx.RevealSetCard(chosen, turnBack: !OfKind(chosen.Card));
        if (OfKind(chosen.Card)) yield return ctx.Destroy(chosen);
    }
}

// "FLIP: Destroy 1 Trap Card on the field."
[CardId(83)]
public sealed class ReaperOfTheCards() : SetCardBreakerFlip(trap: true);

// "FLIP: Destroys 1 Trap Card on the field. If this card's target is face-down, flip it face-up. ..."
[CardId(223)]
public sealed class TrapMaster() : SetCardBreakerFlip(trap: true);

// "FLIP: Destroys 1 Spell Card on the field. If this card's target is face-down, flip it face-up. ..."
[CardId(468)]
public sealed class ArmedNinja() : SetCardBreakerFlip(trap: false);
