using YAMI.Cards;
namespace YAMI.Core;

/// <summary>
/// After an attack is declared the native window asks "Your opponent has declared
/// battle. Activate the effect of a card?" (dlg 0xB6/0xB7 + 0x10D). Both players'
/// activatable Set cards are offered through the generic question; the attack then
/// resolves unless a card negated it.
/// </summary>
internal sealed record OfferAttackResponsesCommand(int Side, CardTarget Attacker, CardTarget? Defender,
    ActionOrigin? PresentAs) : DuelCommand(Side)
{
    /// <summary>The window of the battle step, before the damage.</summary>
    public bool BattleStep { get; init; }
    /// <summary>The window after it, once ATK and DEF are calculated (native event 0xD).</summary>
    public bool Calculated { get; init; }
    /// <summary>The target was Set and has just been revealed: <see cref="ResolveRevealedBattleCommand"/> goes on.</summary>
    public bool Revealed { get; init; }
}

/// <summary>Resolve a declared attack after its response window. <see cref="PresentAs"/>
/// shows the attack here when its declaration was not shown (the defender could respond).</summary>
internal sealed record ContinueAttackCommand(int Side, CardTarget Attacker, CardTarget? Defender,
    ActionOrigin? PresentAs = null) : DuelCommand(Side)
{
    /// <summary>The window of the battle step was already offered.</summary>
    public bool StepAsked { get; init; }
    /// <summary>So was the one after the calculation.</summary>
    public bool CalculationAsked { get; init; }
}

/// <summary>The last thing of a battle Destruction Punch answered (005A35AC), after its damage, its FLIP and what they opened: the notice of
/// the card, and the attacker is destroyed if both combatants are still there.</summary>
internal sealed record FinishAnsweredBattleCommand(int Side, CardTarget Attacker, CardTarget Defender, Card Answer) : DuelCommand(Side);

/// <summary>The attack in the current window does not resolve; optionally the Battle Phase ends.</summary>
internal sealed record NegateAttackCommand(int Side, bool EndBattlePhase) : DuelCommand(Side);

/// <summary>The attack in the current window now aims at <see cref="NewTarget"/>.</summary>
internal sealed record RedirectAttackCommand(int Side, CardTarget NewTarget) : DuelCommand(Side);

/// <summary>The attack in the current window is now made by <see cref="NewAttacker"/> (it counts as having attacked).</summary>
internal sealed record ReplaceAttackerCommand(int Side, CardTarget NewAttacker) : DuelCommand(Side);

public sealed partial class Duel
{
    // Set by a NegateAttack step while an attack's response window is open.
    private bool attackNegated;

    /// <summary>The declared attack both players may answer now, or null.</summary>
    internal AttackView? AttackInWindow { get; private set; }

    /// <summary><see cref="AttackInWindow"/> is past its declaration (event 0x13): the cards of the battle step count, also in answer
    /// to a card already activated there.</summary>
    internal bool BattleStepOpen { get; private set; }

    // Set by a RedirectAttack step: the monster the declared attack now aims at.
    private CardTarget? attackRedirect;

    // Set by a ReplaceAttacker step: the monster that now makes the declared attack.
    private CardTarget? attackReplacement;

    // AttackValue/DefenseValue already include the active field contribution.
    // Queue consistency only, not a card allowlist: every field card is a
    // tracked occurrence and every equipment link is a tracked queued equip.
    private bool IsConsistentBattleField()
    {
        if (!equipment.All(IsTrackedBattleEquipment)) return false;
        for (int side = 0; side < 2; side++)
        {
            if (FieldSpells[side] is not null && !TryCaptureCardTarget(side, DuelZone.FieldSpell, 0, out _)) return false;
            for (int slot = 0; slot < 5; slot++)
                if (Spells[side, slot] is not null && !TryCaptureCardTarget(side, DuelZone.SpellTrap, slot, out _) ||
                    Monsters[side, slot] is not null && !TryCaptureCardTarget(side, DuelZone.Monster, slot, out _))
                    return false;
        }
        return true;
    }

