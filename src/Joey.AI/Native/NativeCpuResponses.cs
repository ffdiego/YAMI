using Joey.Cards;
using Joey.Core;

namespace Joey.AI;

/// <summary>
/// When Joey answers an event, an attack or a card just activated: 005B3B50 and 005B3B90 go through his lists in order and take
/// the first card he may use and wants to. Most of the time he stays quiet: a Trap is kept for the case it was made for.
/// Evidence: RE/docs/research/ai-responses-2026-12-22.md.
/// </summary>
internal sealed class NativeCpuResponses(Duel duel, PendingEffectDecision request)
{
    private const ushort FairyBox = 1424;
    private readonly int side = request.Owner, enemy = 1 - request.Owner;
    private readonly NativeCpuField field = new(duel, request.Owner);

    /// <summary>The card he activates, or null to let it pass.</summary>
    public CardTarget? Decide()
    {
        var offered = (request.Choices ?? []).Select(target => (Target: target, Card: duel.TryResolveCardTarget(target, out _, out var card) ? card : null))
            .Where(choice => choice.Card is not null && !NativeCpuWishes.WouldBeNegated(duel, side, choice.Card)).ToArray();
        var chained = request.Prompt is { Event: ActivationPromptEvent.ChainLink, ChainedTo: { } last } ? last : null;
        if (chained is not null && request.Prompt!.Actor == side && !chained.IsMonster && chained.Id != FairyBox) return null; // not onto his own card
        // 005B3655: nor a second copy of one of his already in the chain.
        if (chained is not null) offered = [.. offered.Where(choice => !duel.HasLinkInChain(side, choice.Card!.Id))];
        CardTarget? First(IReadOnlyList<NativeCpuActivations.Entry> list, Func<Card, CardTarget, bool?> wants)
        {
            foreach (var entry in list)
                foreach (var (target, card) in offered)
                    if (card!.Id == entry.Card && (entry.Always || (wants(card, target) ?? Hint(card)))) return target;
            return null;
        }
        if (chained is not null && First(NativeCpuActivations.ChainResponses, (card, target) => WantsInChain(card, target, chained)) is { } link) return link;
        if (First(NativeCpuActivations.Responses, (card, _) => Wants(card)) is { } answer) return answer;
        // Monsters that answer from the hand or the field are decided elsewhere in the original, not read yet.
        return offered.FirstOrDefault(choice => choice.Card!.IsMonster && !Listed(choice.Card.Id) && Hint(choice.Card)) is { Card: not null } monster ? monster.Target : null;
    }

    private bool Hint(Card card) => duel.CpuWantsToActivate(card, side, request.Event);

    private static bool Listed(ushort id) => NativeCpuActivations.Responses.Concat(NativeCpuActivations.ChainResponses).Any(entry => entry.Card == id);

    // ---- Events and attacks (005B3B50) ----

