namespace YAMI.Core;

/// <summary>What a monster would do in this turn's Battle Phase if it were face-up in Attack Position.</summary>
/// <param name="Stats">Its calculated attributes once revealed.</param>
/// <param name="MayAttack">No card, cost or earlier attack stops it.</param>
/// <param name="AttacksPast">It may attack directly while the opponent has monsters.</param>
/// <param name="NeverDirect">It may not attack directly at all.</param>
internal readonly record struct BattleProspect(NativeAiStats Stats, bool MayAttack, bool AttacksPast, bool NeverDirect);

// The CPU weighs the battle before it exists (native 005B08E0..005B0950: change the field, read it, restore it).
public sealed partial class Duel
{
    /// <summary>The prospect of the monster in the zone, or of <paramref name="summoned"/> placed there from the hand over
    /// the Tributes. The field is as it was when this returns; no event is raised.</summary>
    internal BattleProspect BattleProspectOf(int side, int slot, Card? summoned = null, IReadOnlyList<int>? tributes = null)
    {
        var monsters = (Card?[,])Monsters.Clone();
        bool faceDown = MonsterFaceDown[side, slot], defense = DefensePosition[side, slot];
        int summonTurn = MonsterSummonTurn[side, slot];
        byte declarations = attackDeclarations[side, slot];
        try
        {
            if (summoned is not null)
            {
                foreach (int tribute in tributes ?? []) Monsters[side, tribute] = null;
                Monsters[side, slot] = summoned;
                MonsterSummonTurn[side, slot] = Turn;
                attackDeclarations[side, slot] = 0;
            }
            MonsterFaceDown[side, slot] = DefensePosition[side, slot] = false;
            var card = Monsters[side, slot]!;
            bool mayAttack = side == ActivePlayer ? MayAttackInBattle(slot)
                : !AttackRestrictedByContinuousSpells(side, card) && !CannotAttack(card) && !Prohibited(card, onField: true) && CanPayAttackCost(side, slot, card);
            return new(EquipmentStats(side, slot), mayAttack, MonstersInPlay(1 - side) > 0 && DirectAttackAllowed(side, card),
                CardEffects.Behavior(card).CannotAttackDirectly);
        }
        finally
        {
            for (int zone = 0; zone < 5; zone++) Monsters[side, zone] = monsters[side, zone];
            MonsterFaceDown[side, slot] = faceDown;
            DefensePosition[side, slot] = defense;
            MonsterSummonTurn[side, slot] = summonTurn;
            attackDeclarations[side, slot] = declarations;
        }
    }

    /// <summary>The same for another monster of either side, once <paramref name="summoned"/> is in its zone and its Tributes are gone:
    /// Panther Warrior attacks only with a monster to offer, Nuvia the Wicked loses ATK for each monster against it.</summary>
    internal BattleProspect? BattleProspectBeside(int side, int slot, int summonSide, int summonZone, Card summoned, IReadOnlyList<int> tributes)
    {
        var monsters = (Card?[,])Monsters.Clone();
        bool faceDown = MonsterFaceDown[summonSide, summonZone], defense = DefensePosition[summonSide, summonZone];
        try
        {
            foreach (int tribute in tributes) Monsters[summonSide, tribute] = null;
            Monsters[summonSide, summonZone] = summoned;
            MonsterFaceDown[summonSide, summonZone] = DefensePosition[summonSide, summonZone] = false;
            return Monsters[side, slot] is null ? null : BattleProspectOf(side, slot);
        }
        finally
        {
            for (int zone = 0; zone < 5; zone++) Monsters[summonSide, zone] = monsters[summonSide, zone];
            MonsterFaceDown[summonSide, summonZone] = faceDown;
            DefensePosition[summonSide, summonZone] = defense;
        }
    }