    private bool IsTrackedBattleEquipment(Equipment link) =>
        (link.LinkOnly || link.Absorbed || link.Card.IsMonster || link.Card.ClassCode == 22 && EquipmentRules.Supports(link.Card.Id)) &&
        ReferenceEquals(Spells[link.Owner, link.SourceZone], link.Card) &&
        (link.Absorbed || !SpellFaceDown[link.Owner, link.SourceZone]) &&
        TryCaptureCardTarget(link.Owner, DuelZone.SpellTrap, link.SourceZone, out _) &&
        ReferenceEquals(Monsters[link.TargetPlayer, link.TargetZone], link.TargetCard) &&
        TryCaptureCardTarget(link.TargetPlayer, DuelZone.Monster, link.TargetZone, out _);

    // The defender's Set Traps offered at an attack: attack-response classes and
    // plain Normal Traps whose own condition holds (or, for one that also answers attacks, this attack's).
    private IEnumerable<CardTarget> DefenderAttackOffers(int attacker, AttackView? attack = null)
    {
        int side = 1 - attacker;
        // Set Quick-Play Spells, which a Trap ban does not hold back (demo duel 1797924499 #90: Graceful Dice for the attacked monster).
        foreach (var offer in PlainTrapOffers(side))
            if (TryResolveCardTarget(offer, out _, out var quick) && quick.IsQuickPlay) yield return offer;
        if (TrapsCannotBeActivated(side)) yield break;
        for (int slot = 0; slot < 5; slot++)
            if (Spells[side, slot] is { ClassCode: 21 } card && SpellFaceDown[side, slot] && spellSetTurn[side, slot] < Turn &&
                !Prohibited(card, true) &&
                CardRegistry.For(card.Id) switch
                {
                    AttackResponseTrap { AnswersCalculation: true } => false,
                    AttackResponseTrap response => attack is null ||
                        response.RespondsToAttack(ActivationContext(card, side), attack),
                    EventResponseTrap => false,
                    // A Trap usable at any time that also answers attacks (Kunai with Chain): offered when either holds.
                    TrapCard and IAttackResponse both => ((TrapCard)both).CanActivate(ActivationContext(card, side)) ||
                        attack is not null && both.RespondsToAttack(ActivationContext(card, side), attack),
                    TrapCard plain => plain.CanActivate(ActivationContext(card, side)),
                    _ => false,
                } &&
                TryCaptureCardTarget(side, DuelZone.SpellTrap, slot, out var target))
                yield return target;
        // A face-up Continuous Trap that answers each attack again (Jam Defender); only with the attack known.
        if (attack is null) yield break;
        for (int slot = 0; slot < 5; slot++)
            if (ActivatesAgain(side, slot) && Spells[side, slot] is { } faceUpTrap &&
                CardRegistry.For(faceUpTrap.Id) is AttackResponseTrap again && !CardEffectsNegated(faceUpTrap, side) &&
                again.RespondsToAttack(ActivationContext(faceUpTrap, side), attack) &&
                TryCaptureCardTarget(side, DuelZone.SpellTrap, slot, out var faceUpTarget))
                yield return faceUpTarget;
        // Face-up monsters whose effect answers this attack (Kazejin), or face-down ones that may (Ancient Lamp).
        for (int slot = 0; slot < 5; slot++)
            if (Monsters[side, slot] is { } monster &&
                CardRegistry.For(monster.Id) is AttackedMonsterEffect { AnswersCalculation: false } effect &&
                (!MonsterFaceDown[side, slot] || effect.RespondsWhileFaceDown) &&
                !(effect.OnceWhileOnField && Modifier<MonsterEffectUsedModifier>(monster) is not null) &&
                TryCaptureCardTarget(side, DuelZone.Monster, slot, out var faceUp) &&
                effect.RespondsToAttack(ActivationContext(monster, side, faceUp), attack))
                yield return faceUp;
    }

    /// <summary>The defender could respond, so the attack is shown when it resolves.</summary>
    private bool HasDefenderAttackOffers(int attacker, AttackView? attack = null) => DefenderAttackOffers(attacker, attack).Any();

