namespace YAMI.Cards;

/// <summary>
/// One action a card asks the duel to perform. Card code never changes the
/// duel directly: the engine runs each step as queued commands, in order.
/// </summary>
public abstract record EffectStep
{
    /// <summary>
    /// Performed when the card is activated, before anyone may chain to it (a target,
    /// a cost); see <see cref="EffectStepTiming.OnActivation"/>. Only the leading steps
    /// of an activated card count; every other step is performed when its link resolves.
    /// </summary>
    public bool AtActivation { get; internal set; }
}

public static class EffectStepTiming
{
    /// <summary>
    /// Mark a step to happen on activation, before the chain question: a target picked
    /// on the field or in a Graveyard, or a cost. The marked steps must come first.
    /// </summary>
    public static T OnActivation<T>(this T step) where T : EffectStep
    {
        step.AtActivation = true;
        return step;
    }
}


/// <summary>A player draws cards, one command per card.</summary>
public sealed record Draw(int Side, int Count) : EffectStep;

/// <summary>A player gains Life Points.</summary>
public sealed record GainLifePoints(int Side, int Amount) : EffectStep;

/// <summary>A player takes direct damage.</summary>
public sealed record Damage(int Side, int Amount) : EffectStep
{
    /// <summary>The original writes no Life Points row for this damage.</summary>
    public bool Unlogged { get; init; }
}

/// <summary>
/// The chooser picks one monster on the field matching <see cref="Filter"/>. The
/// duel pauses until the player (or CPU, by <see cref="CpuPreference"/>, highest
/// first) answers; then <see cref="Chosen"/> holds the pick. Null when nothing matched.
/// </summary>
public sealed record ChooseMonster(int Chooser, Func<FieldMonster, bool> Filter, Func<FieldMonster, int> CpuPreference)
    : EffectStep
{
    public FieldMonster? Chosen { get; internal set; }

    /// <summary>The chooser may pick nothing ("you can", "up to").</summary>
    public bool Optional { get; init; }

    /// <summary>A cost (Tribute) rather than a target: shielded monsters (<see cref="FieldMonster.Shielded"/>)
    /// may be chosen. The native candidate filters of targeted cards call 0056C510; Tribute costs do not.</summary>
    public bool IgnoresShield { get; init; }

    /// <summary>The card's own native text (dlg table), shown with OK before the field pick; none keeps the
    /// card's 00593440 target text, when it has one. <see cref="SilentPick"/>: the original shows no text.</summary>
    public string? Prompt { get; init; }

    /// <summary>A <see cref="Prompt"/> for a pick the original makes with no text and no window.</summary>
    public const string SilentPick = "";
}

/// <summary>Let <paramref name="Chooser"/> pick one Spell/Trap on the field (pauses); see <see cref="Chosen"/>.</summary>
public sealed record ChooseSpellTrap(int Chooser, Func<FieldSpellTrap, bool> Filter, Func<FieldSpellTrap, int> CpuPreference)
    : EffectStep
{
    public FieldSpellTrap? Chosen { get; internal set; }
    public bool Optional { get; init; }

    /// <summary>The card's own native text, shown with OK before the field pick.</summary>
    public string? Prompt { get; init; }

    /// <summary>Monsters also offered in the same pick (any field card, Patrol Robo); a picked monster lands in
    /// <see cref="ChosenMonster"/> and <see cref="Chosen"/> stays null. The CPU weighs them with <see cref="MonsterPreference"/>.</summary>
    public Func<FieldMonster, bool>? AlsoMonsters { get; init; }
    public Func<FieldMonster, int> MonsterPreference { get; init; } = _ => 0;
    public FieldMonster? ChosenMonster { get; internal set; }
}

/// <summary>Destroy / return to its owner's hand a Spell or Trap on the field.</summary>
public sealed record DestroySpellTrap(FieldSpellTrap Card) : EffectStep
{
    /// <summary>The destroyed card is removed from play instead of going to the Graveyard.</summary>
    public bool Banish { get; init; }
}
public sealed record ReturnSpellTrapToHand(FieldSpellTrap Card) : EffectStep;

/// <summary>Turn a Set Spell/Trap face-up (<paramref name="FaceDown"/> false) without activating it, or face-down again
/// (native 00575160 on a Spell/Trap zone: The Stern Mystic, Seal of the Ancients).</summary>
public sealed record TurnSpellTrap(FieldSpellTrap Card, bool FaceDown) : EffectStep;

/// <summary>A card in a Deck or Graveyard, as card code sees it.</summary>
public sealed record ZoneCard(int Side, CardZone Zone, int Index, CardInfo Card);

