using Joey.Cards;

namespace Joey.Core;

public sealed partial class Duel
{
    private const ushort GoblinAttackForce = Joey.Cards.TurnPhaseEffects.GoblinAttackForce;

    public bool TryQueueBattlePhaseChange(bool enterBattle, out string message, ActionOrigin origin = ActionOrigin.Player)
    {
        message = enterBattle ? "Battle Phase is unavailable." : "Battle Phase must be active and all decisions resolved.";
        if (primitiveActionQueue is not { IsBusy: false } queue || ActionsBlocked || !AllowsBattlePhaseChange(enterBattle))
            return false;

        DuelCommand change = new ChangeBattlePhaseCommand(ActivePlayer, Turn, enterBattle);
        queue.Enqueue(enterBattle ? change : WithPhaseTrapOffers(change), origin);
        message = "Battle Phase change admitted.";
        return true;
    }

    private CommandResult ExecuteQueuedBattlePhaseChange(ChangeBattlePhaseCommand command, IActionCommandSink followups)
    {
        if (command.Side != ActivePlayer || command.ExpectedTurn != Turn || !AllowsBattlePhaseChange(command.EnterBattle))
            return new(CommandOutcome.Rejected, "Battle Phase change no longer legal for this side and turn.");

        if (!command.EnterBattle)
        {
            // Marked monsters go first, one at a time; then the phase change is tried again.
            if (NextBattlePhaseEndDestruction() is { } doomed && TryResolveCardTarget(doomed, out _, out var card))
            {
                RemoveModifiers(modifier => modifier is BattlePhaseEndDestructionModifier, card);
                followups.Enqueue(new DestroyCommand(doomed.Side, doomed));
                followups.ScheduleContinuation(_ => new([command]));
                return new(CommandOutcome.Applied, "Destroyed at the end of the Battle Phase.");
            }
            if (NextReturnAfterBattle() is { } giveBack)
            {
                followups.Enqueue(giveBack);
                followups.ScheduleContinuation(_ => new([command]));
                return new(CommandOutcome.Applied, "A borrowed monster goes back at the end of the Battle Phase.");
            }
            if (NextBattleVictimClaim() is { } claim)
            {
                battleVictims.Remove(claim.Entry);
                var steps = ((MonsterCard)CardRegistry.For(claim.Entry.Destroyer.Id)).OnBattleVictimAtBattlePhaseEnd(
                    ActivationContext(claim.Entry.Destroyer, claim.At.Side, claim.At), claim.Victim).GetEnumerator();
                // An effect that acts at once is shown first (Sword Hunter: 0x72, 20, then 0x90 and 0xB2; perdi 621/691).
                // One that asks (Red-Moon Baby) is left as it was: no sample.
                if (!steps.MoveNext())
                    steps = Enumerable.Empty<EffectStep>().GetEnumerator();
                else
                {
                    if (steps.Current is not Joey.Cards.Confirm) followups.Enqueue(new ShowCardEffectCommand(claim.At.Side, claim.At));
                    steps = Prepend(steps);
                }
                followups.ScheduleContinuation(_ => RunSteps(claim.Entry.Destroyer, steps, () => new([command])));
                return new(CommandOutcome.Applied, "Battle victim effect at the end of the Battle Phase.");
            }
            var defenses = QueuedBattleEndDefenses(command.Side).ToArray();
            if (defenses.Length > 0)
            {
                if (followups is not IActionBatchSink { PendingCount: 0 } queue)
                    return new(CommandOutcome.Rejected, "Battle Phase effects need isolated resolution.");
                // Each Goblin Attack Force shows its effect (0x72, 20) before turning (0x7F, 12): esgota-cartas-2 664, exodia2
                // 641/1118, perdi 1325.
                queue.EnqueueBatch([.. defenses.SelectMany(defense => new DuelCommand[] { new ShowCardEffectCommand(defense.Side, defense.Source), defense }),
                    new FinishBattlePhaseCommand(command.Side, command.ExpectedTurn)]);
                return new(CommandOutcome.Applied);
            }
        }
        ApplyBattlePhaseChange(command.EnterBattle);
        return new(CommandOutcome.Applied, command.EnterBattle ? "Battle Phase." : "Main Phase 2.");
    }

    private CardTarget? NextBattlePhaseEndDestruction()
    {
        for (int side = 0; side < 2; side++)
        for (int slot = 0; slot < 5; slot++)
            if (Monsters[side, slot] is Card card && Modifier<BattlePhaseEndDestructionModifier>(card)?.Turn == Turn &&
                TryCaptureCardTarget(side, DuelZone.Monster, slot, out var target))
                return target;
        return null;
    }