    private bool HasAttackOffers(int attacker, AttackView? attack = null) =>
        HasAttackerTrapOffers(attacker) || HasDefenderAttackOffers(attacker, attack);

    private DuelAttackDeclaration? DescribeQueuedAttack(CardTarget attacker, CardTarget? defender)
    {
        if (defender is { } target)
            return TryPlanTargetedAttack(attacker, target, out var a, out var b, out _, declared: true)
                ? new(attacker.Side, a.Slot, a.Card, b.Slot, b.Card) : null;
        return TryPlanQueuedDirectAttack(attacker, out int slot, out var card, out _, out _, declared: true)
            ? new(attacker.Side, slot, card, -1, null) : null;
    }

    /// <summary>Open the window right after a declaration, when anybody has a card to offer.</summary>
    private bool TryOpenAttackWindow(int side, CardTarget attacker, CardTarget? defender, IActionCommandSink followups)
    {
        var attack = DescribeQueuedAttack(attacker, defender) is { } declared ? DescribeAttack(declared) : null;
        if (!HasAttackOffers(side, attack) && AttackTriggers(side, attacker).Count == 0) return false;
        ActionOrigin? presentAs = HasDefenderAttackOffers(side, attack)
            ? primitiveActionQueue?.Active?.Origin ?? ActionOrigin.Effect : null;
        followups.Enqueue(new OfferAttackResponsesCommand(side, attacker, defender, presentAs));
        return true;
    }

    // The battle step (native event 0x13): after the declaration window and the reveal of a Set target, before the damage. A side is
    // asked only when it has a card of the list 005683F0 (OpensBattleStep); then every card it may use now is offered, but not the
    // ones made for the declaration (Mirror Force). Demo duel 1797930428 #195-205: Graceful Dice for the monster just revealed.
    private IEnumerable<CardTarget> BattleStepOffers(int attacker, AttackView attack)
    {
        bool Opens(CardTarget at) => TryResolveCardTarget(at, out _, out var card) && CardRegistry.For(card.Id).OpensBattleStep;
        bool Usable(CardTarget at) => TryResolveCardTarget(at, out _, out var card) &&
            CardRegistry.For(card.Id) is not (AttackResponseTrap or AttackedMonsterEffect) || Opens(at);
        foreach (var offers in new[] { PlainTrapOffers(attacker).ToList(), DefenderAttackOffers(attacker, attack).Where(Usable).ToList() })
            if (offers.Any(Opens))
                foreach (var offer in offers) yield return offer;
    }

    private bool TryOpenBattleStep(int side, CardTarget attacker, CardTarget? defender, bool revealed, IActionCommandSink followups)
    {
        if (DescribeQueuedAttack(attacker, defender) is not { } declared || !BattleStepOffers(side, DescribeAttack(declared)).Any()) return false;
        followups.Enqueue(new OfferAttackResponsesCommand(side, attacker, defender, null) { BattleStep = true, Revealed = revealed });
        return true;
    }

    // Event 0xD (005A2740): the battle with the ATK and DEF just calculated, bonuses of the battle included (005B7C50).
    private AttackView? CalculatedAttack(CardTarget attacker, CardTarget defender)
    {
        if (DescribeQueuedAttack(attacker, defender) is not { } declared || !TryPlanTargetedAttack(attacker, defender, out var a, out var b, out _, declared: true)) return null;
        var (attacking, defending) = TargetedBattleStats(a.Target.Side, a.Slot, b.Slot, b.Target.Side);
        var view = DescribeAttack(declared);
        return view with
        {
            Attacker = view.Attacker with { Attack = attacking.Attack, Defense = attacking.Defense },
            Target = view.Target! with { Attack = defending.Attack, Defense = defending.Defense },
        };
    }