/// <summary>
/// The chooser picks between <see cref="Min"/> and <see cref="Max"/> matching cards from a
/// player's Deck or Graveyard, in the shared selection window. The duel pauses until the
/// answer; then <see cref="Chosen"/> holds the picks (empty when fewer than Min matched).
/// </summary>
public sealed record ChooseFromZone(int Chooser, int Side, CardZone Zone, Func<CardInfo, bool> Filter,
    int Min, int Max, Func<CardInfo, int> CpuPreference) : EffectStep
{
    public IReadOnlyList<ZoneCard> Chosen { get; internal set; } = [];

    /// <summary>The card whose effect asks is not offered (e.g. it just arrived in the Graveyard).</summary>
    public bool ExcludeSource { get; init; }

    /// <summary>Only Graveyard cards destroyed in battle during this turn are offered.</summary>
    public bool OnlyDestroyedInBattleThisTurn { get; init; }

    /// <summary>Only Graveyard cards sent there this turn by a card effect of the owner's opponent are offered.</summary>
    public bool OnlySentByOpponentEffectThisTurn { get; init; }

    /// <summary>Only Graveyard cards that were sent there as Fusion Material for a Fusion Summon are offered (Supply).</summary>
    public bool OnlySentAsFusionMaterial { get; init; }

    /// <summary>Both Graveyards in one list: <see cref="Side"/>'s first, then the other (Monster Reborn,
    /// native 00599E30 case 0x3F0). Each pick's <see cref="ZoneCard.Side"/> says where it lies.</summary>
    public bool BothSides { get; init; }

    /// <summary>From the hand: the Deck's matching cards follow in the same list (Elegant Egotist, native 005846B0
    /// with 00599E30 case 0x13D). Each pick's <see cref="ZoneCard.Zone"/> says where it lies.</summary>
    public bool AlsoFromDeck { get; init; }

    /// <summary>The chooser also picks face-up Attack or face-down Defense; see <see cref="FaceDownDefense"/>.</summary>
    public bool OffersFaceDownDefense { get; init; }
    public bool FaceDownDefense { get; internal set; }

    /// <summary>The picks are discarded from the hand: the native discard window (005BCC70 kinds 1/2 →
    /// 005A90E0/005A91F0, type 8) presents the pick, not a list.</summary>
    public bool Discards { get; init; }

    /// <summary>The native text the human is shown with OK before picking (005BF800 without a window type).</summary>
    public string? Prompt { get; init; }

    /// <summary>Only these earlier picks are offered (Painful Choice: the opponent picks among the 5 shown cards).</summary>
    public IReadOnlyList<ZoneCard>? Among { get; init; }

    /// <summary>How many cards the CPU picks (null: <see cref="Max"/>), when the card decides the count itself.</summary>
    public int? CpuCount { get; init; }

    /// <summary>From a Deck: only its top cards are offered (Big Eye, native 00599E30 case 0xAA lists Deck entries 0-4).</summary>
    public int? FromTopOfDeck { get; init; }
}

/// <summary>The Set Trap <paramref name="Card"/> is activated for its controller when it could be activated now (Bait Doll,
/// native 0057ED20 → 0057E650, then 005BA860): it opens a chain of its own, which resolves before the rest of this effect.
/// <see cref="Activated"/> says whether it was.</summary>
public sealed record ForceTrapActivation(FieldSpellTrap Card) : EffectStep
{
    public bool Activated { get; internal set; }
}

/// <summary>Two hand cards change hands at once: <paramref name="First"/> goes to the other player's hand and
/// <paramref name="Second"/> to <paramref name="First"/>'s side (Exchange, native command 0xC7). Each keeps its original
/// owner, whose Graveyard it goes to.</summary>
public sealed record ExchangeHandCards(ZoneCard First, ZoneCard Second) : EffectStep;

/// <summary>The listed Deck cards go back on top of that Deck in this order, the first on top (Big Eye); the rest of the
/// Deck stays below them.</summary>
public sealed record ArrangeTopOfDeck(IReadOnlyList<ZoneCard> Order) : EffectStep;

/// <summary>The link below this card's own now targets <see cref="NewTarget"/> instead (Fairy's Hand Mirror),
/// when it is still one of that link's <see cref="ChainLinkView.OtherTargets"/>.</summary>
public sealed record RedirectPreviousLink(FieldMonster NewTarget) : EffectStep;

/// <summary>Move a card from a Deck or Graveyard to its owner's hand.</summary>
public sealed record AddToHand(ZoneCard Card) : EffectStep
{
    /// <summary>The hand is shuffled afterwards; false when more cards of the same effect follow (Backup Soldier: one <c>0xC6</c>).</summary>
    public bool ShufflesHand { get; init; } = true;
}

/// <summary>Move the first matching card of a side's Deck to its hand, without a selection window (native
/// 00576050). <see cref="Added"/> says whether one was there; <see cref="Remaining"/> counts the matching cards
/// still in that Deck afterwards.</summary>
public sealed record AddFirstFromDeck(int Side, Func<CardInfo, bool> Filter) : EffectStep
{
    public bool Added { get; internal set; }
    public int Remaining { get; internal set; }
}

/// <summary>Take a card from the other player's Graveyard into <paramref name="Borrower"/>'s hand for the rest of the turn (Graverobber).
/// It keeps its owner: it goes back to that Graveyard when used, or at the end of the turn.</summary>
public sealed record BorrowSpell(ZoneCard Card, int Borrower) : EffectStep;

/// <summary>Remove a card from play (banish) from a Deck, hand or Graveyard.</summary>
public sealed record Banish(ZoneCard Card) : EffectStep;

/// <summary>Return a card removed from play to its owner's Graveyard (Miracle Dig).</summary>
public sealed record ReturnBanishedToGraveyard(ZoneCard Card) : EffectStep;

