namespace Joey.Cards;

// "When you play this card, declare the name of 1 card. As long as this card remains on the field, the declared card
// cannot be played. The cards which are already on the field before this card's activation are excluded."
// Native (RE/docs/evidence/c17-prohibition.txt): target preparation 00595F20 declares at activation. A human player sees
// dlg 0x91, the type window 0x104 (Monster/Spell/Trap; 0x105 Normal/Effect/Fusion-Ritual for monsters) and the card
// list of that type (modes 0x2A-0x2E); the CPU declares a random card of the opponent's hand (005BDDB0), or Monster
// Reborn (0x3F0) when that hand is empty. The type-9 record (005747E0) holds the name; the primary 0058C430 -> 0059D370
// exempts the copies on the field when it resolves. 0056B440 is the check the rules consult.
[CardId(1162)]
public sealed class Prohibition : SpellCard
{
    private const ushort MonsterReborn = 1008;

    public override bool StaysFaceUpAfterResolving => true;

    public override bool CpuWantsToActivate(EffectContext ctx) => true;

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        // The CPU's pick, made first so its answers to the windows below lead to it.
        var hand = ctx.Board.HandCards(ctx.Opponent);
        var random = new PickAtRandom(hand.Count).OnActivation();
        yield return random;
        CardInfo? cpuCard = hand.Count > 0 ? hand[Math.Clamp(random.Index, 0, hand.Count - 1)] : null;
        int cpuType = cpuCard is null ? 1 : cpuCard.IsMonster ? 0 : cpuCard.IsTrap ? 2 : 1;
        var type = new ChooseOption(ctx.Owner, "Select card type.\n\n  Monster Cards\n  Spell Cards\n  Trap Cards", 3)
            { CpuOption = cpuType }.OnActivation();
        yield return type;
        Func<CardInfo, bool> listed = type.Chosen switch
        {
            1 => card => !card.IsMonster && !card.IsTrap,
            2 => card => card.IsTrap,
            _ => card => card.IsMonster,
        };
        if (type.Chosen == 0)
        {
            int cpuKind = cpuCard?.Kind switch { MonsterKind.Effect => 1, MonsterKind.Fusion or MonsterKind.Ritual => 2, _ => 0 };
            var kind = new ChooseOption(ctx.Owner,
                "Select card type.\n\n  Normal Monsters\n  Effect Monsters\n  Fusion/Ritual Monsters", 3) { CpuOption = cpuKind }.OnActivation();
            yield return kind;
            listed = kind.Chosen switch
            {
                1 => card => card.IsMonster && card.Kind == MonsterKind.Effect,
                2 => card => card.IsMonster && card.Kind is MonsterKind.Fusion or MonsterKind.Ritual,
                _ => card => card.IsMonster && card.Kind is not (MonsterKind.Effect or MonsterKind.Fusion or MonsterKind.Ritual),
            };
        }
        ushort cpuId = cpuCard?.Id ?? MonsterReborn;
        var declared = new ChooseFromZone(ctx.Owner, ctx.Owner, CardZone.Catalog, listed, 1, 1, card => card.Id == cpuId ? 1 : 0)
            { Prompt = "Designate the card that you wish to forbid from play." }.OnActivation();
        yield return declared;
        if (declared.Chosen.Count == 0) yield break;
        ushort name = declared.Chosen[0].Card.Id;
        yield return new ProhibitCardName(name, ExemptFieldCopies: false).OnActivation();
        yield return new ProhibitCardName(name, ExemptFieldCopies: true);
    }
}