    private IEnumerable<CardTarget> CalculationOffers(int attacker, AttackView attack)
    {
        int side = 1 - attacker;
        for (int slot = 0; slot < 5; slot++)
            if (Monsters[side, slot] is { } monster && !MonsterFaceDown[side, slot] && CardRegistry.For(monster.Id) is AttackedMonsterEffect { AnswersCalculation: true } effect &&
                !(effect.OnceWhileOnField && Modifier<MonsterEffectUsedModifier>(monster) is not null) &&
                TryCaptureCardTarget(side, DuelZone.Monster, slot, out var faceUp) && effect.RespondsToAttack(ActivationContext(monster, side, faceUp), attack))
                yield return faceUp;
        if (TrapsCannotBeActivated(side)) yield break;
        for (int slot = 0; slot < 5; slot++)
            if (Spells[side, slot] is { ClassCode: 21 } card && SpellFaceDown[side, slot] && spellSetTurn[side, slot] < Turn && !Prohibited(card, true) &&
                CardRegistry.For(card.Id) is AttackResponseTrap { AnswersCalculation: true } trap && trap.RespondsToAttack(ActivationContext(card, side), attack) &&
                TryCaptureCardTarget(side, DuelZone.SpellTrap, slot, out var target))
                yield return target;
    }

    private bool TryOpenCalculation(int side, CardTarget attacker, CardTarget defender, bool revealed, IActionCommandSink followups)
    {
        if (CalculatedAttack(attacker, defender) is not { } attack || !CalculationOffers(side, attack).Any()) return false;
        followups.Enqueue(new OfferAttackResponsesCommand(side, attacker, defender, null) { Calculated = true, Revealed = revealed });
        return true;
    }

    // Set by an AttackerFightsWithoutAttack step, for the battle under way.
    private Card? attackCountsAsZero;

    // Set by a DestroyAfterBattle step.
    private CardTarget? destroyedAfterBattle;

    private CommandResult OfferAfterCalculation(OfferAttackResponsesCommand command, IActionCommandSink followups)
    {
        CardTarget attacker = command.Attacker, defender = command.Defender!.Value;
        destroyedAfterBattle = null;
        attackCountsAsZero = null;
        if (CalculatedAttack(attacker, defender) is not { Target: { } opposing } attack)
            return new(CommandOutcome.Skipped, "Declared combatant is no longer available.");
        IEnumerable<CardTarget> Offers()
        {
            AttackInWindow = CalculatedAttack(attacker, defender);
            return AttackInWindow is { } now ? CalculationOffers(command.Side, now) : [];
        }
        Card? answer = null;
        IEnumerable<EffectStep> Steps(Card card, CardTarget at)
        {
            answer = card;
            if (at.Zone == DuelZone.Monster) SetModifier(card, new MonsterEffectUsedModifier(Turn));
            return CardRegistry.For(card.Id) is IAttackResponse response ? response.OnOpponentAttack(ActivationContext(card, at.Side, at), attack) : [];
        }
        ActionContinuationStep Resolve()
        {
            AttackInWindow = null;
            var marked = destroyedAfterBattle;
            destroyedAfterBattle = null;
            DuelCommand battle = command.Revealed ? new ResolveRevealedBattleCommand(command.Side, attacker, defender)
                : new ContinueAttackCommand(command.Side, attacker, defender) { StepAsked = true, CalculationAsked = true };
            if (marked is not { } doomed || answer is null) return new([battle]);
            return new([battle], _ => new([new FinishAnsweredBattleCommand(command.Side, doomed, defender, answer)]));
        }
        int met = opposing.InDefensePosition ? opposing.Defense : opposing.Attack;
        followups.ScheduleContinuation(_ => AskEach(Offers, Steps, Resolve, [],
            new(ActivationPromptEvent.BattleCalculated, command.Side) { Values = (attack.Attacker.Attack, met) }));
        return new(CommandOutcome.Applied);
    }

    private CommandResult FinishAnsweredBattle(FinishAnsweredBattleCommand command, IActionCommandSink followups)
    {
        if (followups is IActionBatchSink { ContinuationCount: > 0 }) // what the battle opened goes first
        {
            followups.ScheduleContinuation(_ => new([command]));
            return new(CommandOutcome.Applied);
        }
        if (GameOver || !TryResolveCardTarget(command.Attacker, out int _, out Card _) || !TryResolveCardTarget(command.Defender, out int _, out Card _))
            return new(CommandOutcome.Skipped, "A combatant is no longer there.");
        followups.Enqueue(new AutomaticEffectNoticeCommand(command.Defender.Side, command.Answer));
        followups.Enqueue(new DestroyCommand(command.Attacker.Side, command.Attacker));
        return new(CommandOutcome.Applied);
    }

