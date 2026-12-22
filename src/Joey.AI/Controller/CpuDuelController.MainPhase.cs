using Joey.Cards;
using Joey.Core;
namespace Joey.AI;

// Main Phase, in the original's order (stages of 005B7B50, RE/docs/research/ai-turn-order-2026-12-22.md):
// 1 the first list of Spells; 2 the Normal Summon, monster effects, the second list, the other summons; 3 positions;
// 4 the Battle Phase, only to attack; then, there or in Main Phase 2, 5 a summon, 6 positions and effects, 7 the last
// list and the Sets. Null: nothing to do (end the turn).
public sealed partial class CpuDuelController
{
    private CpuChoice? DecideMainPhase(Duel duel)
    {
        bool beforeBattle = !duel.IsMainPhase2;
        if (beforeBattle && DecideActivation(duel, NativeCpuActivations.BeforeSummon) is { } opening) return opening;
        if (DecideSummon(duel) is { } summon) return summon;
        if (DecideMonsterEffect(duel) is { } effect) return effect;
        if (beforeBattle)
        {
            int gate = Enumerable.Range(0, 2).FirstOrDefault(duel.CanUseFusionGate, -1);
            if (gate >= 0) return new(CpuAction.Selection, new FusionGateIntent(gate));
            if (DecideActivation(duel, NativeCpuActivations.AfterSummon) is { } spell) return spell;
        }
        if (DecideBanishSummon(duel) is { } special) return special;
        if (DecidePositionChange(duel) is { } position) return position;
        // Joey enters the Battle Phase only to attack: with no attack planned he ends the turn from Main Phase 1,
        // skipping the Battle Phase and Main Phase 2 (maintainer's observation of the original, 09/12/2026).
        if (duel.CanBeginBattle && PlannedAttacks(duel, inBattle: false).Any())
            return new(CpuAction.BeginBattle, new BattlePhaseIntent(true));
        return DecideActivation(duel, NativeCpuActivations.EndOfTurn) ?? DecideSet(duel);
    }

    private static CpuChoice? DecideMonsterEffect(Duel duel)
    {
        for (int i = 0; i < duel.Hand.Count; i++)
            if (duel.Hand[i].IsMonster && duel.CanQueueHandMonsterEffect(i) && duel.CpuWantsHandMonsterEffect(i))
                return new(CpuAction.Selection, new HandMonsterEffectIntent(i));
        for (int slot = 0; slot < 5; slot++)
            if (duel.CanQueueMonsterEffect(slot) && duel.CpuWantsMonsterEffect(slot))
                return new(CpuAction.Selection, new MonsterEffectIntent(slot));
        return null;
    }

    /// <summary>The first card of the list he has and may play: one already on the field before one in the hand, as 005B5E00.</summary>
    private CpuChoice? DecideActivation(Duel duel, IReadOnlyList<NativeCpuActivations.Entry> list)
    {
        foreach (var entry in list)
        {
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
        var wish = NativeCpuWishes.Wants(duel, Player, card);
        if (wish == false) return null;
        if (card.Id == FusionRules.FusionGate && zone == DuelZone.Hand)
            return duel.HasFusionCombination() && duel.CanQueueFixedSpellActivation(zone, index)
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

    private CpuChoice? DecidePositionChange(Duel duel)
    {
        for (int z = 0; z < 5; z++)
        {
            if (!duel.CanChangePosition(z)) continue;
            // Hidden opponent cards use a fixed prior, never their actual DAT stats.
            bool wantDefense = duel.AttackValue(Player, z) < MaxVisibleEnemyAttack(duel) &&
                duel.DefenseValue(Player, z) > duel.AttackValue(Player, z);
            bool flipUseful = duel.MonsterFaceDown[Player, z] && FlipUseful(duel, duel.Monsters[Player, z]!);
            bool positionEffectUseful = !duel.MonsterFaceDown[Player, z] &&
                !duel.DefensePosition[Player, z] &&
                CardRegistry.For(duel.Monsters[Player, z]!.Id) is EffectMonster positionEffect &&
                positionEffect.CpuWantsToChangeToDefense(duel.ActivationContext(duel.Monsters[Player, z]!, Player));
            if (positionEffectUseful || flipUseful ||
                !duel.MonsterFaceDown[Player, z] && duel.DefensePosition[Player, z] != wantDefense ||
                duel.MonsterFaceDown[Player, z] && !wantDefense && duel.AttackValue(Player, z) >= 1000)
                return new(CpuAction.Position, new ChangePositionIntent(z), duel.Monsters[Player, z], z);
        }
        return null;
    }

    private CpuChoice? DecideSummon(Duel duel)
    {
        int summonIndex = Enumerable.Range(0, duel.Hand.Count).Where(duel.CanSummonFromHand)
            .Where(i => duel.SummonTributesFor(i) == 0 ||
                duel.Hand[i].Attack > (duel.NamedTributePlan(Player, duel.Hand[i])?.Zones ??
                    Enumerable.Range(0, 5).Where(z => duel.CanTributeForSummon(Player, z))
                    .OrderBy(z => duel.AttackValue(Player, z)).Take(duel.SummonTributesFor(i)))
                    .Sum(z => duel.AttackValue(Player, z)))
            .OrderByDescending(i => Math.Max(duel.Hand[i].Attack, duel.Hand[i].Defense) +
                (FlipUseful(duel, duel.Hand[i]) ? 1400 : 0)).ThenBy(i => i).FirstOrDefault(-1);
        if (summonIndex < 0) return null;
        var card = duel.Hand[summonIndex];
        var named = duel.NamedTributePlan(Player, card);
        int[] tributes = named?.Zones ?? Enumerable.Range(0, 5).Where(z => duel.CanTributeForSummon(Player, z))
            .OrderBy(z => duel.AttackValue(Player, z)).ThenBy(z => z).Take(duel.SummonTributesFor(summonIndex)).ToArray();
        // A Toon goes to face-up Defense on the same weak-attacker test (native 005AE270 is not ported).
        bool set = duel.SummonsAsSpecial(summonIndex)
            ? PrefersDefense(duel, Player, card)
            : (HasFlip(card) ||
            NormalSummonRules.DestroysAfterNormalSummon(card) ||
            card.Attack < MaxVisibleEnemyAttack(duel) && card.Defense > card.Attack);
        int destination = duel.FirstFreeMonsterZone(tributes);
        return new(set ? CpuAction.Set : CpuAction.Summon, new NormalPlacementIntent(summonIndex, destination, set, tributes,
            HandTributes: named?.Hand),
            card, TargetZone: destination, HandIndex: summonIndex);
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
            bool defense = card.Attack < MaxVisibleEnemyAttack(duel) && card.Defense > card.Attack;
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
        return duel.QueuedEquipmentCandidates(source).Where(c => c.Target.Side == side)
            .OrderByDescending(c => sign * duel.AttackValue(side, c.Slot)).ThenBy(c => c.Slot).FirstOrDefault() is { } target
            ? new(CpuAction.Equip, new EquipmentIntent(source, target.Target)) : null;
    }
}
