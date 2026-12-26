using YAMI.Cards;

namespace YAMI.Core;

/// <summary>The card a Prohibition declared (its type-9 record) and the occurrences on the field when it resolved
/// (0059D370), by reference: two copies never share an exemption.</summary>
public sealed record ProhibitionModifier(ushort Resource, IReadOnlySet<Card> Exempt) : CardModifier;

public sealed partial class Duel
{
    // 0056B440: a face-up, active card with a declared name forbids every equivalent card (005674E0); on the field
    // (an occurrence code) an exempted occurrence is not forbidden, elsewhere (code -1) exemptions do not count.
    internal bool Prohibited(Card card, bool onField)
    {
        for (int side = 0; side < 2; side++)
        for (int slot = 0; slot < 5; slot++)
            if (Spells[side, slot] is Card source && !SpellFaceDown[side, slot] &&
                Modifier<ProhibitionModifier>(source) is { } rule &&
                !NegatedThisTurn(source) && !SpellEffectsNegated(side) &&
                NativeAiAttributes.EquivalentResources(card.Id, rule.Resource) &&
                !(onField && rule.Exempt.Contains(card)))
                return true;
        return false;
    }

    private void ApplyProhibition(Card source, ProhibitCardName step)
    {
        var exempt = new HashSet<Card>(ReferenceEqualityComparer.Instance);
        if (step.ExemptFieldCopies)
        {
            bool Matches(Card? card) => card is not null && NativeAiAttributes.EquivalentResources(card.Id, step.Resource);
            for (int side = 0; side < 2; side++)
            {
                for (int slot = 0; slot < 5; slot++)
                {
                    if (Matches(Monsters[side, slot])) exempt.Add(Monsters[side, slot]!);
                    if (Matches(Spells[side, slot])) exempt.Add(Spells[side, slot]!);
                }
                if (Matches(FieldSpells[side])) exempt.Add(FieldSpells[side]!);
            }
            // 0059D370 also exempts face-up Parasite Paracide copies in the Decks (type-0xD records).
            foreach (var card in faceUpInDeck)
                if (Matches(card)) exempt.Add(card);
        }
        SetModifier(source, new ProhibitionModifier(step.Resource, exempt));
    }
}