    private CommandResult OfferAttackResponses(OfferAttackResponsesCommand command, IActionCommandSink followups)
    {
        if (command.Calculated) return OfferAfterCalculation(command, followups);
        attackNegated = false;
        attackRedirect = null;
        attackReplacement = null;
        BattleStepOpen = command.BattleStep;
        CardTarget? Defender() => attackRedirect ?? command.Defender;
        CardTarget Attacker() => attackReplacement ?? command.Attacker;
        // A negated attack, or one whose combatants are gone, closes the window.
        IEnumerable<CardTarget> Offers()
        {
            AttackInWindow = !attackNegated && DescribeQueuedAttack(Attacker(), Defender()) is { } now ? DescribeAttack(now) : null;
            if (command.BattleStep) return AttackInWindow is { } step ? BattleStepOffers(command.Side, step) : [];
            return AttackInWindow is null ? [] : PlainTrapOffers(command.Side).Concat(DefenderAttackOffers(command.Side, AttackInWindow));
        }
        // The attack as it stands when each card is activated, before it is paid:
        // a cost leaving the field must not change the values its effect reads.
        var atActivation = new Dictionary<Card, AttackView?>(ReferenceEqualityComparer.Instance);
        void Snapshot(Card card) => atActivation[card] =
            DescribeQueuedAttack(Attacker(), Defender()) is { } attack ? DescribeAttack(attack) : null;
        IEnumerable<EffectStep> Steps(Card card, CardTarget at)
        {
            var ctx = ActivationContext(card, at.Side, at);
            if (CardRegistry.For(card.Id) is not IAttackResponse response) return CardRegistry.For(card.Id).OnActivate(ctx);
            if (at.Zone == DuelZone.Monster) SetModifier(card, new MonsterEffectUsedModifier(Turn));
            return atActivation.GetValueOrDefault(card) is { } attack ? response.OnOpponentAttack(ctx, attack) : [];
        }
        ActionContinuationStep Resolve()
        {
            AttackInWindow = null;
            BattleStepOpen = false;
            bool negated = attackNegated;
            attackNegated = false;
            var defender = Defender();
            var attacker = Attacker();
            attackRedirect = null;
            attackReplacement = null;
            if (command.Revealed) return new([new ResolveRevealedBattleCommand(command.Side, command.Attacker, command.Defender!.Value)]);
            return negated ? new([]) :
                new([new ContinueAttackCommand(command.Side, attacker, defender, command.PresentAs) { StepAsked = command.BattleStep }]);
        }
        if (command.BattleStep)
        {
            Card? shown = command.Defender is { } struck && TryResolveCardTarget(struck, out _, out var struckCard) ? struckCard : null;
            followups.ScheduleContinuation(_ => AskEach(Offers, Steps, Resolve, [], new(ActivationPromptEvent.BattleStep, command.Side, shown), Snapshot));
            return new(CommandOutcome.Applied);
        }
        // Face-up cards that act on each attack (Fairy Box) trigger first; then the response window.
        followups.ScheduleContinuation(start => RunTriggers(AttackTriggers(command.Side, command.Attacker),
            () => AskEach(Offers, Steps, Resolve, [], new(ActivationPromptEvent.BattleDeclared, command.Side), Snapshot)));
        return new(CommandOutcome.Applied);
    }

    // Face-up cards whose OnDuelEvent acts on this attack declaration (DuelEventKind.AttackDeclared).
    private List<(Card Card, CardTarget At, DuelEventView Event)> AttackTriggers(int side, CardTarget attacker)
    {
        if (!TryResolveCardTarget(attacker, out int slot, out var card) || MonsterFaceDown[side, slot]) return [];
        var e = new DuelEventView(DuelEventKind.AttackDeclared, side) { Monster = Monster(side, slot, card), Card = CardEffects.Info(card) };
        return EventWatchers().Where(watcher =>
                CardRegistry.For(watcher.Card.Id).OnDuelEvent(ActivationContext(watcher.Card, watcher.At.Side, watcher.At), e).Any())
            .Select(watcher => (watcher.Card, watcher.At, e)).ToList();
    }

