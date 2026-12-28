namespace YAMI.Cards;

// "You can activate this card during your opponent's Battle Phase. Take 2 non-Monster Cards from your Deck and select 1
// of your Monster Cards on the field, then shuffle your Deck. Shuffle the 3 selected cards and Set them on the field in
// face-down Defense Position. The 2 cards selected from your Deck are treated as monsters (ATK 0/DEF 0) and are destroyed
// at the end of the Battle Phase."
// Native (RE/docs/evidence/c06-magical-hats.txt, c06-magical-hats-2.txt; capture
// RE/docs/research/c06-magical-hats-capture-2026-12-21.md): availability 00581130 = the opponent's Battle Phase, 2 free
// Monster Zones, 2 non-monsters in the Deck, Special Summons allowed (00570B40). Primary 00587A90: dlg 0x7C and the owner
// clicks one of its monsters (the CPU takes one at random), dlg 0x20 and 2 picks from the Deck list (mode 8); the monster
// turns face-down in Defense (005754A0), each Deck card is Set in the next free zone (005ADA20) with a 0x86 record type 3,
// the 3 zones are shuffled (0xAE, 00576170) and the Deck too (0x60). Under Proton the declared attack is then declared
// again by the same attacker at a zone it picks; an attacked hat is flipped, battles as 0/0 and is destroyed.
// Offered at the opponent's attack declaration (the native prompt seen in the capture).
[CardId(945)]
public sealed class MagicalHats : AttackResponseTrap
{
    private static bool NonMonster(CardInfo card) => !card.IsMonster;

    public override bool RespondsToAttack(EffectContext ctx, AttackView attack) =>
        ctx.Board.IsBattlePhase && ctx.Board.ActivePlayer == ctx.Opponent && !ctx.Board.SummonsLocked[ctx.Owner] &&
        5 - ctx.Board.MonstersOf(ctx.Owner).Count() >= 2 && ctx.Board.MonstersOf(ctx.Owner).Any(monster => !monster.IsToken) &&
        ctx.Board.DeckMatches(ctx.Owner, NonMonster) >= 2;

    public override bool CpuWantsToActivate(EffectContext ctx) => true;

    public override IEnumerable<EffectStep> OnOpponentAttack(EffectContext ctx, AttackView attack)
    {
        var hidden = ctx.ChooseMonster(monster => monster.Side == ctx.Owner && !monster.IsToken,
            monster => attack.Target is { } target && target.Side == monster.Side && target.Slot == monster.Slot ? 1 : 0) with
            { IgnoresShield = true, Prompt = "Designate one of your monsters." };
        yield return hidden;
        if (hidden.Chosen is not { } monster) yield break;
        var hats = ctx.ChooseFromDeck(NonMonster, 2, 2, _ => 0) with
            { Prompt = "Please select Spell and/or Trap card(s) from the list." };
        yield return hats;
        if (hats.Chosen.Count < 2) yield break;
        yield return ctx.TurnFaceDownDefense(monster);
        yield return ctx.SetAsHats(hats.Chosen);
        yield return ctx.ShuffleHats(monster);
        yield return ctx.ShuffleDeck(ctx.Owner);
        // The attack is declared again: the attacker's controller picks a zone among this side's monsters.
        var aim = new ChooseMonster(attack.Attacker.Side, target => target.Side == ctx.Owner, _ => 0)
            { Prompt = ChooseMonster.SilentPick };
        yield return aim;
        if (aim.Chosen is { } newTarget) yield return ctx.RedirectAttack(newTarget);
    }
}