    private bool? Wants(Card card) => card.Id switch
    {
        650 or 945 or 960 or 685 or 990 or 1098 or 348 or 1055 or 1056 or 1099 or FairyBox or 1095 or 1245 or 1902 or 1529 or 1214 or 1317 or 1323 =>
            request.Prompt?.Event == ActivationPromptEvent.BattleDeclared && duel.AttackInWindow is { } attack && attack.Attacker.Side == enemy && AnswersAttack(card.Id, attack),
        1203 or 1204 or 1015 or 1075 or 1415 or 1016 or 1076 or 1082 or 1534 =>
            request.Prompt?.Event == ActivationPromptEvent.BattleStep && duel.AttackInWindow is { } attack && TurnsBattle(card.Id, attack), // event 0x13 only
        950 => TimeMachine(), // 005B1C30
        1301 => field.EnemyCount > 0, // 005B1D30, Michizure
        1179 => duel.Life[side] <= 1000 || request.Event?.Amount >= 1500 || HasFaceUp(1434), // 005B1E00, Sebek's Blessing; Fire Princess
        969 => EnemySummoned is { FaceDown: false, Attack: <= 2000 } summoned && duel.DeckSnapshot(enemy).Any(other => other.Id == summoned.Card.Id), // 005B2310, Chain Destruction reads the Deck
        1425 => request.Prompt?.Actor != side && field.Balance < 0, // 005B2450, Torrential Tribute
        // 005B1F10, Mystical Space Typhoon and Dust Tornado: at the end of the turn, a card that reached the opponent's
        // side in it, Set or not (demo duel 1797925949 #476: the Blast Sphere just equipped).
        1079 or 1094 => request.Prompt?.Event == ActivationPromptEvent.TurnEnding && Enumerable.Range(0, 6).Any(z => duel.PlacedThisTurn(enemy, z)),
        1447 or 1090 => duel.ActivePlayer == side, // 005B2620, Jar of Greed, Time Seal
        1418 => duel.ActivePlayer == enemy, // 005B1B50, Mask of Restrict
        1097 => EnemyFaceUp.Select(z => duel.BattleProspectOf(enemy, z).Stats.AttributeCode).Distinct().Count() > 1, // 005B1D60, Earthshaker
        // 005B1E50, The Regulation of Tribe: the opponent's Draw Phase.
        1146 => duel.ActivePlayer == enemy && request.Prompt?.Event == ActivationPromptEvent.CardsDrawn && request.Event?.DuringDrawPhase == true &&
            field.Balance <= 0 && EnemyFaceUp.Any(z => !duel.DefensePosition[enemy, z]),
        1536 => field.EnemyCount > field.OwnCount, // 005B1EB0, Blind Destruction
        939 => RingOfDestruction(), // 005B1F70
        1032 => field.EnemyCount * 500 >= duel.Life[enemy] || field.EnemyCount > 1, // 005B2090, Just Desserts
        1092 => field.EnemyCount + field.OwnCount > 2, // 005B2110, Gift of The Mystical Elf
        1150 => Ceasefire(), // 005B2160
        1005 => EnemyFaceUp.Any(z => duel.AttackValue(enemy, z) > Math.Max(field.StrongestOwnAttack, field.StrongestOwnDefense)), // 005B24C0, Two-Pronged Attack
        1532 => duel.Graveyard(side).Count(held => held.IsMonster) is > 0 and var monsters && EnemyFaceUp.Any(z => duel.Monsters[enemy, z]!.Level is > 0 and var level && level <= monsters), // 005B2580, Skull Lair
        // 005B1B70, Sanga, Kazejin, Suijin: the attack beats it, or it has the opponent's Life Points in ATK (event 0x0D).
        370 or 371 or 372 => duel.AttackInWindow is { } attack && (attack.Attacker.Attack >= Opposing(attack) || Opposing(attack) >= duel.Life[enemy]),
        1527 => Enumerable.Range(0, 5).Any(z => duel.Spells[enemy, z] is { } shown && !duel.SpellFaceDown[enemy, z] && IsEquip(shown)), // 005B1BB0, Collected Power
        1533 => duel.Banished(enemy).Any(gone => gone.IsMonster), // 005B1EF0, Graverobber's Retribution
        1178 => SharesAName(), // 005B22A0, Aqua Chorus
        _ => null, // Gust and Driving Snow (005B4860) have the same rule in their cards
    };

    private IEnumerable<int> EnemyFaceUp => Enumerable.Range(0, 5).Where(z => duel.Monsters[enemy, z] is not null && !duel.MonsterFaceDown[enemy, z]);
    /// <summary>00598B50: an Equip Spell, a monster used as one, or a Trap that equips itself.</summary>
    private static bool IsEquip(Card card) => card.IsMonster || card.ClassCode == 22 && card.SpellSubtype == 3 || card.Id is 650 or 657;

    /// <summary>0056AA70: one of his face-up monsters has the name of another, on either side.</summary>
    private bool SharesAName()
    {
        var shown = Enumerable.Range(0, 10).Select(i => (Side: i / 5, Zone: i % 5)).Where(at => duel.Monsters[at.Side, at.Zone] is not null && !duel.MonsterFaceDown[at.Side, at.Zone]).ToArray();
        return shown.Any(own => own.Side == side && shown.Any(other => other != own && duel.Monsters[other.Side, other.Zone]!.Name == duel.Monsters[own.Side, own.Zone]!.Name));
    }

    private bool HasFaceUp(ushort monster) => Enumerable.Range(0, 5).Any(z => duel.Monsters[side, z]?.Id == monster && !duel.MonsterFaceDown[side, z]);
    private FieldMonster? EnemySummoned => request.Event is { Kind: DuelEventKind.MonsterSummoned, Monster: { } monster } && monster.Side == enemy ? monster : null;