    private CommandResult RedirectAttack(RedirectAttackCommand command)
    {
        attackRedirect = command.NewTarget;
        return new(CommandOutcome.Applied);
    }

    private CommandResult ReplaceAttacker(ReplaceAttackerCommand command)
    {
        if (!TryResolveCardTarget(command.NewAttacker, out int slot, out var card) || command.NewAttacker.Side != ActivePlayer)
            return new(CommandOutcome.Skipped, "New attacker is no longer available.");
        RecordBattleAttack(command.NewAttacker.Side, slot, card);
        attackReplacement = command.NewAttacker;
        return new(CommandOutcome.Applied);
    }

    private CommandResult NegateAttack(NegateAttackCommand command, IActionCommandSink followups)
    {
        attackNegated = true;
        if (AttackInWindow is { } stopped && Monsters[stopped.Attacker.Side, stopped.Attacker.Slot] is { } attacker) SetModifier(attacker, new AttackStoppedModifier(Turn));
        if (command.EndBattlePhase && !GameOver && Phase == DuelPhase.Battle)
            followups.Enqueue(new ChangeBattlePhaseCommand(ActivePlayer, Turn, EnterBattle: false));
        return new(CommandOutcome.Applied);
    }

    private sealed partial class PrimitiveActionExecutor
    {
        /// <summary>Resolve a declared attack after a response that did not negate it.</summary>
        private CommandResult ContinueAttack(ContinueAttackCommand command, IActionCommandSink followups)
        {
            if (followups is not IActionBatchSink { PendingCount: 0 } queue)
                return new(CommandOutcome.Rejected, "Attack continuation requires an isolated action.");
            if (duel.GameOver) return new(CommandOutcome.Skipped, "Duel already ended.");
            // A Set target is revealed first (ResolveQueuedRevealedBattle asks then).
            bool hidden = command.Defender is { } facing && duel.TryResolveCardTarget(facing, out int facingSlot, out _) && duel.MonsterFaceDown[facing.Side, facingSlot];
            if (!command.StepAsked && !hidden && duel.TryOpenBattleStep(command.Side, command.Attacker, command.Defender, revealed: false, followups))
                return new(CommandOutcome.Applied, "Battle step; response window follows.");
            if (command.Defender is { } target)
            {
                if (!duel.TryPlanTargetedAttack(command.Attacker, target, out var a, out var b, out _, declared: true))
                    return new(CommandOutcome.Skipped, "Declared combatant is no longer available.");
                return new(CommandOutcome.Applied) { BattleCalculation = duel.EnqueueTargetedBattleResolution(a, b, queue, command.CalculationAsked) };
            }
            if (!duel.TryPlanQueuedDirectAttack(command.Attacker, out int slot, out var source, out int damage,
                    out _, out var stats, declared: true))
            {
                // The opponent got a monster in the response: a direct attack is off, and the attacker may declare again at once (demo duel
                // 1797925227 #251-268, Call Of The Haunted).
                if (duel.TryResolveCardTarget(command.Attacker, out int again, out var waiting) && duel.attackDeclarations[command.Side, again] > 0)
                {
                    duel.attackDeclarations[command.Side, again]--;
                    duel.calledOffAttacker = (waiting, duel.Turn);
                    if (duel.TributesToAttack(waiting)) duel.SetModifier(waiting, new AttackTributePaidModifier(duel.Turn));
                }
                return new(CommandOutcome.Skipped, "The direct attack is no longer possible.");
            }
            var calculation = new BattleCalculationObservation(duel.CaptureBattleActor(command.Attacker, slot, source, stats),
                null, null, damage);
            var planned = duel.EnqueueDirectBattleDamage(source, command.Attacker.Side, damage, queue);
            return new(CommandOutcome.Applied) { BattleCalculation = calculation with { PlannedDamage = planned } };
        }
    }
}