    // Monsters destroyed in battle this turn by a card that acts on them when the Battle Phase ends.
    private readonly List<(Card Destroyer, Card Victim, int Turn)> battleVictims = [];

    // The next claim whose destroyer is still face-up on the field and whose victim is in its owner's Graveyard;
    // claims that no longer apply are dropped.
    private ((Card Destroyer, Card Victim, int Turn) Entry, CardTarget At, ZoneCard Victim)? NextBattleVictimClaim()
    {
        battleVictims.RemoveAll(entry => entry.Turn != Turn);
        foreach (var entry in battleVictims.ToList())
        {
            int side = -1, slot = -1;
            for (int s = 0; s < 2 && side < 0; s++)
                for (int z = 0; z < 5; z++)
                    if (ReferenceEquals(Monsters[s, z], entry.Destroyer) && !MonsterFaceDown[s, z]) { side = s; slot = z; break; }
            // By identity: Card compares by value, and a copy of the victim may lie in the other Graveyard
            // (perdi-por-cartas turn 39: a Witch of the Black Forest in each).
            int owner = graves[0].Any(card => ReferenceEquals(card, entry.Victim)) ? 0
                : graves[1].Any(card => ReferenceEquals(card, entry.Victim)) ? 1 : -1;
            if (side < 0 || owner < 0 || !TryCaptureCardTarget(side, DuelZone.Monster, slot, out var at))
            {
                battleVictims.Remove(entry);
                continue;
            }
            int index = graves[owner].FindIndex(card => ReferenceEquals(card, entry.Victim));
            return (entry, at, new ZoneCard(owner, CardZone.Graveyard, index, CardEffects.Info(entry.Victim)));
        }
        return null;
    }

    private bool HasBattlePhaseEndWork(int side) =>
        NextBattlePhaseEndDestruction() is not null || NextReturnAfterBattle() is not null || NextBattleVictimClaim() is not null || QueuedBattleEndDefenses(side).Any();

    private IEnumerable<GoblinAttackForceDefenseCommand> QueuedBattleEndDefenses(int side)
    {
        for (int slot = 0; slot < 5; slot++)
            if (IsGoblinForcedDefenseSource(side, slot) &&
                TryCaptureCardTarget(side, DuelZone.Monster, slot, out var target))
                yield return new(side, Turn, target);
    }

    private bool IsGoblinForcedDefenseSource(int side, int slot) =>
        Monsters[side, slot] is { IsMonster: true, Id: GoblinAttackForce } &&
        !MonsterFaceDown[side, slot] && HasDeclaredAttack(side, slot) &&
        // 0x94, after 0x35: an attack stopped at its declaration does not count (1797952948 #52-111, Magic Cylinder).
        Modifier<AttackStoppedModifier>(Monsters[side, slot]!)?.Turn != Turn;

    private bool IsManualPositionLocked(int side, int slot, Card card) =>
        changedPosition[side, slot] || IsPositionLocked(card) || PositionsLocked(side) || PositionHeldByCards(side, slot);

    private CommandResult ExecuteGoblinAttackForceDefense(GoblinAttackForceDefenseCommand command)
    {
        if (command.Side != ActivePlayer || command.ExpectedTurn != Turn || Phase != DuelPhase.Battle ||
            !TryResolveCardTarget(command.Source, out int slot, out var card) || !IsGoblinForcedDefenseSource(command.Side, slot))
            return new(CommandOutcome.Skipped, "Goblin Attack Force is no longer eligible.");

        SetModifier(card, new PositionLockModifier(Turn + Joey.Cards.TurnPhaseEffects.GoblinPositionLockTurnOffset));
        if (!DefensePosition[command.Side, slot])
            CommitManualPosition(command.Side, slot);
        else
            changedPosition[command.Side, slot] = true;
        return new(CommandOutcome.Applied);
    }

    private CommandResult FinishQueuedBattlePhase(FinishBattlePhaseCommand command)
    {
        if (command.Side != ActivePlayer || command.ExpectedTurn != Turn || !AllowsBattlePhaseChange(enterBattle: false))
            return new(CommandOutcome.Rejected, "Battle Phase can no longer finish.");

        ApplyBattlePhaseChange(enterBattle: false);
        return new(CommandOutcome.Applied, "Main Phase 2.");
    }
}