/// <summary>
/// Special Summon a monster from a Deck or Graveyard to the first free zone of <see cref="ToSide"/>
/// (default: the side it is taken from).
/// </summary>
public sealed record SpecialSummon(ZoneCard Card, bool FaceDownDefense = false) : EffectStep
{
    /// <summary>The summoning player picks Attack or Defense (native 005ADB10 → window 0xF7, CPU 005AE270).</summary>
    public bool AsksPosition { get; init; }
    /// <summary>With <see cref="AsksPosition"/>: the Defense option is face-down (Cyber Jar, Insect Imitation).</summary>
    public bool DefenseFaceDown { get; init; }
    public int? ToSide { get; init; }
    public bool FaceUpDefense { get; init; }
    /// <summary>Filled by the duel once the monster is on the field; null when the summon did not happen.</summary>
    public FieldMonster? Summoned { get; set; }
}

/// <summary>
/// The activating Spell/Trap stays on the field linked to <see cref="Monster"/> like an Equip Card with
/// no stat change (Premature Burial, Call of the Haunted): it is destroyed when the monster leaves the
/// field, and its own leaving is seen by <see cref="CardBehavior.OnLeftField"/> with the monster in
/// <see cref="EffectContext.LinkedMonster"/>.
/// </summary>
public sealed record EquipSelf(FieldMonster Monster) : EffectStep;

/// <summary>
/// A card in a Graveyard is treated as an Equip Card: it goes face-up to a free Spell &amp; Trap Zone of
/// <see cref="Controller"/>, linked to the face-up <see cref="Monster"/> (Beast of Gilfer). Its stat change comes
/// from <see cref="EquipmentEffects"/>; it leaves the field like any Equip Card (to its owner's Graveyard).
/// </summary>
public sealed record EquipFromGraveyard(ZoneCard Card, FieldMonster Monster, int Controller) : EffectStep;

/// <summary>A monster on the field is treated as an Equip Card on <see cref="Monster"/>, like <see cref="EquipFromGraveyard"/>
/// (Kiseitai, Blast Sphere); with no free Spell &amp; Trap Zone of <see cref="Controller"/> it is destroyed instead (native 00577840).</summary>
public sealed record EquipFromField(FieldMonster Card, FieldMonster Monster, int Controller) : EffectStep
{
    /// <summary>Relinquished's link (native 00586FB0, link type 5): the card keeps its face, the equipped monster's
    /// original ATK/DEF become the card's printed ones while it is face-up and 0 while it is face-down (0056DD30), and a
    /// battle that would destroy the equipped monster destroys this card instead (005B8210, 00574EB0). When the equipped
    /// monster is no longer face-up on the field the card is destroyed (00577C60).</summary>
    public bool Absorbed { get; init; }
}

/// <summary>A face-up Equip Card already linked to a monster switches to <see cref="Monster"/>, which must be a correct
/// target for it (<see cref="BoardView.EquipFits"/>); the card stays in its zone (native 00574AC0).</summary>
public sealed record MoveEquipment(FieldSpellTrap Equip, FieldMonster Monster) : EffectStep;

/// <summary>Put every card of a player's Graveyard into that player's Deck, read when the step runs (shuffle with
/// <see cref="ShuffleDeck"/>; native command 0xD6).</summary>
public sealed record ReturnGraveyardToDeck(int Side) : EffectStep;

/// <summary>Shuffle a player's Deck.</summary>
public sealed record ShuffleDeck(int Side) : EffectStep;

/// <summary>Shuffles the Deck, puts its first card of that name on top and shows it (Drill Bug).</summary>
public sealed record PlaceOnDeckTop(int Side, ushort ResourceId) : EffectStep;

/// <summary>Destroy a monster on the field (it goes to its owner's Graveyard).</summary>
public sealed record Destroy(FieldMonster Monster) : EffectStep
{
    /// <summary>The destroyed monster is removed from play instead of going to the Graveyard.</summary>
    public bool Banish { get; init; }
}

/// <summary>Remove a monster on the field from play without destroying it (native 00577950 mode 0xF: the substitutes
/// of Spirit Elimination).</summary>
public sealed record BanishMonster(FieldMonster Monster) : EffectStep;

/// <summary>Remove from play every matching card of both Decks (the opponent's first), then shuffle both.</summary>
public sealed record BanishFromDecks(int Side, Func<CardInfo, bool> Filter) : EffectStep;

/// <summary>Offer a monster on the field as a Tribute for an effect (a cost: mark it OnActivation).</summary>
public sealed record Tribute(FieldMonster Monster) : EffectStep;

/// <summary>Negate the activation of a chain link and destroy its card: the link does not resolve.</summary>
public sealed record NegateActivation(ChainLinkView Link) : EffectStep;

/// <summary>When <see cref="Link"/> resolves, it destroys none of <see cref="Side"/>'s Trap Cards in the Spell/Trap Zones
/// except <see cref="Substitute"/> (Fake Trap: native link flag 0x10, read by the destruction filter 00576200).</summary>
public sealed record GuardTrapsFromLink(ChainLinkView Link, int Side, FieldSpellTrap? Substitute) : EffectStep;

/// <summary>Discard a card from the hand to the Graveyard.</summary>
public sealed record Discard(ZoneCard Card) : EffectStep;

/// <summary>Send a picked card from a Deck to its owner's Graveyard (not a discard).</summary>
public sealed record SendFromDeckToGraveyard(ZoneCard Card) : EffectStep;