    /// <summary>What the attacker has to beat: 0 when it attacks directly. The original reads a Set target's own values.</summary>
    private static int Opposing(AttackView attack) => attack.Target is not { } target ? 0 : target.InDefensePosition ? target.Defense : target.Attack;

    /// <summary>005B2640, for an attack of the opponent.</summary>
    private bool AnswersAttack(ushort id, AttackView attack)
    {
        const int strong = 1500;
        int power = attack.Attacker.Attack, opposing = Opposing(attack);
        bool direct = attack.Target is null, wins = power >= opposing, lethal = power >= duel.Life[side];
        switch (id)
        {
            case 685 or 990: return true; // Widespread Ruin, Magic-Arm Shield
            case 960: return power >= strong || (direct ? lethal : wins); // Negate Attack
            case 1214: return power >= duel.Life[enemy] || power >= strong || (direct ? lethal : wins); // Magic Cylinder
            case 1055 or 1056 or 1099 or FairyBox: return direct || wins || NativeCpuWishes.Pressed(duel, side); // Waboku, Mirror Force, Mirror Wall
            case 1095 or 1245 or 1902: return direct && field.OwnCount == 0; // Call Of The Haunted, Scapegoat
            case 1323: return attack.Attacker.Card.Level >= 4; // Gravity Bind
            case 650: return !direct && wins && Enumerable.Range(0, 5).Any(z => duel.Monsters[side, z] is not null && !duel.MonsterFaceDown[side, z]); // Kunai with Chain
            case 945: // Magical Hats: to hide a FLIP monster still Set, or one worth saving
                return attack.Target is { } hidden && (CardRegistry.For(hidden.Card.Id) is FlipMonster ? hidden.FaceDown : wins && opposing >= 1800);
            case 348 or 1098: // Spellbinding Circle, Enchanted Javelin: the strongest one
                return direct ? lethal : power == EnemyFaceUp.Select(z => duel.AttackValue(enemy, z)).Append(0).Max();
            case 1317: // Shift
                return !direct && wins && Enumerable.Range(0, 5).Any(z => z != attack.Target!.Slot && duel.Monsters[side, z] is not null && !duel.DefensePosition[side, z] && duel.AttackValue(side, z) > power);
            default: // 1529, Dark Spirit of the Silent
                return !direct && wins && EnemyFaceUp.Any(z => z != attack.Attacker.Slot && duel.AttackValue(enemy, z) < opposing);
        }
    }

    /// <summary>005B2E60: a change of ATK or DEF that saves his monster in this battle, or that counts for several attackers in a
    /// direct attack. Its branch for his own attacks can never be true, and that is kept.</summary>
    private bool TurnsBattle(ushort id, AttackView attack)
    {
        if (attack.Target is not { } target)
            // Two more attackers still to come after this one (demo duel 1797947292 #435).
            return Enumerable.Range(0, 5).Count(z => duel.AttackStillAhead(attack.Attacker.Side, z)) > 1 &&
                (id == 1203 && attack.Attacker.Side == side || id == 1204 && attack.Attacker.Side == enemy);
        if (target.Side != side || attack.Attacker.Side == side) return false;
        var (attackChange, defenseChange) = id switch
        {
            1015 => (500, 0), 1075 => (700, 0), 1016 => (0, 500), 1076 => (0, 700), 1082 => (0, -500), // Reinforcements, Rush Recklessly, Castle Walls, Reliable Guardian, Snake Fang
            1203 => (400, 400), 1204 => (-400, -400), 1415 => (-700, 0), // Graceful Dice, Skull Dice, Mask of Weakness
            _ => (duel.Graveyard(side).Count(held => held.IsMonster), 0), // Deal of Phantom counts the monsters themselves, not 100 for each
        };
        int gained = Math.Max(0, -attackChange) + Math.Max(0, target.InDefensePosition ? defenseChange : attackChange);
        return attack.Attacker.Attack > Opposing(attack) && attack.Attacker.Attack <= Opposing(attack) + gained;
    }

    /// <summary>005B1C30: a monster above Level 4, or his own Sangan or Witch of the Black Forest.</summary>
    private bool TimeMachine() => request.Event is { Kind: DuelEventKind.MonsterSentToGraveyard, Card: { } lost } gone &&
        ((gone.FieldSide ?? gone.Side) == side && (lost.Level > 4 || lost.Id is 0x2F or 0x23D));

