using Joey.Cards;
using Joey.Core;
namespace Joey.AI;

// Main Phase, in priority order: Fusion Gate, spells worth playing, monster effects, targeted spells, Deck
// searches, Fusion, targeted Spell/Traps, Ritual, position changes, the summon, special summons by banishing,
// equipment, Set traps, and finally the Battle Phase when an attack is planned. Null: nothing to do (end the turn).
public sealed partial class CpuDuelController
{
    private CpuChoice? DecideMainPhase(Duel duel)
    {
        int gate = Enumerable.Range(0, 2).FirstOrDefault(duel.CanUseFusionGate, -1);
        if (gate >= 0)
            return new(CpuAction.Selection, new FusionGateIntent(gate));
        int gateInHand = Enumerable.Range(0, duel.Hand.Count)
            .FirstOrDefault(i => duel.Hand[i].Id == FusionRules.FusionGate, -1);
        if (gateInHand >= 0 && duel.HasFusionCombination() &&
            duel.CanQueueFixedSpellActivation(DuelZone.Hand, gateInHand))
            return new(CpuAction.Spell, new ActivationIntent(gateInHand, false), duel.Hand[gateInHand],
                HandIndex: gateInHand, FieldOwner: Player);
        if (DecideFixedSpell(duel) is { } spell) return spell;
        for (int i = 0; i < duel.Hand.Count; i++)
            if (duel.Hand[i].IsMonster && duel.CanQueueHandMonsterEffect(i) && duel.CpuWantsHandMonsterEffect(i))
                return new(CpuAction.Selection, new HandMonsterEffectIntent(i));
        for (int slot = 0; slot < 5; slot++)
            if (duel.CanQueueMonsterEffect(slot) && duel.CpuWantsMonsterEffect(slot))
                return new(CpuAction.Selection, new MonsterEffectIntent(slot));
        if (FindTargetedMonsterSpell(duel, Player) is { } targetedSpell)
            return new(CpuAction.Selection, new TargetedMonsterSpellIntent(targetedSpell.Source, targetedSpell.Target));
        int searchInHand = Enumerable.Range(0, duel.Hand.Count)
            .FirstOrDefault(i => duel.CanQueueDeckSearchSpell(DuelZone.Hand, i), -1);
        if (searchInHand >= 0)
            return new(CpuAction.Selection, new ZoneSpellIntent(ZoneSpellFamily.DeckSearch, DuelZone.Hand, searchInHand));
        int searchSet = Enumerable.Range(0, 5)
            .FirstOrDefault(i => duel.CanQueueDeckSearchSpell(DuelZone.SpellTrap, i), -1);
        if (searchSet >= 0)
            return new(CpuAction.Selection, new ZoneSpellIntent(ZoneSpellFamily.DeckSearch, DuelZone.SpellTrap, searchSet));
        int fusionSpell = Enumerable.Range(0, duel.Hand.Count)
            .FirstOrDefault(i => duel.CanBeginQueuedFusionSelection(DuelZone.Hand, i), -1);
        if (fusionSpell >= 0)
            return new(CpuAction.Selection, new BeginFusionSelectionIntent(DuelZone.Hand, fusionSpell));
        if (DecideTargetedSpellTrap(duel) is { } targeted) return targeted;
        if (duel.SuggestQueuedRitualSummon() is { } ritual)
            return new(CpuAction.Spell, new RitualSummonIntent(ritual.Spell, ritual.Monster, ritual.Slot, ritual.Materials, ritual.Defense));
        if (DecidePositionChange(duel) is { } position) return position;
        if (DecideSummon(duel) is { } summon) return summon;
        if (DecideBanishSummon(duel) is { } special) return special;
        if (DecideEquipment(duel) is { } equip) return equip;
        int trapIndex = Enumerable.Range(0, duel.Hand.Count).FirstOrDefault(i =>
            (IsResponseTrap(duel.Hand[i]) ||
             duel.Hand[i].ClassCode == 21 && Duel.SupportsQueuedFixedSpell(duel.Hand[i])) && duel.CanSetFromHand(i), -1);
        if (trapIndex >= 0)
            return new(CpuAction.Set, new SpellTrapSetIntent(trapIndex), duel.Hand[trapIndex],
                TargetZone: duel.FirstFreeSpellZone(), HandIndex: trapIndex);
        // Joey enters the Battle Phase only to attack: with no attack planned he ends the turn from Main Phase 1,
        // skipping the Battle Phase and Main Phase 2 (maintainer's observation of the original, 09/12/2026).
        if (duel.CanBeginBattle && PlannedAttacks(duel, inBattle: false).Any())
            return new(CpuAction.BeginBattle, new BattlePhaseIntent(true));
        return null;
    }