/// <summary>Turn a face-down monster face-up in Attack Position; its FLIP effect is activated
/// immediately only when <paramref name="ActivateFlip"/> is set.</summary>
public sealed record FlipFaceUpAttack(FieldMonster Monster, bool ActivateFlip = false) : EffectStep
{
    /// <summary>The monster must keep this position for the rest of the turn.</summary>
    public bool LocksForTurn { get; init; }
}

/// <summary>Turn a face-down monster face-up in its current position; its FLIP effect is activated immediately
/// only when <paramref name="ActivateFlip"/> is set (Swords of Revealing Light).</summary>
public sealed record RevealFaceUp(FieldMonster Monster, bool ActivateFlip = false) : EffectStep;

/// <summary>Hold the duel while a monster is shown to the players (native opcode 0x75 then a wait).</summary>
public sealed record ShowMonster(FieldMonster Monster) : EffectStep;

/// <summary>Turn a face-down Spell/Trap face-up for the players to see, then (with <paramref name="TurnBack"/>) face-down
/// again; no state change (native 0x80, 0x75 and a 0xF1 wait, then 0x80 again: Bait Doll).</summary>
public sealed record RevealSetCard(FieldSpellTrap Card, bool TurnBack) : EffectStep
{
    /// <summary>The duel stops for the card to be seen; not when it leaves at once (Nobleman of Extermination).</summary>
    public bool Waits { get; init; } = true;
}

/// <summary>Turn a face-up monster face-down in its current position.</summary>
public sealed record TurnFaceDown(FieldMonster Monster) : EffectStep
{
    /// <summary>It also goes to Defense Position (native 005754A0: 00575190 face-down Defense; under Light of
    /// Intervention only the Defense Position).</summary>
    public bool ToDefense { get; init; }
}

/// <summary>Set these Deck cards of <see cref="Side"/> face-down in Defense Position in its free Monster Zones as monsters
/// with 0 ATK/DEF, destroyed at the end of the Battle Phase (Magical Hats: 005ADA20, registers 0x86 type 3).</summary>
public sealed record SetAsHats(int Side, IReadOnlyList<ZoneCard> Cards) : EffectStep;

/// <summary>Shuffle the face-down Defense Position monsters of <see cref="Monster"/>'s zone and of the hats among those
/// zones (native 0xAE, 00576170).</summary>
public sealed record ShuffleHats(FieldMonster Monster) : EffectStep;

/// <summary>Send every matching card in a player's hand and Deck to the Graveyard, then shuffle that Deck.</summary>
public sealed record DestroyInHandAndDeck(int Side, Func<CardInfo, bool> Filter) : EffectStep;

/// <summary>A player skips the Draw Phase of their next turn.</summary>
public sealed record SkipNextDrawPhase(int Side) : EffectStep;

/// <summary>A player skips their next turn: the opponent takes the following turn too (Gamble).</summary>
public sealed record SkipNextTurn(int Side) : EffectStep;

/// <summary>Special Summon token monsters (a DAT token card) to <paramref name="Side"/>'s free Monster
/// Zones, one command each: <paramref name="Count"/> of them, or one per free zone when null.</summary>
public sealed record SummonTokens(int Side, ushort Token, int? Count = null, bool Defense = true) : EffectStep;

/// <summary><paramref name="Side"/> cannot Normal Summon, Set, Flip Summon or Special Summon for the rest of the turn.</summary>
public sealed record LockSummonsThisTurn(int Side) : EffectStep;
/// <summary>Neither player can Set or activate Spell/Trap Cards until <paramref name="Side"/>'s next Draw Phase (Cold Wave).</summary>
public sealed record LockSpellTrapsUntilNextDrawPhase(int Side) : EffectStep;
/// <summary>A player skips the Standby Phase of their next turn (no Standby effects resolve).</summary>
public sealed record SkipNextStandbyPhase(int Side) : EffectStep;
/// <summary><paramref name="Side"/> skips the Battle Phase of the current turn (Makiu): when it is that
/// side's Main Phase 1, the Battle Phase can no longer be entered.</summary>
public sealed record SkipBattlePhase(int Side) : EffectStep;

/// <summary><paramref name="Side"/> may perform a second Battle Phase this turn, or in its next turn when it is not the
/// turn player now (Weather Report: native 00585F50 records a player effect of type 3 through opcode 0x86).</summary>
public sealed record GrantExtraBattlePhase(int Side) : EffectStep;
/// <summary>For the rest of the turn every ATK/DEF increase and decrease applies reversed (Reverse Trap, native flag 0x100000
/// read by the stat calculation 0056DD30).</summary>
public sealed record ReverseStatChangesThisTurn(int Side) : EffectStep;

/// <summary>A kind of Spell/Trap whose effects a card negates for a turn (native P171 flags 0x15-0x18).</summary>
public enum NegatedCardKind { EquipCards, FieldSpells, ContinuousSpells, ContinuousTraps }

/// <summary>Until the end of the turn the effects of every card of <paramref name="Kind"/> on the field are negated
/// (Armored Glass, World Suppression, Mystic Probe, Metal Detector).</summary>
public sealed record NegateCardsThisTurn(int Side, NegatedCardKind Kind) : EffectStep;
/// <summary>The current Battle Phase ends now (The Unhappy Maiden, native opcode 0x37); nothing happens outside it.</summary>
public sealed record EndBattlePhase(int Side) : EffectStep;
/// <summary><paramref name="Side"/> cannot change its monsters' battle positions through its next turn
/// (Mesmeric Control, native 00579790 flags |3).</summary>
public sealed record LockPositionsThroughNextTurn(int Side) : EffectStep;
/// <summary><paramref name="Side"/> takes no Battle Damage for the rest of the turn (Waboku, native flag 0x16 via 00579930).</summary>
public sealed record PreventBattleDamageThisTurn(int Side) : EffectStep;