    private bool RingOfDestruction()
    {
        int theirs = EnemyFaceUp.Select(z => duel.AttackValue(enemy, z)).Append(-1).Max();
        int own = Enumerable.Range(0, 5).Where(z => duel.Monsters[side, z] is not null && !duel.MonsterFaceDown[side, z]).Select(z => duel.AttackValue(side, z)).Append(-1).Max();
        return theirs >= 0 && theirs < duel.Life[side] && (theirs >= duel.Life[enemy] || theirs >= 1500 && duel.Life[enemy] - theirs < duel.Life[side]) ||
            own >= 0 && own < duel.Life[side] && own >= duel.Life[enemy];
    }

    private bool Ceasefire()
    {
        var all = Enumerable.Range(0, 10).Select(i => (Side: i / 5, Zone: i % 5)).Where(at => duel.Monsters[at.Side, at.Zone] is not null).ToArray();
        if (all.Count(at => MonsterSubtypeCatalog.Kind(duel.Monsters[at.Side, at.Zone]!.Id) == MonsterKind.Effect) * 500 >= duel.Life[enemy]) return true;
        bool Hidden((int Side, int Zone) at) => duel.MonsterFaceDown[at.Side, at.Zone];
        return !all.Any(at => at.Side == side && Hidden(at) && CardRegistry.For(duel.Monsters[at.Side, at.Zone]!.Id) is FlipMonster) && all.Any(at => at.Side == enemy && Hidden(at));
    }

    // ---- Chains (005B3B90) ----

    private bool? WantsInChain(Card card, CardTarget at, Card chained)
    {
        bool theirs = request.Prompt!.Actor == enemy;
        switch (card.Id)
        {
            case 1079 or 1094: return theirs && chained.SpellSubtype is >= 2 and <= 4; // 005B3210: a Field, Equip or Continuous card
            case 1091: return theirs && chained.Id == 0x1AB; // 005B3250, Graverobber: Magician of Faith
            case 1154: return chained.ClassCode == 22 && theirs && WorthNegating(chained, at, card); // 005B3400, Imperial Order
            case 1033: return chained.ClassCode == 21 && theirs && WorthNegating(chained, at, card); // 005B3440, Royal Decree
            case 1525 or 1321 or 1029 or 1531: return theirs && WorthNegating(chained, at, card); // 005B32A0, Magic Jammer and the like
            case 1203 or 1204 or 1447 or 1090 or 1015 or 1016 or 1075 or 1076 or 1082: return AboutToLose(chained, at, card); // 005B3480
            default: return null;
        }
    }

    /// <summary>005B32A0. Not a gain of Life Points; damage only when it would leave him under 1000; a removal unless it is aimed at
    /// Black Pendant or Magic Jammer.</summary>
    private bool WorthNegating(Card chained, CardTarget at, Card own) => chained.Id switch
    {
        >= 0x151 and <= 0x155 or 0x3EE => false,
        >= 0x156 and <= 0x15A or 0x3EF or 0x40F => duel.Life[side] <= 1000,
        0x3EC or 0x3F1 or 0x437 or 0x446 or 0x46E or 0x46F or 0x486 or 0x609 => Targeted(at, own).All(target => target.Card.Id is not (0x136 or 0x405)),
        _ => true,
    };

    /// <summary>005B3480: the card is about to be destroyed anyway, by a card that clears the row or one aimed at it.</summary>
    private bool AboutToLose(Card chained, CardTarget at, Card own) => chained.Id switch
    {
        0x29F or 0x425 or 0x426 or 0x42B => true, // Harpie's Feather Duster, Heavy Storm, Gryphon Wing, Final Destiny
        0x53 or 0xDF or 0x1D4 or 0x249 or 0x3EC or 0x3F1 or 0x437 or 0x446 or 0x46E or 0x46F or 0x486 or 0x609 =>
            duel.TryResolveCardTarget(at, out int slot, out _) && Targeted(at, own).Any(target => target.Side == side && target.Slot == slot),
        _ => false,
    };

    private IReadOnlyList<FieldSpellTrap> Targeted(CardTarget at, Card own) => duel.ActivationContext(own, side, at).PreviousLink?.TargetSpellTraps ?? [];
}