    // Preserve the existing LP/draw/S/T-clear priorities. The typed producer owns all movement and its presentation.
    private CpuChoice? DecideFixedSpell(Duel duel)
    {
        foreach (var zone in new[] { DuelZone.Hand, DuelZone.SpellTrap })
        {
            int count = zone == DuelZone.Hand ? duel.Hand.Count : 5;
            for (int i = 0; i < count; i++)
            {
                var candidate = zone == DuelZone.Hand ? duel.Hand[i] : duel.Spells[Player, i];
                if (candidate is not { ClassCode: 21 or 22 }) continue;
                var lp = LifePointSpellRules.SupportsQueued(candidate)
                    ? duel.ResolveQueuedLifePoints(candidate.Id, Player) : null;
                bool useLpSpell = lp is { } change && (duel.Life[Player] > -change.CasterDelta ||
                    change.JointDamage && duel.Life[1 - Player] <= -change.OpponentDelta);
                if (!(useLpSpell ||
                      candidate.ClassCode == 22 && HandManipulationEffects.For(candidate.Id) is not null ||
                      duel.ShouldPlayAttackRestrictionSpell(Player, candidate) ||
                      candidate is { ClassCode: 21, Id: CountedAndContinuousEffects.DestinyBoard } ||
                      duel.CpuWantsToActivate(candidate, Player, zone, i) ||
                      ShouldClearSpellTraps(duel, candidate.Id, excludedSlot: zone == DuelZone.SpellTrap ? i : -1) ||
                      DrawSpellRules.QueuedEffect(candidate) is { } draw && duel.DeckCount(Player) > draw.Cards ||
                      DrawSpellRules.IsCardDestruction(candidate) &&
                          duel.DeckCount(1 - Player) < duel.HandFor(1 - Player).Count) ||
                    !duel.CanQueueFixedSpellActivation(zone, i)) continue;
                return new(CpuAction.Spell, new ActivationIntent(i, zone == DuelZone.SpellTrap));
            }
        }
        return null;
    }

    private static (CardTarget Source, CardTarget Target)? FindTargetedMonsterSpell(Duel duel, int player)
    {
        foreach (var zone in new[] { DuelZone.Hand, DuelZone.SpellTrap })
        {
            int count = zone == DuelZone.Hand ? duel.Hand.Count : 5;
            for (int index = 0; index < count; index++)
            {
                Card? card = zone == DuelZone.Hand ? duel.Hand[index] : duel.Spells[player, index];
                if (card is null || !TargetedMonsterSpellRules.UsesBoardSelection(card) ||
                    !duel.TryCaptureCardTarget(player, zone, index, out var source)) continue;
                // Deterministic CPU tie choice. The selected occurrence still
                // passes the same legality checks as a player's choice.
                if (duel.QueuedTargetedMonsterSpellCandidates(source).FirstOrDefault() is { } choice)
                    return (source, choice.Target);
            }
        }
        return null;
    }