/// <summary>Until the end of the turn, the side's removals of monsters in the Graveyard from play take monsters of its
/// own field instead (Spirit Elimination; native record 0x60F read by 005709D0).</summary>
public sealed record BanishFieldInsteadOfGraveyardThisTurn(int Side) : EffectStep;
/// <summary>One more Standby Phase has passed for the monster this Equip Card is linked to; the card's
/// its change per Standby Phase applies once more. The count lives on the link, so it ends with it.</summary>
public sealed record AdvanceEquipStandby(FieldSpellTrap Equip) : EffectStep;

/// <summary>
/// Roll one six-sided die over the source's zone (the native dice bank). The die lands
/// before any later step runs; then <see cref="Face"/> holds the result (1-6).
/// </summary>
public sealed record RollDie(int Side) : EffectStep
{
    public int Face { get; internal set; }
}

/// <summary>Pick one of <paramref name="Count"/> options at random (no animation); <see cref="Index"/> is 0-based.</summary>
/// <summary>
/// The source card forbids the declared card (Prohibition, native type-9 record 005747E0 at activation): while the source
/// is face-up and active, cards equivalent to <see cref="Resource"/> cannot be summoned, Set as monsters, activated,
/// change position or attack (0056B440). With <see cref="ExemptFieldCopies"/> (resolution, 0059D370), every equivalent
/// card on either field now, face-down included, and each face-up one in a Deck, stays exempt while it is on the field.
/// </summary>
public sealed record ProhibitCardName(ushort Resource, bool ExemptFieldCopies) : EffectStep;

public sealed record PickAtRandom(int Count) : EffectStep
{
    public int Index { get; internal set; }
}

/// <summary>
/// <paramref name="Side"/> calls Heads or Tails (pauses; native dlg 0x38), then one coin is tossed
/// over the source's zone (native coin bank 0xE0). After it lands, <see cref="CalledRight"/> holds
/// whether the call was right.
/// </summary>
public sealed record CallCoinToss(int Side) : EffectStep
{
    public bool CalledRight { get; internal set; }
}

/// <summary>Toss <paramref name="Count"/> coins with no call over the source's zone (native coin bank 0xE1 for 3,
/// as Barrel Dragon 005871A0); <see cref="Heads"/> is how many landed heads.</summary>
public sealed record TossCoins(int Side, int Count) : EffectStep
{
    public int Heads { get; internal set; }
}

/// <summary>
/// Ask <paramref name="Side"/> whether to pay <paramref name="Amount"/> Life Points (pauses).
/// Not offered when the payment would leave them at 0 or less; see <see cref="Accepted"/>.
/// </summary>
public sealed record OfferToPayLifePoints(int Side, int Amount) : EffectStep
{
    public bool Accepted { get; internal set; }
}

/// <summary>Special Summon this card from the Graveyard in face-up Defense at its owner's next Standby Phase.</summary>
public sealed record ReviveAtNextStandby(int Side) : EffectStep
{
    /// <summary>Life Points paid when the revival happens (the Standby Phase), not when it is declared (Revival Jam, chainlink 377-416).</summary>
    public int Cost { get; init; }
}

/// <summary>Ask <paramref name="Side"/> "Activate the effect of [card]?" (pauses); see <see cref="Accepted"/>.</summary>
/// <summary>Show <see cref="Side"/> a card's native text with OK (005BF800 without a window type), then go on.</summary>
public sealed record Announce(int Side, string Text) : EffectStep;

public sealed record Confirm(int Side) : EffectStep
{
    public bool Accepted { get; internal set; }

    /// <summary>The native question, when it is not "Activate the effect of [card]?" (dlg 0xFA).</summary>
    public string? Question { get; init; }

    /// <summary>The CPU's answer (the native CPU often skips an optional part).</summary>
    public bool CpuAccepts { get; init; } = true;

    /// <summary>Asked only while a monster on the field passes this filter when the step runs; otherwise declined without a
    /// question (Beast of Gilfer shown used after a Dark Hole that left no monster: exodia k5fSE9 757, 0x72 and nothing else).</summary>
    public Func<FieldMonster, bool>? NeedsMonster { get; init; }
}

/// <summary>
/// <see cref="Chooser"/> picks one of <see cref="Count"/> options listed on the last lines of <see cref="Text"/> (the native
/// window type 3, 0043FD20: one button per option line, no cancel). <see cref="Chosen"/> is the 0-based option; the CPU takes
/// <see cref="CpuOption"/>.
/// </summary>
public sealed record ChooseOption(int Chooser, string Text, int Count) : EffectStep
{
    public int CpuOption { get; init; }

    /// <summary>The option the window's cancel (right button) gives; null: no cancel (native default answer -1).</summary>
    public int? CancelOption { get; init; }

    /// <summary>Keep the choice on the source card while it stays on the field (<see cref="EquippedView.Option"/>).</summary>
    public bool Remember { get; init; }
    public int Chosen { get; internal set; }
}

