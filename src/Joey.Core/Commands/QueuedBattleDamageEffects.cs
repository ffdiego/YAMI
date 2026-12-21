namespace Joey.Core;

public sealed partial class Duel
{
    /// <summary>A random hand pick is shown on this side before the chosen card leaves.</summary>
    public event Action<int>? HandRouletteShown;

    // Native order (probe 91): the card's activation glow (072) plays after the
    // Life Points drop (043) and before the effect itself, all before the battle
    // explosion (07C) of a monster destroyed in the same battle.
    private DuelCommand[] BattleEffectAfterDamage(Card source, int controller, int amount)
    {
        DuelCommand? effect = BattleDamageEffectRules.AfterBattleDamage(source.Id, controller, 1 - controller, amount, false) switch
        {
            { Kind: BattleDamageEffectKind.Draw } draw => new ResolveBattleDamageDrawCommand(controller, draw),
            { Kind: BattleDamageEffectKind.SearchParasite } search => new ResolveBattleParasiteSearchCommand(search.Controller),
            { Kind: BattleDamageEffectKind.RandomDiscard } discard =>
                new ResolveBattleDamageDiscardCommand(controller, discard.AffectedSide),
            _ => null
        };
        if (effect is null) return [];
        // Jam replay: with no Paracide left in the Deck the original shows no use (072) and goes on to 07C.
        if (effect is ResolveBattleParasiteSearchCommand { Side: var searcher } &&
            !decks[searcher].Any(card => card.Id == BattleDamageEffectRules.ParasiteParacide)) return [];
        return CardEffectShown(source, controller) is { } show ? [show, effect] : [effect];
    }

    // Drill Bug's "you may" (native 0058F640): a human is asked dlg 0x47 with the card's name; the CPU always places it
    // (DAT_00a558b4 = 1). Declined, the battle goes on without it.
    private ActionContinuationStep AskParasiteSearch(Card source, ResolveBattleParasiteSearchCommand search, IReadOnlyList<DuelCommand> rest)
    {
        var confirm = new Joey.Cards.Confirm(search.Side) { Question = "Do you wish to place @2Parasite Paracide@0 at the top of the Deck?" };
        IEnumerable<Joey.Cards.EffectStep> Ask() { yield return confirm; }
        return RunSteps(source, Ask().GetEnumerator(), () => confirm.Accepted
            ? new([search], rest.Count > 0 ? _ => new(rest) : null)
            : new(rest));
    }

    /// <returns>The planned hit, for the battle result's Life Points ramp (a plan: Kuriboh can still cancel it).</returns>
    private DamageCommand[] EnqueueDirectBattleDamage(Card source, int controller, int damage, IActionBatchSink queue)
    {
        if (damage <= 0 || BattleDamagePrevented(1 - controller)) return [];
        DuelCommand[] hit = [new DamageCommand(1 - controller, damage) { Battle = true, DirectAttack = true, Inflictor = source }, .. BattleEffectAfterDamage(source, controller, damage)];
        int damaged = 1 - controller;
        int guardIndex = GameOver ? -1 : hands[damaged].FindIndex(card => CardEffects.Behavior(card).CancelsBattleDamageFromHand);
        if (guardIndex < 0)
        {
            if (hit.OfType<ResolveBattleParasiteSearchCommand>().FirstOrDefault() is { } search)
            {
                queue.EnqueueBatch(hit.Where(command => command != search));
                queue.ScheduleContinuation(_ => AskParasiteSearch(source, search, []));
            }
            else queue.EnqueueBatch(hit);
            return hit.OfType<DamageCommand>().ToArray();
        }
        // Kuriboh against a direct attack: asked before the Life Points drop, as in a monster battle (exodia2 624-630);
        // a cancelled hit also skips the effects that need the damage.
        var guard = hands[damaged][guardIndex];
        bool cancelled = false;
        IEnumerable<Joey.Cards.EffectStep> Ask()
        {
            var confirm = new Joey.Cards.Confirm(damaged);
            yield return confirm;
            cancelled = confirm.Accepted;
            if (cancelled && hands[damaged].FindIndex(card => ReferenceEquals(card, guard)) is >= 0 and int at)
                yield return new Joey.Cards.Discard(new Joey.Cards.ZoneCard(damaged, Joey.Cards.CardZone.Hand, at, CardEffects.Info(guard)));
        }
        queue.ScheduleContinuation(_ => ShowBeforeGuardDiscard(RunSteps(guard, Ask().GetEnumerator(), () => cancelled ? new([]) : new(hit)), () => cancelled, damaged, guard));
        return hit.OfType<DamageCommand>().ToArray();
    }

    /// <summary>Kuriboh's use is shown on the hand card before its discard (exodia2 tMUWbh 693: 0x3C, 0x72 20, 0xEA, 0x8E).</summary>
    private ActionContinuationStep ShowBeforeGuardDiscard(ActionContinuationStep step, Func<bool> cancelled, int side, Card guard)
    {
        if (step.Decision is not null && step.Next is { } answered)
            return step with { Next = answer => ShowBeforeGuardDiscard(answered(answer), cancelled, side, guard) };
        if (cancelled() && step.Commands.Count > 0 && hands[side].FindIndex(card => ReferenceEquals(card, guard)) is >= 0 and int at &&
            TryCaptureCardTarget(side, DuelZone.Hand, at, out var shown))
            return step with { Commands = [new ShowCardEffectCommand(side, shown) { BeforeDiscard = true }, .. step.Commands] };
        if (step.Commands.Count == 0 && step.Next is { } next)
            return step with { Next = start => ShowBeforeGuardDiscard(next(start), cancelled, side, guard) };
        return step;
    }

