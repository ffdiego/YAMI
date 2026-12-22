using Joey.Cards;
using Joey.Core;
namespace Joey.AI;

// Main Phase, in the original's order (stages of 005B7B50, RE/docs/research/ai-turn-order-2026-12-22.md):
// 1 the first list of Spells and the Special Summons from the hand; 2 the Normal Summon that improves the battle and, while no attack is worth it, monster
// effects, the second list and a summon by strength; 3 effects and the monsters that will attack; 4 the Battle Phase, only to
// attack; then, there or in Main Phase 2, 5 the summon not made yet, 6 effects and positions, 7 the last list and the Sets.
// Null: nothing to do (end the turn).
public sealed partial class CpuDuelController
{
    private CpuChoice? DecideMainPhase(Duel duel)
    {
        var summons = new NativeCpuSummons(duel, Player);
        if (closingTurn != duel.Turn)
        {
            if (!duel.IsMainPhase2 && passedBattle != duel.Turn && DecideBeforeBattle(duel, summons) is { } choice) return choice;
            passedBattle = duel.Turn;
            if ((DecideFieldSummon(duel, summons, attackOnly: false) ?? DecideMonsterEffect(duel, summons)) is { } late) return late;
        }
        closingTurn = duel.Turn;
        return DecidePositionChange(duel, summons, battleAhead: null) ?? DecideActivation(duel, NativeCpuActivations.EndOfTurn) ?? DecideSet(duel);
    }

    /// <summary>The turn whose last positions (stage 6) he is already settling: he does not go back to summons or effects.</summary>
    private int closingTurn = -1;

    /// <summary>The turn whose battle (stage 4) he has decided on: a monster placed in stage 5 does not make him attack after all
    /// (demo duels 1797925300 #318, 1797930047 #320: Panther Warrior, once the monster just Set could be its Tribute).</summary>
    private int passedBattle = -1;

    /// <summary>The turn whose stage 1 is over: he does not go back to its list (Giant Trunade) after summoning.</summary>
    private int openedTurn = -1;

    private CpuChoice? DecideBeforeBattle(Duel duel, NativeCpuSummons summons)
    {
        if (openedTurn != duel.Turn && duel.NormalSummonAvailable(Player) && DecideActivation(duel, NativeCpuActivations.BeforeSummon) is { } opening) return opening;
        // 005B62F0 looks for these once, before the Normal Summon: what its Tributes make possible waits for the next turn.
        if (openedTurn != duel.Turn && duel.NormalSummonAvailable(Player) && DecideSpecialSummon(duel) is { } special) return special;
        openedTurn = duel.Turn;
        if (duel.Turn == 1) return null; // 005B72BB leaves this stage, with its list of Spells, out of the duel's first turn
        if (duel.NormalSummonAvailable(Player) && summons.ForBattle() is >= 0 and var fighter && Placement(duel, summons, fighter, faceDown: false) is { } summon) return summon;
        var battle = summons.Outlook();
        if (battle.Score == 0)
        {
            if (DecideMonsterEffect(duel, summons) is { } effect) return effect;
            if (DecideActivation(duel, NativeCpuActivations.AfterSummon) is { } spell) return spell;
            if (DecideFieldSummon(duel, summons, attackOnly: true) is { } strongest) return strongest;
        }
        if (DecideMonsterEffect(duel, summons) is { } second) return second;
        if (DecidePositionChange(duel, summons, battle) is { } position) return position;
        // Joey enters the Battle Phase only to attack: with no attack planned he ends the turn from Main Phase 1,
        // skipping the Battle Phase and Main Phase 2 (005B7A50; maintainer's observation of the original, 09/12/2026).
        return duel.CanBeginBattle && PlannedAttacks(duel).Any() ? new(CpuAction.BeginBattle, new BattlePhaseIntent(true)) : null;
    }

