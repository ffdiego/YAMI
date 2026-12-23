using Joey.Cards;
using Joey.Core;

namespace Joey.AI;

/// <summary>
/// What Joey picks inside an effect: a target on the field (005B3FA0), a card of a list (005AF600), a discard from his hand
/// (005AF370) and a card of the opponent's hand (005B0420). Where the original draws at random (its last resort, and the only
/// rule of <see cref="AtRandom"/>), null leaves the choice to the card's own hint. Evidence: RE/docs/research/ai-picks-2026-12-22.md.
/// </summary>
public sealed class NativeCpuPicks(Duel duel, int side)
{
    private const ushort MonsterReborn = 1008, CallOfTheHaunted = 1095, PrematureBurial = 1160, SinisterSerpent = 474, CyberJar = 1106;

    private readonly int enemy = 1 - side;

    /// <summary>005B3EF0 for these cards: Joey shuffles the legal targets, the opponent's side first.</summary>
    private static bool AtRandom(ushort card) => card is 319 or 579 or 990 or 1004 or 1072 or 1074 or 1157 or 1158 or 1248 or 1316 or 1319 or 1330 or 1337 or 1417 or 1428 or 1527 or 1545 or 1546;

    // ---- A target on the field ----

    public CardTarget? OnField(PendingCardChoice choice)
    {
        CardTarget? Target(int player, Func<int, bool> at) => Enumerable.Range(0, 5).Where(at).Select(z => Option(player, z)).FirstOrDefault(option => option is not null)?.Target;
        CardChoiceOption? Option(int player, int zone) => choice.Options.FirstOrDefault(option => option.Target.Side == player && option.Monster?.Slot == zone);
        // 005B3D80, the first of the best.
        CardTarget? Best(int player, Func<int, int> value) => Enumerable.Range(0, 5).Where(z => Option(player, z) is not null)
            .OrderByDescending(value).Select(z => (int?)z).FirstOrDefault() is { } best ? Option(player, best)!.Target : null;
        int Strongest(int player, int zone) => Math.Max(duel.AttackValue(player, zone), duel.DefenseValue(player, zone));
        switch (choice.Source.Id)
        {
            // The highest of ATK and DEF, Set monsters included; with none there, his own lowest.
            case 499 or 500 or 540 or 640 or 684 or 1023 or 1027 or 1068 or 1211 or 1220 or 1255 or 1301 or 1451 or 1514 or 1517 or 1519:
                return Best(enemy, z => Strongest(enemy, z)) ?? Best(side, z => -Strongest(side, z));
            case 94 or 119 or 729 or 730 or 742 or 1332 or 1334: // the highest ATK
                return Best(enemy, z => duel.AttackValue(enemy, z));
            case 939: // Ring of Destruction
                return Best(enemy, z => duel.AttackValue(enemy, z)) ?? Best(side, z => duel.AttackValue(side, z));
            case 1246: // Copycat: the printed ATK
                return Best(enemy, z => duel.Monsters[enemy, z]!.Attack);
            case 1043: // Block Attack: the first he cannot beat now, but could in Defense Position
                int mine = Enumerable.Range(0, 5).Where(z => duel.Monsters[side, z] is not null && !duel.DefensePosition[side, z]).Select(z => duel.AttackValue(side, z)).Append(0).Max();
                return Target(enemy, z => duel.AttackValue(enemy, z) >= mine && duel.DefenseValue(enemy, z) < mine);
            case 601: // 00594200, Penguin Soldier: itself while it is there, then the opponent's strongest as Joey sees them
                return choice.Options.FirstOrDefault(option => option.Target.Side == side && option.Monster?.Card.Id == 601 && !option.Monster.FaceDown)?.Target ??
                    Best(enemy, z => Seen(z));
            case 744 or 511: // 005AED60, a Tribute of Panther Warrior or Cannon Soldier
                return new NativeCpuSummons(duel, side).LeastValuable(z => Option(side, z) is not null) is >= 0 and var offered ? Option(side, offered)!.Target : null;
            case 83 or 223 or 468 or 1009 or 1079 or 1094 or 1134 or 1135 or 1539:
                return SpellTrap(choice);
            default:
                return null;
        }
    }

    private int Seen(int zone) => duel.MonsterFaceDown[enemy, zone] ? duel.Monsters[enemy, zone]!.Level <= 4 ? 1000 : 1900
        : Math.Max(duel.AttackValue(enemy, zone), duel.DefenseValue(enemy, zone));