    private CpuChoice? DecideTargetedSpellTrap(Duel duel)
    {
        foreach (var zone in new[] { DuelZone.Hand, DuelZone.SpellTrap })
        {
            int count = zone == DuelZone.Hand ? duel.Hand.Count : 5;
            for (int i = 0; i < count; i++)
            {
                var candidate = zone == DuelZone.Hand ? duel.Hand[i] : duel.Spells[Player, i];
                if (candidate is not { ClassCode: 22 } ||
                    !SpellTrapTargetRules.SupportsQueued(candidate.Id) ||
                    !duel.TryCaptureCardTarget(Player, zone, i, out var source)) continue;
                var target = duel.QueuedSpellTrapTargetCandidates(source).FirstOrDefault(c => c.Target.Side != Player);
                if (target is not null)
                    return new(CpuAction.Selection, new TargetedSpellTrapIntent(source, target.Target));
            }
        }
        return null;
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
                duel.Hand[i].Attack > (duel.NamedTributeZones(Player, duel.Hand[i]) ??
                    Enumerable.Range(0, 5).Where(z => duel.CanTributeForSummon(Player, z))
                    .OrderBy(z => duel.AttackValue(Player, z)).Take(duel.SummonTributesFor(i)))
                    .Sum(z => duel.AttackValue(Player, z)))
            .OrderByDescending(i => Math.Max(duel.Hand[i].Attack, duel.Hand[i].Defense) +
                (FlipUseful(duel, duel.Hand[i]) ? 1400 : 0)).ThenBy(i => i).FirstOrDefault(-1);
        if (summonIndex < 0) return null;
        var card = duel.Hand[summonIndex];
        int[] tributes = duel.NamedTributeZones(Player, card) ?? Enumerable.Range(0, 5).Where(z => duel.CanTributeForSummon(Player, z))
            .OrderBy(z => duel.AttackValue(Player, z)).ThenBy(z => z).Take(duel.SummonTributesFor(summonIndex)).ToArray();
        // A Toon goes to face-up Defense on the same weak-attacker test (native 005AE270 is not ported).
        bool set = duel.SummonsAsSpecial(summonIndex)
            ? PrefersDefense(duel, Player, card)
            : (HasFlip(card) ||
            NormalSummonRules.DestroysAfterNormalSummon(card) ||
            card.Attack < MaxVisibleEnemyAttack(duel) && card.Defense > card.Attack);
        int destination = duel.FirstFreeMonsterZone(tributes);
        return new(set ? CpuAction.Set : CpuAction.Summon, new NormalPlacementIntent(summonIndex, destination, set, tributes),
            card, TargetZone: destination, HandIndex: summonIndex);
    }

    private CpuChoice? DecideBanishSummon(Duel duel)
    {
        int specialSlot = duel.FirstFreeMonsterZone();
        if (specialSlot < 0) return null;
        for (int index = 0; index < duel.Hand.Count; index++)
        {
            Card card = duel.Hand[index];
            int required = GraveyardBanishSummonRules.QueuedRequiredCount(card);
            if (required == 0 || !duel.TryCaptureCardTarget(Player, DuelZone.Hand, index, out var source))
                continue;
            var candidates = duel.QueuedGraveyardBanishSummonCandidates(source);
            if (candidates.Count == 0) continue;
            var cost = candidates.Take(required).Select(candidate => candidate.Target).ToArray();
            bool defense = card.Attack < MaxVisibleEnemyAttack(duel) && card.Defense > card.Attack;
            return new(CpuAction.Summon, new GraveyardBanishSummonIntent(source, specialSlot, cost, defense),
                card, TargetZone: specialSlot, HandIndex: index);
        }
        return null;
    }

    // Preserve the CPU's preference for its own strongest compatible monster. In queue mode the candidates
    // include tracked Set sources.
    private CpuChoice? DecideEquipment(Duel duel)
    {
        foreach (var zone in new[] { DuelZone.Hand, DuelZone.SpellTrap })
        {
            int count = zone == DuelZone.Hand ? duel.Hand.Count : 5;
            for (int i = 0; i < count; i++)
            {
                var candidate = zone == DuelZone.Hand ? duel.Hand[i] : duel.Spells[Player, i];
                if (candidate is not { ClassCode: 22 } || !EquipmentRules.SupportsQueued(candidate.Id) ||
                    !duel.TryCaptureCardTarget(Player, zone, i, out var source)) continue;
                var definition = EquipmentEffects.For(candidate.Id);
                // This is an intentionally conservative sandbox policy.
                // Partial riders are not used by CPU until implemented.
                if (definition is { HasPendingRider: true }) continue;
                // A handicap goes on the opponent's strongest monster; a penalty that must stay on an own
                // monster (Ring of Magnetism) on the weakest one; a bonus on the strongest one.
                int side = definition is { Hinders: true } ? 1 - Player : Player;
                int sign = definition is { Attack: < 0, Hinders: false } ? -1 : 1;
                var target = duel.QueuedEquipmentCandidates(source).Where(c => c.Target.Side == side)
                    .OrderByDescending(c => sign * duel.AttackValue(side, c.Slot)).ThenBy(c => c.Slot).FirstOrDefault();
                if (target is not null)
                    return new(CpuAction.Equip, new EquipmentIntent(source, target.Target));
            }
        }
        return null;
    }
}