/// <summary>Set a Spell/Trap from its owner's hand on their field (by an effect, in any phase).</summary>
public sealed record SetFromHand(ZoneCard Card) : EffectStep;

/// <summary>Return a monster on the field to its owner's hand.</summary>
public sealed record ReturnToHand(FieldMonster Monster) : EffectStep;

/// <summary>Discard a player's whole hand.</summary>
public sealed record DiscardHand(int Side) : EffectStep;

/// <summary>Return a player's whole hand to the bottom of their Deck, one card at a time (Monster Recovery);
/// <see cref="Count"/> is how many cards it held.</summary>
public sealed record ReturnHandToDeck(int Side) : EffectStep
{
    public int Count { get; internal set; }
}

/// <summary>Send the top <paramref name="Count"/> cards of a Deck to the Graveyard.</summary>
public sealed record MillDeck(int Side, int Count) : EffectStep;

/// <summary>Remove from play the top cards of a Deck / random cards from a hand.</summary>
public sealed record BanishTopOfDeck(int Side, int Count) : EffectStep;
public sealed record BanishRandomFromHand(int Side, int Count) : EffectStep;
/// <summary>Discard <paramref name="Count"/> cards picked at random from <paramref name="Side"/>'s hand.</summary>
public sealed record DiscardRandomFromHand(int Side, int Count) : EffectStep;

/// <summary>Take 1 random card from a player's hand, keep it face-down outside the field, and return it to that hand in
/// the Standby Phase of that player's <paramref name="ReturnOnTurn"/>-th turn (counting the current one when it is theirs).</summary>
public sealed record SetAsideRandomFromHand(int Side, int ReturnOnTurn) : EffectStep;
/// <summary>Put a card from a hand on its owner's Deck (shuffle with <see cref="ShuffleDeck"/>).</summary>
public sealed record ReturnHandCardToDeck(ZoneCard Card) : EffectStep;

/// <summary>Put a Graveyard card on the top or at the bottom of its owner's Deck, without shuffling.</summary>
public sealed record PutInDeck(ZoneCard Card, bool OnTop) : EffectStep;

/// <summary>Draw cards, then discard those of them that match (all players see them).</summary>
public sealed record DrawAndDiscard(int Side, int Count, Func<CardInfo, bool> DiscardIf) : EffectStep;

/// <summary>Return a monster on the field to its owner's Deck. <see cref="Owner"/> and
/// <see cref="ToMainDeck"/> are known as soon as the step is yielded.</summary>
public sealed record ReturnToDeck(FieldMonster Monster) : EffectStep
{
    /// <summary>Put it in the other player's Deck instead (Parasite Paracide).</summary>
    public bool ToOpponentDeck { get; init; }
    /// <summary>It lies face-up in the Deck (Parasite Paracide): the Deck pile shows it while it is on top.</summary>
    public bool FaceUp { get; init; }
    public int Owner { get; internal set; }
    public bool ToMainDeck { get; internal set; }
}

/// <summary>
/// Pick up cards from the top of a Deck until <paramref name="Monsters"/> monsters were found
/// (or the Deck ends). Those matching <paramref name="SummonIf"/> are Special Summoned in
/// face-down Defense while zones remain; every other picked card goes to the Graveyard.
/// </summary>
public sealed record ExcavateUntilMonsters(int Side, int Monsters, Func<CardInfo, bool> SummonIf) : EffectStep;

/// <summary>The first <paramref name="Count"/> empty Monster Card Zones of a side, in the order the game fills them for
/// summons, cannot be used while the source stays face-up (Ground Collapse). Nobody picks them.</summary>
public sealed record BlockFreeMonsterZones(int Side, int Count) : EffectStep;

/// <summary><see cref="Chooser"/> points at a free Monster Card Zone of either side (Ground Collapse, 00596D70). The CPU, or an answer
/// without a zone, takes the first one: the other side's before its own, left to right.</summary>
public sealed record ChooseFreeMonsterZone(int Chooser) : EffectStep
{
    /// <summary>The native text a human is shown with OK before picking.</summary>
    public string? Prompt { get; init; }

    /// <summary>A zone already picked, which is not offered again.</summary>
    public (int Side, int Slot)? Except { get; init; }
    public (int Side, int Slot)? Chosen { get; internal set; }
}

/// <summary>These free Monster Card Zones cannot be used while the executing card stays face-up.</summary>
public sealed record BlockMonsterZones(IReadOnlyList<(int Side, int Slot)> Zones) : EffectStep;

/// <summary>For the rest of this turn its owner may use, once, what the executing card left (<see cref="CardBehavior.CanUseFromPile"/>,
/// <see cref="CardBehavior.OnUsedFromPile"/>) by activating their own <see cref="Pile"/>, the Deck or the Graveyard. Native: a mark on the
/// player (00579790) that the pile's menu reads (0059FF90, table 005EFA44).</summary>
public sealed record WaitInPile(CardZone Pile) : EffectStep;

/// <summary>The given Monster Card Zones cannot be used while the source card stays face-up on the field.</summary>
/// <summary>Special Summon the first card with <paramref name="ResourceId"/> from a Deck to the first free zone (no selection
/// window). With <paramref name="ProbeOnly"/> nothing moves: <see cref="Available"/> says whether a copy and a free zone exist
/// now (Giant Germ, Nimble Momonga).</summary>
public sealed record SummonSameNameFromDeck(int Side, ushort ResourceId, bool FaceDownDefense) : EffectStep
{
    public bool ProbeOnly { get; init; }
    public bool Available { get; internal set; }
    public bool Summoned { get; internal set; }
}