    /// <summary>005B415D, Mystical Space Typhoon and the like, by zone: a Field, Equip or Continuous card in use, any other face-up
    /// card, then a Set card that could not be used in answer: it came this turn, or it is a Normal Spell.</summary>
    private CardTarget? SpellTrap(PendingCardChoice choice)
    {
        var theirs = choice.Options.Where(option => option.Target.Side == enemy && option.SpellTrap is not null).OrderBy(option => option.SpellTrap!.IsFieldSpell ? 5 : option.SpellTrap.Slot).ToArray();
        return (theirs.FirstOrDefault(option => option.SpellTrap is { FaceDown: false, Card.SpellSubtype: >= 2 and <= 4 }) ??
            theirs.FirstOrDefault(option => !option.SpellTrap!.FaceDown) ??
            theirs.FirstOrDefault(option => duel.PlacedThisTurn(enemy, option.SpellTrap!.IsFieldSpell ? 5 : option.SpellTrap.Slot) || option.SpellTrap!.Card is { IsTrap: false, SpellSubtype: not 5 }))?.Target;
    }

    // ---- Cards of a list ----

    /// <summary>The picks, as source indices, for as many as are asked; null where the original has no rule of its own.</summary>
    public IReadOnlyList<int>? FromList(PendingCardSelection list, int count)
    {
        Func<IReadOnlyList<CardSelectionCandidate>, CardSelectionCandidate?> pick;
        if (list.Source == CardSelectionSource.Hand && list.SourceSide == enemy) pick = FromOpponentHand;
        else if (FromOwnHand(list)) pick = Discard;
        else if (list.Source is CardSelectionSource.Deck or CardSelectionSource.Graveyard && !list.HandAndDeck) pick = left => FromPile(list.EffectResourceId, left);
        else return null;
        var left = list.EligibleCards.ToList();
        var picks = new List<int>();
        while (picks.Count < count && left.Count > 0)
        {
            if (pick(left) is not { } next) return null;
            picks.Add(next.SourceIndex);
            left.Remove(next);
        }
        return picks;
    }

    private static bool FromOwnHand(PendingCardSelection list) => list.Source == CardSelectionSource.Hand && (list.Discards || list.EffectResourceId == 1071); // Delinquent Duo

    /// <summary>The original would draw this pick at random: a target of <see cref="AtRandom"/>, or a discard from a hand he would rather keep.</summary>
    public static bool Drawn(Duel duel) => duel.PendingCardChoice is { } choice && AtRandom(choice.Source.Id) ||
        duel.PendingCardSelection is { } list && FromOwnHand(list) && new NativeCpuPicks(duel, list.Owner).FromList(list, 1) is null;

    // 005AF600.
    private CardSelectionCandidate? FromPile(ushort effect, IReadOnlyList<CardSelectionCandidate> left)
    {
        // 005B0540: with Exodia the Forbidden One in his Deck, hand or Graveyard, Sangan and Witch of the Black Forest look for the pieces.
        if (effect is 47 or 573 && duel.DeckSnapshot(side).Concat(duel.HandFor(side)).Concat(duel.Graveyard(side)).Any(card => card.Id == 20))
            for (ushort piece = 16; piece <= 20; piece++)
                if (left.FirstOrDefault(option => option.Card.Id == piece) is { } part) return part;
        if (effect is 101 or 427) // Mask of Darkness, Magician of Faith
            foreach (ushort wanted in PowerCards)
                if (left.FirstOrDefault(option => option.Card.Id == wanted) is { } power) return power;
        if (effect is >= 1514 and <= 1519 or 1532) return left.MinBy(option => Highest(option.Card)); // removed from play as a cost
        if (effect is not (CallOfTheHaunted or PrematureBurial))
        {
            var row = Enumerable.Range(0, 5).Where(z => duel.Monsters[enemy, z] is not null).ToArray();
            int attack = row.Select(z => duel.AttackValue(enemy, z)).Append(0).Max(), defense = row.Select(z => duel.DefenseValue(enemy, z)).Append(0).Max();
            if (left.Where(option => Highest(option.Card) > 0 && (attack <= option.Card.Attack || defense < option.Card.Attack || attack <= option.Card.Defense))
                .MaxBy(option => Highest(option.Card)) is { } standsUp) return standsUp;
        }
        return left.Where(option => option.Card.IsMonster && option.Card.Attack > 0).MaxBy(option => option.Card.Attack);
    }

