using YAMI.Cards;

namespace YAMI.Core;

public sealed partial class Duel
{
    /// <summary>A random pick runs through this side's hand (0x21) before the picked card leaves.</summary>
    public event Action<int>? HandRouletteShown;

    // Native 00578540: the monster that inflicted battle damage acts after the Life Points drop (0x43) and before the battle
    // explosion (0x7C) of a monster destroyed in the same battle (jam 648-658, Drill Bug).
    private static bool ActsOnBattleDamage(Card source) => Overrides(source, nameof(EffectMonster.OnBattleDamageInflicted));

    private ActionContinuationStep BattleDamageInflicted(Card source, int controller, Func<ActionContinuationStep> after)
    {
        int zone = GameOver ? -1 : Enumerable.Range(0, 5).FirstOrDefault(slot => ReferenceEquals(Monsters[controller, slot], source) && !MonsterFaceDown[controller, slot], -1);
        if (zone < 0 || Prohibited(source, onField: true) || CardRegistry.For(source.Id) is not EffectMonster monster) return after();
        var context = new EffectContext(CardEffects.Info(source), controller, CardZone.Field, true) { Board = Board(), SelfOnField = Monster(controller, zone, source) };
        var steps = monster.OnBattleDamageInflicted(context).GetEnumerator();
        if (!steps.MoveNext()) return after();
        var started = Prepend(steps.Current, steps);
        return CardEffectShown(source, controller) is { } show
            ? new([show], _ => RunSteps(source, started, after)) : RunSteps(source, started, after);
    }

    /// <returns>The planned hit, for the battle result's Life Points ramp (a plan: Kuriboh can still cancel it).</returns>
    private DamageCommand[] EnqueueDirectBattleDamage(Card source, int controller, int damage, IActionBatchSink queue)
    {
        if (damage <= 0 || BattleDamagePrevented(1 - controller)) return [];
        DuelCommand[] hit = [new DamageCommand(1 - controller, damage) { Battle = true, DirectAttack = true }];
        ActionContinuationStep Inflicted() => BattleDamageInflicted(source, controller, () => new([]));
        bool acts = ActsOnBattleDamage(source);
        int damaged = 1 - controller;
        int guardIndex = GameOver ? -1 : hands[damaged].FindIndex(card => CardEffects.Behavior(card).CancelsBattleDamageFromHand);
        if (guardIndex < 0)
        {
            queue.EnqueueBatch(hit);
            if (acts) queue.ScheduleContinuation(_ => Inflicted());
            return hit.OfType<DamageCommand>().ToArray();
        }
        // Kuriboh against a direct attack: asked before the Life Points drop, as in a monster battle (exodia2 624-630);
        // a cancelled hit also skips the effects that need the damage.
        var guard = hands[damaged][guardIndex];
        bool cancelled = false;
        IEnumerable<YAMI.Cards.EffectStep> Ask()
        {
            var confirm = new YAMI.Cards.Confirm(damaged);
            yield return confirm;
            cancelled = confirm.Accepted;
            if (cancelled && hands[damaged].FindIndex(card => ReferenceEquals(card, guard)) is >= 0 and int at)
                yield return new YAMI.Cards.Discard(new YAMI.Cards.ZoneCard(damaged, YAMI.Cards.CardZone.Hand, at, CardEffects.Info(guard)));
        }
        queue.ScheduleContinuation(_ => ShowBeforeGuardDiscard(RunSteps(guard, Ask().GetEnumerator(), () => cancelled ? new([]) : new(hit, acts ? _ => Inflicted() : null)), () => cancelled, damaged, guard));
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
        // Drill Bug: the whole Deck is shuffled with the card still in it, then the card moves to the top.
        private CommandResult PlaceOnDeckTop(PlaceOnDeckTopCommand command, IActionCommandSink followups)
        {
            var deck = duel.decks[command.Side].ToList();
            int at = deck.FindIndex(card => card.Id == command.ResourceId);
            if (at < 0) return new(CommandOutcome.Skipped, "The card is no longer in the Deck.");
            var all = deck.ToArray();
            Duel.ShuffleLikeNative(all, duel.NextShuffleSeed());
            var placed = deck[at];
            duel.decks[command.Side].Clear();
            duel.decks[command.Side].Enqueue(placed);
            foreach (var card in all.Where(card => !ReferenceEquals(card, placed))) duel.decks[command.Side].Enqueue(card);
            duel.DeckShuffled?.Invoke(command.Side);
            // Native 0x6C, then the top card turns over, 0xF1 15 and turns back (0x20 twice): jam BMbYGj, 4 times.
            followups.Enqueue(new RevealDeckTopCommand(command.Side, TurnBack: true));
            return new(CommandOutcome.Applied);
        }
    }
}