/// <summary>A card of <paramref name="Side"/>'s hand is picked at random and shown (native 0x21/0x08, then the card face; Inspection).
/// Nothing happens when that hand is empty.</summary>
public sealed record LookAtRandomHandCard(int Side) : EffectStep;

/// <summary>Destroy (send to the Graveyard) every monster in a hand whose ATK is at least <paramref name="MinAttack"/> (Crush Card).</summary>
public sealed record DestroyHandMonsters(int Side, int MinAttack) : EffectStep;

/// <summary>For that player's next <paramref name="Turns"/> turns, every card drawn is checked and a monster with ATK of at least
/// <paramref name="MinAttack"/> is destroyed; the hand is shuffled after each check (Crush Card).</summary>
public sealed record WatchDraws(int Side, int Turns, int MinAttack) : EffectStep;

/// <summary>The chooser picks a Monster Type for the source card (DNA Surgery, The Regulation of Tribe), kept on the card
/// (<see cref="EffectContext.ChosenMonsterType"/>; <see cref="FieldRule.TreatMonstersAsType"/> uses it). Native request
/// (handler 005A9870): the human gets dlg 0xF1 and the type-4 window (00441C90, twenty Type icons). The CPU takes the
/// Type of the first of <see cref="CpuOwnedPicks"/> it owns (005B0540: hand or field; later entries win), or with
/// <see cref="CpuOpponentsStrongest"/> the Type of the opponent's strongest face-up monster (005B0090); otherwise none.</summary>
public sealed record ChooseFieldMonsterType(int Chooser) : EffectStep
{
    /// <summary>(resource ID, Type) pairs checked in order; a later owned entry replaces an earlier one.</summary>
    public IReadOnlyList<(int ResourceId, int Type)> CpuOwnedPicks { get; init; } = [];
    public bool CpuOpponentsStrongest { get; init; }
}

/// <summary><paramref name="Chooser"/> picks <paramref name="Count"/> Attributes among <paramref name="Mask"/> (bit n =
/// <see cref="CardAttribute"/> n + 1). Native request kind 10 (005BCF80 → handler 005A99C0): the human gets dlg 0xF2 and
/// the type-5 window (00442640, six Attribute icons); the CPU takes the Attributes of the opponent's monsters first, then
/// random ones. <see cref="Chosen"/> is the picked mask.</summary>
public sealed record ChooseAttributes(int Chooser, int Count, int Mask) : EffectStep
{
    public const int All = 0x3F;
    public int Chosen { get; internal set; }

    /// <summary>The pick is stored on this Equip Card: the monster it equips is treated as that Attribute while the link
    /// lasts (Scroll of Bewitchment, native 00592A50 with the lowest picked bit + 1).</summary>
    public bool Remember { get; init; }

    public static int Bit(CardAttribute attribute) => attribute == CardAttribute.None ? 0 : 1 << ((int)attribute - 1);
    public static CardAttribute Lowest(int mask) =>
        mask == 0 ? CardAttribute.None : (CardAttribute)(System.Numerics.BitOperations.TrailingZeroCount(mask) + 1);
}

/// <summary>Shuffle the zones of a player's face-down monsters (native 0xAE); nothing happens with fewer than two.</summary>
public sealed record ShuffleFaceDownMonsters(int Side) : EffectStep;

/// <summary>Shuffle a player's hand (native 0xC6): the opponent cannot track positions.</summary>
public sealed record ShuffleHand(int Side) : EffectStep;
/// <summary>A pause of <paramref name="Updates"/> native updates with no effect on the rules (native 0xF1, 0040BA20,
/// which waits for the high word of its command), e.g. Cyber Jar's pause before it picks up cards.</summary>
public sealed record Pause(int Side, int Updates) : EffectStep;

/// <summary>Pick up (not Draw) the top card of a Deck: no draw event. A card for which <paramref name="SummonIf"/> holds,
/// with a free monster zone, is left on the Deck for the effect to Special Summon (<see cref="Candidate"/>); any other
/// goes to the hand (native 0x61 record, no Solemn Wishes). Cyber Jar.</summary>
public sealed record PickUpTopCard(int Side, Func<CardInfo, bool> SummonIf) : EffectStep
{
    /// <summary>Set by the duel: the picked card still on top of the Deck, to be summoned; null when it went to the hand.</summary>
    public ZoneCard? Candidate { get; set; }
}

/// <summary>The target cannot attack while the source stays on the field (or face-up).</summary>
public sealed record PreventAttack(FieldMonster Target, bool WhileSourceFaceUp) : EffectStep;

/// <summary>
/// Link the monster to the source card: its ATK is halved, after every other change, while
/// the source stays face-up on the field (native link type 6 counted by 0056D740/0056DD30).
/// </summary>
public sealed record HalveAttack(FieldMonster Target) : EffectStep;

/// <summary>Damage to both players at once; the duel result is checked after both (a draw if both reach 0).</summary>
public sealed record SimultaneousDamage(int FirstSide, int FirstAmount, int SecondSide, int SecondAmount) : EffectStep;