    private static int Highest(Card card) => card.IsMonster ? Math.Max(card.Attack, card.Defense) : 0;

    /// <summary>005EFAF4, in order.</summary>
    private static readonly ushort[] PowerCards = [336, 335, 1027, 1010, 671, 1008, 1068, 968, 1056, 1029, 1030, 347, 1061, 1070, 1071, 1077, 1160, 1154, 939, 1033];

    // ---- Discards ----

    /// <summary>The card he discards at the end of his turn, or -1.</summary>
    public int EndDiscard() => Discard([.. duel.HandFor(side).Select((card, index) => new CardSelectionCandidate(index, card))])?.SourceIndex ?? -1;

    // 005AF370.
    private CardSelectionCandidate? Discard(IReadOnlyList<CardSelectionCandidate> left)
    {
        // With a way to bring it back, his strongest monster of Level 5 or more, or the strongest one (005AF1D0).
        if (MayRevive && Enumerable.Range(0, 5).Any(z => duel.ZoneFree(side, z)))
        {
            var bodies = left.Where(option => option.Card.IsMonster && !NormalSummonRules.RequiresSpecialSummon(option.Card) && !Kept(option.Card)).ToArray();
            if ((bodies.Where(option => option.Card.Level > 4).MaxBy(option => option.Card.Attack) ?? bodies.MaxBy(option => option.Card.Attack)) is { } strongest) return strongest;
        }
        if (left.FirstOrDefault(option => option.Card.Id == SinisterSerpent) is { } serpent) return serpent;
        // 005AEF60: the weakest Normal Monster, the weakest monster, then any card he does not keep.
        var spare = left.Where(option => !Kept(option.Card)).ToArray();
        return spare.Where(option => MonsterSubtypeCatalog.Kind(option.Card.Id) == MonsterKind.Normal && option.Card.IsMonster).MinBy(option => Value(option.Card)) ??
            spare.Where(option => option.Card.IsMonster).MinBy(option => Value(option.Card)) ?? spare.FirstOrDefault();
        static int Value(Card card) => card.Attack + card.Defense;
    }

    private bool MayRevive => duel.HandFor(side).Any(card => card.Id is MonsterReborn or PrematureBurial) ||
        Enumerable.Range(0, 5).Any(z => duel.Spells[side, z]?.Id == CallOfTheHaunted && duel.SpellFaceDown[side, z] && !duel.PlacedThisTurn(side, z)) &&
        duel.Graveyard(side).Any(card => card.IsMonster);

    /// <summary>005AE3E0(1): the cards he does not give up.</summary>
    private bool Kept(Card card) => card.Id is >= 16 and <= 20 or 47 or 573 or 335 or 336 or 347 or 671 or 730 or 954 or 1008 or 1010 or 1027 or 1029 or 1030 or 1056 or 1061 or 1068 ||
        card.Id == CyberJar && new NativeCpuField(duel, side).Balance > 0;

    // ---- The opponent's hand (Confiscation, The Forceful Sentry, Exchange) ----

    // 005B0420: the first card of the Limited list (005EFBCC), then the first of 005EFB1C.
    private static CardSelectionCandidate? FromOpponentHand(IReadOnlyList<CardSelectionCandidate> left) =>
        left.FirstOrDefault(option => Limited.Contains(option.Card.Id)) ??
        StrongCards.Select(wanted => left.FirstOrDefault(option => option.Card.Id == wanted)).FirstOrDefault(found => found is not null);

    /// <summary>The same function asked whether that hand holds any of them. Joey looks at the opponent's cards for it, as the original
    /// does (maintainer, 22/12/2026).</summary>
    internal static bool HoldsStrongCard(Duel duel, int player) => duel.HandFor(player).Any(card => Limited.Contains(card.Id) || StrongCards.Contains(card.Id));

    private static readonly ushort[] Limited = [1106, 1071, 1081, 1027, 336, 671, 1154, 474, 47, 573, 751, 20, 17, 19, 16, 18, 1070, 1061, 1077, 1068, 1010, 1008, 1449, 1221,
        968, 1065, 1160, 347, 335, 1450, 1056, 1150, 939, 1214, 1095, 1163, 590, 1157];
    private static readonly ushort[] StrongCards = [1027, 1056, 336, 1008, 1068, 751, 335, 671, 1010, 601, 500, 427, 1049, 561, 540, 1033, 1154, 1029, 1030, 531, 837, 21, 798, 573, 47];
}