    private sealed partial class PrimitiveActionExecutor
    {
        private FinishBattleDamageDrawCommand? pendingBattleDrawFinish;

        // Drill Bug: the Paracide goes from the Deck to the top of it after the shuffle (asked first: AskParasiteSearch).
        private CommandResult ResolveBattleParasiteSearch(ResolveBattleParasiteSearchCommand command, IActionCommandSink followups)
        {
            var deck = duel.decks[command.Side].ToList();
            int at = deck.FindIndex(card => card.Id == BattleDamageEffectRules.ParasiteParacide);
            if (at < 0) return new(CommandOutcome.Applied, "No Parasite Paracide in the Deck.");
            // "Shuffle your Deck and place it on top": the whole Deck is shuffled with the Paracide still in it, then it moves to the top.
            var all = deck.ToArray();
            Duel.ShuffleLikeNative(all, duel.NextShuffleSeed());
            var paracide = deck[at];
            duel.decks[command.Side].Clear();
            duel.decks[command.Side].Enqueue(paracide);
            foreach (var card in all.Where(card => !ReferenceEquals(card, paracide))) duel.decks[command.Side].Enqueue(card);
            duel.DeckShuffled?.Invoke(command.Side);
            // Native 0x6C, then the top card turns over, 0xF1 15 and turns back (0x20 twice): jam BMbYGj, 4 times.
            followups.Enqueue(new RevealDeckTopCommand(command.Side, TurnBack: true));
            return new(CommandOutcome.Applied);
        }

        private CommandResult ResolveBattleDamageDiscard(ResolveBattleDamageDiscardCommand command,
            IActionCommandSink followups)
        {
            if (duel.GameOver) return new(CommandOutcome.Skipped, "Battle damage ended the duel.");
            if (followups is not IActionBatchSink { PendingCount: 0 })
                return new(CommandOutcome.Rejected, "Battle discard requires an isolated damage result.");

            int side = command.DamagedSide;
            int? index = BattleDamageEffectRules.ChooseRandomDiscardIndex(duel.hands[side].Count, duel.effectRandom.Next);
            if (index is null) return new(CommandOutcome.Applied, "The opponent's hand is empty.");
            if (!duel.TryCaptureCardTarget(side, DuelZone.Hand, index.Value, out var target))
                return new(CommandOutcome.Skipped, "The selected hand occurrence is unavailable.");
            // Presentation only: the native random pick (021) runs before the discard.
            if (duel.hands[side].Count >= 2) duel.HandRouletteShown?.Invoke(side);
            followups.Enqueue(new DiscardCommand(side, target));
            return new(CommandOutcome.Applied);
        }

        private CommandResult ResolveBattleDamageDraw(ResolveBattleDamageDrawCommand command, IActionCommandSink followups)
        {
            if (duel.GameOver) return new(CommandOutcome.Skipped, "Battle damage ended the duel.");
            if (pendingBattleDrawFinish is not null || reservedMandatoryDrawEffects.Count != 0 ||
                followups is not IActionBatchSink { PendingCount: 0 } queue)
                return new(CommandOutcome.Rejected, "Battle draws require an isolated damage result.");

            var intent = command.Intent;
            int count = Math.Min(intent.MaximumCount, duel.DeckCount(intent.AffectedSide));
            var draws = Enumerable.Range(0, count).Select(_ => new DrawCommand(intent.AffectedSide)).ToArray();
            var finish = new FinishBattleDamageDrawCommand(command.Side, intent, count);
            queue.EnqueueBatch(draws.Cast<DuelCommand>().Append(finish)
                .Concat(count > 0 ? [new CardsDrawnCommand(intent.AffectedSide, count)] : Array.Empty<DuelCommand>()));
            foreach (var draw in draws) reservedMandatoryDrawEffects.Enqueue(draw);
            pendingBattleDrawFinish = finish;
            return new(CommandOutcome.Applied);
        }

        private CommandResult FinishBattleDamageDraw(FinishBattleDamageDrawCommand command)
        {
            if (!ReferenceEquals(command, pendingBattleDrawFinish) || reservedMandatoryDrawEffects.Count != 0)
                return new(CommandOutcome.Rejected, "No matching battle draw batch to finish.");

            pendingBattleDrawFinish = null;
            var intent = command.Intent;
            bool shortfall = command.Drawn < intent.MaximumCount;
            if (shortfall && !duel.GameOver) duel.Winner = 1 - intent.AffectedSide;
            duel.LastDeckFlow = new(intent.SourceResourceId, command.Side, intent.AffectedSide,
                intent.MaximumCount, command.Drawn, command.Drawn, 0, 0, shortfall);
            return new(CommandOutcome.Applied);
        }
    }
}