/// <summary>Lose Life Points (a cost or a penalty, not damage).</summary>
public sealed record LoseLifePoints(int Side, int Amount) : EffectStep;

/// <summary>Change a monster's ATK/DEF, until the end of the turn or while it stays on the field.</summary>
public sealed record ChangeStats(FieldMonster Monster, int Attack, int Defense, bool UntilEndOfTurn) : EffectStep
{
    /// <summary>Lasts through the End Phase of the next turn (the opponent's, when used in the owner's turn);
    /// <see cref="UntilEndOfTurn"/> must be false.</summary>
    public bool UntilEndOfOpponentNextTurn { get; init; }
}

/// <summary>Switch a face-up monster between Attack and Defense Position.</summary>
public sealed record ChangePosition(FieldMonster Monster) : EffectStep
{
    /// <summary>The monster must keep this position for the rest of the turn.</summary>
    public bool LocksForTurn { get; init; }
}

/// <summary>Move a monster to the first free Monster Zone of <paramref name="Side"/>; it returns
/// to its previous controller at the end of this turn.</summary>
public sealed record TakeControlUntilEndOfTurn(FieldMonster Monster, int Side) : EffectStep
{
    /// <summary>It goes back at the end of a turn this many turns later.</summary>
    public int TurnsLater { get; init; }

    /// <summary>It goes back when the Battle Phase ends (Magic-Arm Shield).</summary>
    public bool ReturnsAfterBattle { get; init; }
}

/// <summary>Move a monster to the first free Monster Zone of <paramref name="Side"/> for good.</summary>
public sealed record GiveControl(FieldMonster Monster, int Side) : EffectStep;

/// <summary>The executing card, in its owner's Graveyard, runs <see cref="CardBehavior.OnEndPhaseInGraveyard"/> in this
/// turn's End Phase while it is still there (Dark Necrofear: native end-of-turn record type 0xB, 00579790 / 005A4E00).</summary>
public sealed record ActAtEndPhaseInGraveyard : EffectStep;

/// <summary>The monster is destroyed in the End Phase of this turn, if it is still on the field.</summary>
public sealed record DestroyAtEndOfTurn(FieldMonster Monster) : EffectStep
{
    /// <summary>The End Phase this many turns after the current one (0: this turn's).</summary>
    public int TurnsLater { get; init; }
}
/// <summary>The monster cannot attack during its controller's next turn (Electric Lizard).</summary>
public sealed record BarAttackNextTurn(FieldMonster Monster) : EffectStep;
/// <summary>Add one counter to the monster; its counters are lost when it leaves the field.</summary>
public sealed record AddCounter(FieldMonster Monster) : EffectStep;
/// <summary>Add one counter to a face-up Spell/Trap, e.g. the turn count of Swords of Revealing Light.</summary>
public sealed record AddSpellTrapCounter(FieldSpellTrap Card) : EffectStep;

/// <summary>Negate the attack being declared (it does not resolve); optionally end the Battle Phase.</summary>
/// <summary>The attack being answered now aims at <paramref name="Target"/> instead (Shift, Magic-Arm Shield).
/// Only in an attack response; the battle is then calculated against the new target.</summary>
public sealed record RedirectAttack(FieldMonster Target) : EffectStep;

/// <summary>The attack being answered is made by <paramref name="NewAttacker"/> instead, against the same target (Dark Spirit of
/// the Silent): the first attacker's attack ends and the new one counts as having attacked. Only in an attack response.</summary>
public sealed record ReplaceAttacker(FieldMonster NewAttacker) : EffectStep;

/// <summary>Remove the monster from play until its controller's next Standby Phase, keeping its Monster Card Zone in use;
/// it then returns to that zone in the same position (Dimensionhole).</summary>
public sealed record BanishUntilNextStandby(FieldMonster Monster) : EffectStep;

/// <summary>Link the resolving face-up Spell/Trap to another face-up Spell/Trap (Mask of Dispel): the linked card is
/// <see cref="EffectContext.LinkedSpellTrap"/> afterwards, and the source is destroyed when it leaves the field.</summary>
public sealed record LinkSelfToSpellTrap(FieldSpellTrap Target) : EffectStep;

/// <summary>For the rest of the turn, <paramref name="Side"/> may offer this opponent's monster as one Tribute for a
/// Normal Summon or Set (Soul Exchange).</summary>
public sealed record AllowTributeOf(int Side, FieldMonster Monster) : EffectStep;

/// <summary>A Spell about to act on the one monster it designated: if that monster is a face-down card that cancels
/// such Spells (<see cref="CardBehavior.CancelsDesignatingSpells"/>), it turns face-up in Defense Position and
/// <see cref="Cancelled"/> is set; the Spell then does nothing more.</summary>
public sealed record SpellShield(FieldMonster Monster) : EffectStep
{
    public bool Cancelled { get; internal set; }
}

/// <summary>When the battle under way is over, after its damage and its FLIP, this monster is destroyed if both combatants are still there.</summary>
public sealed record DestroyAfterBattle(FieldMonster Monster) : EffectStep;

/// <summary>The attacker's ATK counts as 0 in the battle under way; the monster itself keeps it.</summary>
public sealed record AttackerFightsWithoutAttack : EffectStep;

public sealed record NegateCurrentAttack(bool EndBattlePhase = false) : EffectStep;
