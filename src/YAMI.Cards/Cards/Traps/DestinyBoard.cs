namespace YAMI.Cards;

// "At the end of each of your opponent's turns, place 1 "Spirit Message" card from your hand or your Deck face-up to the
// field. ... If "Spirit Message" cards "I", "N", "A" and "L" are all on the field in their proper order, you are declared
// the winner. If any of the cards are destroyed or removed from the field while constructing the message, they are all
// sent to your Graveyard immediately."
// Native: no availability callback (it can be activated in any Trap window, like a plain Trap); the primary 00590D80 is
// the placement run in the opponent's End Phase (counter in bits 2..5 of the slot flags). The Spirit Messages can never
// be activated (availability 00547CE0 and primary 00583F30 return 0). The placement, the win and the cleanup are the
// Core's DestinyBoardRules (Duel.PlaceDestinyBoardMessage, CheckDestinyBoard).
[CardId(1528)]
public sealed class DestinyBoard : TrapCard
{
    public override bool CanActivate(EffectContext ctx) => true;
}