    /// <summary>The position of the monster may be changed by hand this turn, whatever the phase (0056B5A0).</summary>
    internal bool PositionMayChange(int side, int slot) => Monsters[side, slot] is { } card &&
        !IsManualPositionLocked(side, slot, card) && !Prohibited(card, onField: true) &&
        !(MonsterFaceDown[side, slot] && SummonsLocked(side));

    /// <summary>No rule of a card stops this attacker from choosing the opponent's monster in the zone (0056BD80).</summary>
    internal bool AttackerMayChoose(int side, int slot, Card attacker, int target) => MayAttackTarget(side, slot, attacker, 1 - side, target);

    /// <summary>Face-up Equip Cards with this name on the monster, of one controller or of either.</summary>
    internal int EquippedWith(int side, int slot, ushort id, int? controller = null) => equipment.Count(e =>
        e.TargetPlayer == side && e.TargetZone == slot && e.Card.Id == id && (controller is null || e.Owner == controller) &&
        ReferenceEquals(e.TargetCard, Monsters[side, slot]) && ReferenceEquals(Spells[e.Owner, e.SourceZone], e.Card) && !SpellFaceDown[e.Owner, e.SourceZone]);

    /// <summary>The monster the card in this Spell &amp; Trap Zone is linked to, or null.</summary>
    internal Card? LinkedMonsterAt(int side, int slot) => equipment.FirstOrDefault(link => link.Owner == side && link.SourceZone == slot)?.TargetCard;

    /// <summary>The card came to this Spell &amp; Trap Zone (0 to 4) or Field Zone (5) in the current turn, Set or face-up.</summary>
    internal bool PlacedThisTurn(int side, int slot) => (slot == 5 ? FieldSpells[side] : Spells[side, slot]) is not null && spellArrivalTurn[side, slot] == Turn;

    /// <summary>The card in this zone lacks the original's mark 0x400, of one that waits Set to be used: a Trap or Quick-Play Spell has it from
    /// the turn after it was Set, another Spell at once (005686E0, 005740E0). One that came face-up never gets it.</summary>
    internal bool LacksReadyMark(int side, int slot) => (slot == 5 ? FieldSpells[side] : Spells[side, slot]) is { } card &&
        (placedFaceUp[side, slot] || PlacedThisTurn(side, slot) && (card.ClassCode == 21 || card.IsQuickPlay || slot < 5 && !SetSpellReady(side, slot)));

    /// <summary>0056B730: face-up in Attack Position (Total Defense Shogun in either), it has not attacked this turn and may.</summary>
    internal bool AttackStillAhead(int side, int slot) => Monsters[side, slot] is { } card && !MonsterFaceDown[side, slot] &&
        (!DefensePosition[side, slot] || !BlockedByDefense(side, slot, card)) && !HasDeclaredAttack(side, slot) && BattleProspectOf(side, slot).MayAttack;

    /// <summary>The monster already gave the Tribute its attack needs, for an attack that was called off this turn.</summary>
    internal bool AttackTributePaid(int side, int slot) => Monsters[side, slot] is { } card && Modifier<AttackTributePaidModifier>(card)?.Turn == Turn;

    /// <summary>Face-up cards with this name in both Spell &amp; Trap Zones and Field Zones, or on one side (005699A0, 005699C0).</summary>
    internal int FaceUpSpellTraps(ushort id, int? controller = null) => Enumerable.Range(0, 2).Where(side => controller is null || side == controller)
        .Sum(side => Enumerable.Range(0, 5).Count(zone => Spells[side, zone]?.Id == id && !SpellFaceDown[side, zone]) +
            (FieldSpells[side]?.Id == id && !FieldSpellFaceDown[side] ? 1 : 0));

    /// <summary>The side could still have a Battle Phase this turn, as far as the turn and its cards go (005A0DD0).</summary>
    internal bool MayPlanBattle(int side) => side == ActivePlayer && Turn > 1 && Phase == DuelPhase.Main &&
        (!battlePhaseEndedThisTurn || ExtraBattlePhaseAvailable);
}