    private static CpuChoice? DecideMonsterEffect(Duel duel, NativeCpuSummons summons)
    {
        for (int i = 0; i < duel.Hand.Count; i++)
            if (duel.Hand[i].IsMonster && duel.CanQueueHandMonsterEffect(i) && duel.CpuWantsHandMonsterEffect(i))
                return new(CpuAction.Selection, new HandMonsterEffectIntent(i));
        for (int slot = 0; slot < 5; slot++)
            if (duel.CanQueueMonsterEffect(slot) && (NativeCpuWishes.Wants(duel, duel.ActivePlayer, duel.Monsters[duel.ActivePlayer, slot]!) ?? duel.CpuWantsMonsterEffect(slot)))
                return new(CpuAction.Selection, new MonsterEffectIntent(slot));
        for (int slot = 0; slot < 5; slot++)
            if (duel.CanChangePosition(slot) && (summons.FlipsForEffect(slot) || summons.TurnsForEffect(slot)))
                return new(CpuAction.Position, new ChangePositionIntent(slot), duel.Monsters[duel.ActivePlayer, slot], slot);
        return null;
    }

    /// <summary>The first card of the list he has and may play: one already on the field before one in the hand, as 005B5E00.</summary>
    private CpuChoice? DecideActivation(Duel duel, IReadOnlyList<NativeCpuActivations.Entry> list)
    {
        foreach (var entry in list)
        {
            // Fusion Gate has its place in the list, after Polymerization (demo duel 1797947583 #220); face-up, it is used again.
            if (entry.Card == FusionRules.FusionGate && Enumerable.Range(0, 2).FirstOrDefault(duel.CanUseFusionGate, -1) is >= 0 and var gate)
                return new(CpuAction.Selection, new FusionGateIntent(gate));
            for (int i = 0; i < 5; i++)
                if (duel.Spells[Player, i]?.Id == entry.Card && Activation(duel, DuelZone.SpellTrap, i, entry.Always) is { } set) return set;
            for (int i = 0; i < duel.Hand.Count; i++)
                if (duel.Hand[i].Id == entry.Card && Activation(duel, DuelZone.Hand, i, entry.Always) is { } held) return held;
        }
        return null;
    }

    private CpuChoice? Activation(Duel duel, DuelZone zone, int index, bool always)
    {
        var card = zone == DuelZone.Hand ? duel.Hand[index] : duel.Spells[Player, index]!;
        if (NativeCpuWishes.WouldBeNegated(duel, Player, card)) return null;
        var wish = NativeCpuWishes.Wants(duel, Player, card);
        if (wish == false) return null;
        if (card.Id == FusionRules.FusionGate && zone == DuelZone.Hand)
            return duel.CanQueueFixedSpellActivation(zone, index)
                ? new(CpuAction.Spell, new ActivationIntent(index, false), card, HandIndex: index, FieldOwner: Player) : null;
        if (duel.CanQueueFixedSpellActivation(zone, index) && (always || wish == true || WantsFixedSpell(duel, zone, index, card)))
            return new(CpuAction.Spell, new ActivationIntent(index, zone == DuelZone.SpellTrap));
        // The first target of the engine's own order; it passes the same legality checks as a player's choice.
        if (TargetedMonsterSpellRules.UsesBoardSelection(card) && duel.TryCaptureCardTarget(Player, zone, index, out var source) &&
            duel.QueuedTargetedMonsterSpellCandidates(source).FirstOrDefault() is { } target)
            return new(CpuAction.Selection, new TargetedMonsterSpellIntent(source, target.Target));
        if (duel.CanQueueDeckSearchSpell(zone, index))
            return new(CpuAction.Selection, new ZoneSpellIntent(ZoneSpellFamily.DeckSearch, zone, index));
        if (zone == DuelZone.Hand && duel.CanBeginQueuedFusionSelection(zone, index))
            return new(CpuAction.Selection, new BeginFusionSelectionIntent(zone, index));
        if (duel.TryCaptureCardTarget(Player, zone, index, out var ritualSpell) &&
            duel.SuggestQueuedRitualSummon() is { } ritual && ritual.Spell == ritualSpell)
            return new(CpuAction.Spell, new RitualSummonIntent(ritual.Spell, ritual.Monster, ritual.Slot, ritual.Materials, ritual.Defense));
        return Equipment(duel, zone, index, card);
    }

    /// <summary>Stage 7 (005B6BEC): in the order of the hand, every Trap and Quick-Play Spell goes down while more than one zone is
    /// free and no copy of it is there already. Black Pendant always does and Sebek's Blessing never.</summary>
    private CpuChoice? DecideSet(Duel duel)
    {
        const ushort blackPendant = 310, sebeksBlessing = 1179;
        var zones = Enumerable.Range(0, 5).Select(z => duel.Spells[Player, z]).ToArray();
        if (zones.Count(card => card is null) < 2) return null;
        for (int i = 0; i < duel.Hand.Count; i++)
        {
            var card = duel.Hand[i];
            if (!(card.ClassCode == 21 || card.IsQuickPlay || card.Id == blackPendant) || card.Id == sebeksBlessing ||
                zones.Any(set => set?.Id == card.Id) || !duel.CanSetFromHand(i)) continue;
            return new(CpuAction.Set, new SpellTrapSetIntent(i), card, TargetZone: duel.FirstFreeSpellZone(), HandIndex: i);
        }
        return null;
    }

    // Stands in for the native functions not read yet: LP and draw Spells, Spell/Trap removal and the card's own rule.
    private bool WantsFixedSpell(Duel duel, DuelZone zone, int index, Card card)
    {
        var lp = LifePointSpellRules.SupportsQueued(card) ? duel.ResolveQueuedLifePoints(card.Id, Player) : null;
        return lp is { } change && (duel.Life[Player] > -change.CasterDelta || change.JointDamage && duel.Life[1 - Player] <= -change.OpponentDelta) ||
            card.ClassCode == 22 && HandManipulationEffects.For(card.Id) is not null ||
            duel.ShouldPlayAttackRestrictionSpell(Player, card) ||
            duel.CpuWantsToActivate(card, Player, zone, index) ||
            ShouldClearSpellTraps(duel, card.Id, excludedSlot: zone == DuelZone.SpellTrap ? index : -1) ||
            DrawSpellRules.QueuedEffect(card) is { } draw && duel.DeckCount(Player) > draw.Cards ||
            DrawSpellRules.IsCardDestruction(card) && duel.DeckCount(1 - Player) < duel.HandFor(1 - Player).Count;
    }

    /// <summary>005B77F0. <paramref name="battleAhead"/>: only the monsters that attack in it, turned to Attack Position.</summary>
    private CpuChoice? DecidePositionChange(Duel duel, NativeCpuSummons summons, NativeCpuBattle? battleAhead)
    {
        for (int z = 0; z < 5; z++)
            if (duel.CanChangePosition(z) && summons.WantsDefense(z, battleAhead) is bool defense && defense != duel.DefensePosition[Player, z])
                return new(CpuAction.Position, new ChangePositionIntent(z), duel.Monsters[Player, z], z);
        return null;
    }

    private CpuChoice? DecideFieldSummon(Duel duel, NativeCpuSummons summons, bool attackOnly)
    {
        if (!duel.NormalSummonAvailable(Player) || summons.ForField() is not (>= 0 and var index)) return null;
        bool faceDown = summons.Sets(duel.Hand[index]);
        return attackOnly && faceDown ? null : Placement(duel, summons, index, faceDown);
    }

    private static CpuChoice? Placement(Duel duel, NativeCpuSummons summons, int index, bool faceDown)
    {
        if (faceDown ? !duel.CanSetFromHand(index) : !duel.CanSummonFromHand(index)) faceDown = !faceDown; // 005B6FF0
        if ((faceDown ? !duel.CanSetFromHand(index) : !duel.CanSummonFromHand(index)) || summons.Tributes(index) is not { } offered) return null;
        foreach (var tribute in offered)
            if (!tribute.Lent && summons.FlipsBeforeTribute(tribute.Slot))
                return new(CpuAction.Position, new ChangePositionIntent(tribute.Slot), duel.Monsters[duel.ActivePlayer, tribute.Slot], tribute.Slot);
        int[] own = [.. offered.Where(tribute => !tribute.Lent).Select(tribute => tribute.Slot)];
        int destination = duel.FirstFreeMonsterZone(own);
        if (destination < 0) return null;
        return new(faceDown ? CpuAction.Set : CpuAction.Summon, new NormalPlacementIntent(index, destination, faceDown, own,
            OpponentTribute: offered.Any(tribute => tribute.Lent) ? duel.LentTributeSlot(duel.ActivePlayer) : null), duel.Hand[index], TargetZone: destination, HandIndex: index);
    }

    /// <summary>The summons from the hand that are not the turn's Normal Summon (005B6452).</summary>
    private CpuChoice? DecideSpecialSummon(Duel duel)
    {
        for (int index = 0; index < duel.Hand.Count; index++)
        {
            if (!duel.SummonsAsSpecial(index) || !duel.CanSummonFromHand(index)) continue;
            var card = duel.Hand[index];
            var named = duel.NamedTributePlan(Player, card);
            int[] tributes = named?.Zones ?? Enumerable.Range(0, 5).Where(z => duel.CanTributeForSummon(Player, z))
                .OrderBy(z => duel.AttackValue(Player, z)).ThenBy(z => z).Take(duel.SummonTributesFor(index)).ToArray();
            if (named is null && tributes.Sum(z => duel.AttackValue(Player, z)) >= card.Attack && tributes.Length > 0) continue;
            int destination = duel.FirstFreeMonsterZone(tributes);
            if (destination < 0) continue;
            bool defense = PrefersDefense(duel, Player, card);
            return new(defense ? CpuAction.Set : CpuAction.Summon, new NormalPlacementIntent(index, destination, defense, tributes, HandTributes: named?.Hand),
                card, TargetZone: destination, HandIndex: index);
        }
        return DecideBanishSummon(duel);
    }

    private CpuChoice? DecideBanishSummon(Duel duel)
    {
        bool fromField = duel.GraveyardBanishSummonFromField(Player);
        if (!fromField && duel.FirstFreeMonsterZone() < 0) return null;
        for (int index = 0; index < duel.Hand.Count; index++)
        {
            Card card = duel.Hand[index];
            int required = GraveyardBanishSummonRules.QueuedRequiredCount(card);
            if (required == 0 || !duel.TryCaptureCardTarget(Player, DuelZone.Hand, index, out var source))
                continue;
            var candidates = duel.QueuedGraveyardBanishSummonCandidates(source);
            if (candidates.Count == 0) continue;
            // Spirit Elimination: the native CPU clicks its own monsters (0059DF40 case 0x37); the weakest go first.
            var cost = (fromField ? candidates.OrderBy(candidate => candidate.Card.Attack).AsEnumerable() : candidates)
                .Take(required).Select(candidate => candidate.Target).ToArray();
            int specialSlot = duel.GraveyardBanishSummonSlot(Player, cost);
            if (specialSlot < 0) continue;
            bool defense = PrefersDefense(duel, Player, card);
            return new(CpuAction.Summon, new GraveyardBanishSummonIntent(source, specialSlot, cost, defense),
                card, TargetZone: specialSlot, HandIndex: index);
        }
        return null;
    }

    /// <summary>An Equip Spell on its best monster: a handicap on the opponent's strongest, a penalty that must stay on an own
    /// monster (Ring of Magnetism) on the weakest one, a bonus on the strongest one.</summary>
    private CpuChoice? Equipment(Duel duel, DuelZone zone, int index, Card card)
    {
        if (card is not { ClassCode: 22 } || !EquipmentRules.SupportsQueued(card.Id) ||
            !duel.TryCaptureCardTarget(Player, zone, index, out var source)) return null;
        var definition = EquipmentEffects.For(card.Id);
        // Partial riders are not used by the CPU until implemented.
        if (definition is { HasPendingRider: true }) return null;
        int side = definition is { Hinders: true } ? 1 - Player : Player;
        int sign = definition is { Attack: < 0, Hinders: false } ? -1 : 1;
        // 005B0150: his own must be able to attack, and Gearfried would only destroy the card.
        return duel.QueuedEquipmentCandidates(source).Where(c => c.Target.Side == side && (side != Player || c.Card.Id != 1351 && duel.BattleProspectOf(side, c.Slot).MayAttack))
            .OrderByDescending(c => sign * duel.AttackValue(side, c.Slot)).ThenBy(c => c.Slot).FirstOrDefault() is { } target &&
            duel.AttackValue(side, target.Slot) >= 1300 // 005B5A20, 005B5A60
            ? new(CpuAction.Equip, new EquipmentIntent(source, target.Target)) : null;
    }
}
