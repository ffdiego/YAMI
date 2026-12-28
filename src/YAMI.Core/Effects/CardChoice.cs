using YAMI.Cards;

namespace YAMI.Core;

/// <summary>One field card (a monster or a Spell/Trap) a player may pick for a card's choice step.</summary>
public sealed record CardChoiceOption(CardTarget Target, FieldMonster? Monster, FieldSpellTrap? SpellTrap = null);

/// <summary>A card effect waiting for its chooser to pick a field card (A10).</summary>
public sealed record PendingCardChoice(long Id, int Owner, Card Source, IReadOnlyList<CardChoiceOption> Options,
    Func<CardChoiceOption, int> CpuPreference, bool MayDecline = false, string? Prompt = null)
{
    public bool PicksSpellTrap => Options.Any(option => option.SpellTrap is not null);
    public bool PicksMonster => Options.Any(option => option.Monster is not null);
}

/// <summary>The chooser's answer to a pending card choice (null target: declined).</summary>
public sealed record ResolveCardChoiceCommand(int Side, long ChoiceId, CardTarget? Target) : DuelCommand(Side);

public sealed partial class Duel
{
    public PendingCardChoice? PendingCardChoice { get; private set; }

    // Where the paused effect resumes once the choice is answered.
    private (Card Source, Action<CardChoiceOption?> Answer, IEnumerator<EffectStep> Steps, Func<ActionContinuationStep>? After)? cardChoiceResume;
    private long nextCardChoiceId;
    private bool admittingCardChoice;

    // Card events raised by state changes; the executor offers responses after each command.
    private readonly List<(DuelEventView View, Card? Card)> raisedEvents = [];

    // Summons, damage and discards so far: a trigger that asks for its own arrival among the latest events counts them (005965E0; for
    // the discards, demo duels 1797971802 #209-214 and 1797948335: Beast of Gilfer first or last of Delinquent Duo's two).
    private int summonsAndDamage;

    internal void RaiseEvent(DuelEventView e, Card? card = null)
    {
        if (e.Kind is DuelEventKind.MonsterSummoned or DuelEventKind.DamageTaken) summonsAndDamage++;
        // 00573E30 and the other ways off the field: a monster on its owner's own field.
        if (e.Kind == DuelEventKind.MonsterSentToGraveyard && e.FieldSide == e.Side) lostMonsterTurn[e.Side] = Turn;
        raisedEvents.Add((e, card));
    }

    /// <summary>Sets the events raised so far aside, so a command that runs before their response window does not offer them.</summary>
    internal (DuelEventView View, Card? Card)[] HoldRaisedEvents()
    {
        var held = raisedEvents.ToArray();
        raisedEvents.Clear();
        return held;
    }

    // The last discard of the chain being resolved, whose window waits for its end.
    private DuelEventView? discardWindow;

    private ActionContinuationStep RunOwnTriggers(Queue<(Card Card, int Side, IEnumerator<EffectStep> Steps)> pending,
        Func<ActionContinuationStep>? after = null, bool chain = false)
    {
        if (chain) return RunOwnTriggerChain(pending, after);
        while (pending.Count > 0 && !GameOver)
        {
            var (card, side, steps) = pending.Dequeue();
            if (!steps.MoveNext()) continue;
            var started = Prepend(steps.Current, steps);
            return CardEffectShown(card, side) is { } show
                ? new([show], shown => RunSteps(card, started, () => RunOwnTriggers(pending, after)))
                : RunSteps(card, started, () => RunOwnTriggers(pending, after));
        }
        return after?.Invoke() ?? new([]);
    }

    /// <summary>
    /// Own triggers from one event that form a chain (<paramref name="pending"/> in resolution order, the last link
    /// first). Each card's activation is shown in link order, then the link numbers (0A), and each link is released
    /// (0B) before it resolves, without showing its activation again (esgota-cartas: after Raigeki, 0x72 for Witch of
    /// the Black Forest and Sangan, <c>0A 14 1</c>, <c>0A 14 2</c>, <c>0B 14 2</c> and Sangan's search, <c>0B 14 1</c>
    /// and the Witch's). A trigger with nothing to do is no link; with fewer than two links they run one by one.
    /// </summary>
    private ActionContinuationStep RunOwnTriggerChain(Queue<(Card Card, int Side, IEnumerator<EffectStep> Steps)> pending,
        Func<ActionContinuationStep>? after)
    {
        var links = new List<(Card Card, int Side, IEnumerator<EffectStep> Steps, ShowCardEffectCommand? Show)>();
        while (pending.Count > 0)
        {
            var (card, side, steps) = pending.Dequeue();
            if (steps.MoveNext()) links.Add((card, side, Prepend(steps.Current, steps), CardEffectShown(card, side)));
        }
        foreach (var (card, side, steps, _) in links) pending.Enqueue((card, side, steps));
        if (links.Count < 2 || links.Any(link => link.Show is null) || GameOver) return RunOwnTriggers(pending, after);
        pending.Clear();
        int count = links.Count;
        ActionContinuationStep Resolve(int index)
        {
            if (index >= count || GameOver) return after?.Invoke() ?? new([]);
            var (card, _, steps, show) = links[index];
            return new([new ReleaseChainLinkCommand(show!.Side, show.Source, count - index)],
                released => RunSteps(card, steps, () => Resolve(index + 1)));
        }
        var shown = links.AsEnumerable().Reverse().Select(link => link.Show!).ToList();
        return new([.. shown, new ShowChainLinksCommand(shown[0].Side, [.. shown.Select(show => show.Source)])], _ => Resolve(0));
    }

    internal void RestoreRaisedEvents((DuelEventView View, Card? Card)[] held) => raisedEvents.InsertRange(0, held);

    private void RaiseMonsterEvent(DuelEventKind kind, int side, int slot, bool specialSummon = false,
        bool flipSummon = false, CardZone? summonedFrom = null)
    {
        if (Monsters[side, slot] is not Card monster) return;
        if (kind == DuelEventKind.MonsterSummoned) RecordSummon(side);
        if (specialSummon && NormalSummonRules.RequiresSpecialSummon(monster)) properlySummoned.Add(monster);
        var view = Monster(side, slot, monster);
        RaiseEvent(new(kind, side)
        {
            Card = view.Card, Monster = view, SpecialSummon = specialSummon, FlipSummon = flipSummon,
            SummonedFrom = summonedFrom, CardOwner = OriginalOwner(monster) ?? side,
        }, monster);
    }

    // Face-up Spells/Traps that left the field with an effect for it (Toon World).
    private readonly List<(Card Card, int Owner, Card? Linked, bool Destroyed)> leftField = [];

    private FieldMonster? MonsterViewOf(Card card)
    {
        for (int side = 0; side < 2; side++)
            for (int slot = 0; slot < 5; slot++)
                if (ReferenceEquals(Monsters[side, slot], card)) return Monster(side, slot, card);
        return null;
    }

    internal void OfferRaisedEvents(IActionCommandSink followups)
    {
        foreach (var (card, owner, linked, destroyed) in leftField.ToArray())
        {
            var ctx = new YAMI.Cards.EffectContext(CardEffects.Info(card), owner, CardZone.Graveyard, DestroyedByBattle: false)
                { Board = Board(), Destroyed = destroyed, LinkedMonster = linked is null ? null : MonsterViewOf(linked) };
            var steps = CardRegistry.For(card.Id).OnLeftField(ctx).GetEnumerator();
            followups.ScheduleContinuation(start => StartMonsterEffect(card, owner, steps));
        }
        leftField.Clear();
        DestroyOrphanedSpellTrapLinks(followups);
        if (raisedEvents.Count == 0) return;
        var events = raisedEvents.ToArray();
        raisedEvents.Clear();
        var ownTriggers = new Queue<(Card Card, int Side, IEnumerator<EffectStep> Steps)>();
        // Several monsters' own triggers from one destruction form a chain, so the last one resolves first (esgota-cartas 513-528:
        // Witch of the Black Forest is link 1 and Sangan, link 2, picks first).
        bool chained = events.Count(e => e.Card is not null && e.View.Kind == DuelEventKind.MonsterSentToGraveyard &&
            CardRegistry.For(e.Card.Id) is EffectMonster && Overrides(e.Card, nameof(CardBehavior.OnSentToGraveyard))) >= 2;
        if (chained) Array.Reverse(events);
        var destroyWindowAsked = new HashSet<CardTarget>();
        foreach (var (e, card) in events)
        {
            // The card's own trigger first (e.g. Sangan), then the Trap response window.
            if (card is not null && CardRegistry.For(card.Id) is EffectMonster monster &&
                e.Kind is DuelEventKind.MonsterSentToGraveyard or DuelEventKind.MonsterSummoned or DuelEventKind.MonsterChangedToDefense
                    or DuelEventKind.MonsterChangedToAttack or DuelEventKind.MonsterControlChanged
                    or DuelEventKind.EquipmentAttached)
            {
                var ctx = new YAMI.Cards.EffectContext(CardEffects.Info(card), e.Side, CardZone.Field, e.ByBattle)
                    { Board = Board(), WasFlipped = e.WasFlipped, Destroyed = e.Destroyed, SelfOnField = e.Monster, EffectOfSide = e.EffectOfSide };
                var steps = (e.Kind switch
                {
                    DuelEventKind.MonsterSummoned => monster.OnSummoned(ctx, e),
                    DuelEventKind.MonsterChangedToDefense => monster.OnChangedToDefense(ctx),
                    DuelEventKind.MonsterChangedToAttack => monster.OnChangedToAttack(ctx),
                    DuelEventKind.MonsterControlChanged => monster.OnControlChanged(ctx, e),
                    DuelEventKind.EquipmentAttached => monster.OnEquipped(ctx, e),
                    _ => monster.OnSentToGraveyard(ctx),
                }).GetEnumerator();
                int side = e.Side;
                // One trigger finishes (its picks included) before the next starts: a pick is a legacy choice that does not hold the queue.
                if (ownTriggers.Count == 0) followups.ScheduleContinuation(_ => RunOwnTriggers(ownTriggers, chain: chained));
                ownTriggers.Enqueue((card, side, steps));
            }
            // A card's own trigger on reaching its Graveyard from anywhere (Cockroach Knight).
            if (card is not null && e.Kind == DuelEventKind.CardSentToGraveyard &&
                Overrides(card, nameof(CardBehavior.OnArrivedInGraveyard)))
            {
                var ctx = new YAMI.Cards.EffectContext(CardEffects.Info(card), e.Side, CardZone.Graveyard, false) { Board = Board(), Arrival = e, Overtaken = () => summonsAndDamage != e.Moment };
                var arrival = (card, e.Side, CardRegistry.For(card.Id).OnArrivedInGraveyard(ctx).GetEnumerator());
                // Sent there in the middle of an effect or chain (Delinquent Duo's random discard): it waits for it to finish.
                if (TriggersWait) deferredArrivals.Enqueue(arrival);
                else
                {
                    if (ownTriggers.Count == 0) followups.ScheduleContinuation(_ => RunOwnTriggers(ownTriggers, chain: chained));
                    ownTriggers.Enqueue(arrival);
                }
            }
            // Face-up cards that react to the event (continuous triggers): together, one chain.
            var watchers = EventWatchers().Select(watcher => (watcher.Card, watcher.At, e)).ToList();
            if (watchers.Count > 0 && TriggersWait)
                deferredTriggers.AddRange(watchers); // joins what the open chain will hand on
            else if (watchers.Count > 0)
                followups.ScheduleContinuation(start => RunTriggers(watchers));
            if (e.Kind == DuelEventKind.CardsDrawn && drawWatches.Any(w => w.Victim == e.Side && Turn >= w.FirstTurn && Turn <= w.LastTurn))
            {
                int drawnSide = e.Side, drawnCount = Math.Max(1, e.Amount);
                followups.ScheduleContinuation(_ => CheckWatchedDraws(drawnSide, drawnCount));
            }
            // No native response window is known for a Life Point gain; only face-up cards hear it. A card sent to a Graveyard
            // opens one only when it was destroyed on the field (native event 0x1C, 00576B30: Gust and Driving Snow, 00581790) or
            // discarded by an effect, not as a cost (0x1E, 005759A0: Forced Requisition), once the card that did it is through.
            if (e is { Kind: DuelEventKind.CardSentToGraveyard, Discarded: true } && openChain is { } chain)
            {
                if (chain.Resolving) discardWindow = e;
                continue;
            }
            // An equip opens one (event 0x1A with command 0xB2, 005749B0: Armored Glass, 005818C0).
            // Several monsters destroyed at once by an effect open one window, not one per monster (perdi RznMX1 849-863: Dark
            // Hole's nine 0x79, then a single 0x0E pair before its 0x8F; the App asked a Set Respect Play nine times): a later
            // event of the batch is offered only for candidates the earlier windows did not already ask.
            if (e is { Kind: DuelEventKind.MonsterSentToGraveyard, ByBattle: false } &&
                EventResponders(e).ToList() is var responders && responders.Count > 0 && responders.All(destroyWindowAsked.Contains))
                continue;
            if (e is { Kind: DuelEventKind.MonsterSentToGraveyard, ByBattle: false })
                destroyWindowAsked.UnionWith(EventResponders(e));
            // Only the last event waits for a window (00598590 replaces the one before): the battle still has to destroy the monster whose
            // FLIP summoned this one, and that takes its place (demo duel 1797967414 #380-433, Morphing Jar #2).
            if (e is { Kind: DuelEventKind.MonsterSummoned, SpecialSummon: true } && queuedBattleReveal is { FlipOpened: true } && queuedBattleRemoved[1] is not null)
                continue;
            if (e.Kind is not (DuelEventKind.LifePointsGained or DuelEventKind.CardSentToGraveyard) ||
                e is { Kind: DuelEventKind.CardSentToGraveyard, FieldSide: not null } or { Kind: DuelEventKind.CardSentToGraveyard, Discarded: true, ByHandLimit: false })
                OfferEventResponses(e, followups, e is { Kind: DuelEventKind.MonsterSentToGraveyard, ByBattle: true } ? ResolveDeclaredRevivals : null);
        }
    }

    internal bool DrawsWatched(int side) => TurnDrawWatched(side, Turn);

    private bool watchedDrawsChecked;

    // Effect draws watched by Crush Card (replaycomrelinquishe 444-454, Wx9njs: Pot of Greed): the 0x73 notice once
    // before the draws, then after each draw that card is shown (0x75/0x1F) and destroyed (0x79) when it qualifies; the
    // effect goes on (Graverobber's 0x73 and 0x43) and the hand is shuffled (0xC6) when the CardsDrawn event is handled.
    internal ActionContinuationStep SplitWatchedDraws(IReadOnlyList<DuelCommand> commands, ActionContinuation? next)
    {
        int first = -1;
        for (int i = 0; i < commands.Count && first < 0; i++)
            if (commands[i] is DrawCommand draw && DrawsWatched(draw.Side)) first = i;
        if (first < 0) return new(commands, next);
        int side = commands[first].Side;
        ActionContinuationStep DrawAt(int i) => new([commands[i]], _ =>
        {
            var shown = ShowLastDrawn(side);
            int following = i + 1;
            if (following < commands.Count && commands[following] is DrawCommand again && again.Side == side)
                return new(shown, _ => DrawAt(following));
            watchedDrawsChecked = true;
            return new([.. shown, .. commands.Skip(following)], next);
        });
        return new([.. commands.Take(first), new AutomaticEffectNoticeCommand(side, DrawWatcher(side, Turn)!)], _ => DrawAt(first));
    }

    private List<DuelCommand> ShowLastDrawn(int side)
    {
        var shown = new List<DuelCommand>();
        int index = hands[side].Count - 1;
        if (GameOver || index < 0 || !TryCaptureCardTarget(side, DuelZone.Hand, index, out var target)) return shown;
        int minAttack = drawWatches.Where(w => w.Victim == side && Turn >= w.FirstTurn && Turn <= w.LastTurn).Min(w => w.MinAttack);
        shown.Add(new RevealHandCardCommand(side, target));
        if (hands[side][index] is { IsMonster: true } drawn && CardEffects.Info(drawn).Attack >= minAttack)
            shown.Add(new DiscardCommand(side, target) { DestroyedByEffect = true });
        return shown;
    }

    /// <summary>The Crush Card that watches the given player's draws on the given turn; the presentation shows it before that turn's draw.</summary>
    public Card? DrawWatcher(int side, int turn) => drawWatches.FirstOrDefault(w => w.Victim == side && turn >= w.FirstTurn && turn <= w.LastTurn).Source;

    public bool TurnDrawWatched(int side, int turn) => drawWatches.Any(w => w.Victim == side && turn >= w.FirstTurn && turn <= w.LastTurn);

    // Crush Card: the cards just drawn are looked at; each monster with enough ATK is destroyed, then the hand is shuffled
    // (replaycomrelinquishe 280-284: 073, the draw, 075/01F for the card seen, 079 when destroyed, 0C6).
    private ActionContinuationStep CheckWatchedDraws(int side, int count)
    {
        // Effect draws already showed each card right after its draw (SplitWatchedDraws): only the shuffle is left.
        if (watchedDrawsChecked)
        {
            watchedDrawsChecked = false;
            return new([new ShuffleHandCommand(side)]);
        }
        int minAttack = drawWatches.Where(w => w.Victim == side && Turn >= w.FirstTurn && Turn <= w.LastTurn).Min(w => w.MinAttack);
        var commands = new List<DuelCommand>();
        int start = Math.Max(0, hands[side].Count - count);
        for (int i = start; i < hands[side].Count; i++)
            if (TryCaptureCardTarget(side, DuelZone.Hand, i, out var target))
            {
                commands.Add(new RevealHandCardCommand(side, target));
                if (hands[side][i] is { IsMonster: true } drawn && CardEffects.Info(drawn).Attack >= minAttack)
                    commands.Add(new DiscardCommand(side, target) { DestroyedByEffect = true });
            }
        commands.Add(new ShuffleHandCommand(side));
        return new(commands);
    }

    // A declared revival is paid for and scheduled once its declaration resolves: not if a response already took the monster out of
    // the Graveyard, and only if the player pays (the question comes now, not at the declaration).
    private ActionContinuationStep ResolveDeclaredRevivals()
    {
        while (declaredRevivals.Count > 0)
        {
            var (side, card, cost) = declaredRevivals[0];
            declaredRevivals.RemoveAt(0);
            int index = graves[side].FindIndex(held => ReferenceEquals(held, card));
            if (index < 0 || Life[side] <= cost) continue;
            var ask = new PendingEffectDecision(++nextEffectDecisionId, side, card, EffectDecisionKind.PayLifePointsForRevival, cost, Turn);
            return new([], answer =>
            {
                int before = Life[side];
                bool pays = answer == EffectDecisionAnswer.Accept && Life[side] > cost;
                effectDecisionHistory.Add(new(ask.Id, side, ask.Kind, answer ?? EffectDecisionAnswer.Decline, Turn, before, pays ? before - cost : before));
                int now = graves[side].FindIndex(held => ReferenceEquals(held, card));
                if (!pays || now < 0 || !TryCaptureCardTarget(side, DuelZone.Graveyard, now, out var target)) return ResolveDeclaredRevivals();
                return new([new DamageCommand(side, cost) { Paid = true }, new ScheduleStandbyRevivalCommand(side, target)], flushed => ResolveDeclaredRevivals());
            }, ask);
        }
        return new([]);
    }

    // Triggers of face-up cards raised while another effect is paused for a choice, or while
    // a chain is open: they wait, and all of them form one chain once that has finished
    // (maintainer replay, 30/11/2026: two Card of Safe Return, then two Appropriate payouts,
    // each pair a chain of 2 resolved last first).
    private readonly List<(Card Card, CardTarget At, DuelEventView Event)> deferredTriggers = [];

    private bool EffectPaused => PendingCardSelection is not null || PendingCardChoice is not null;

    private bool TriggersWait => EffectPaused || openChain is not null;

    // The event whose window a chain of triggers already took.
    private DuelEventView? windowTaken;

    private ActionContinuationStep RunTriggers(IReadOnlyList<(Card Card, CardTarget At, DuelEventView Event)> triggers,
        Func<ActionContinuationStep>? after = null)
    {
        if (TriggersWait)
        {
            deferredTriggers.AddRange(triggers);
            return after?.Invoke() ?? new([]);
        }
        // A card triggers when its reaction has steps; it is read again when its link resolves.
        IEnumerable<EffectStep> Reaction(Card card, CardTarget at, DuelEventView e) =>
            CardRegistry.For(card.Id).OnDuelEvent(ActivationContext(card, at.Side, at), e);
        var links = new List<(CardTarget At, Card Card, Func<IEnumerable<EffectStep>> Steps)>();
        DuelEventView? heard = null;
        // The turn player's cards are linked first, so the other player's resolve first.
        // A card that heard two events is two links (two Appropriate payouts in the replay).
        foreach (var (card, at, e) in triggers.OrderBy(trigger => trigger.At.Side == ActivePlayer ? 0 : 1))
        {
            if (!TryResolveCardTarget(at, out _, out var still) || !ReferenceEquals(still, card) ||
                !Reaction(card, at, e).Any())
                continue;
            links.Add((at, card, () => Reaction(card, at, e)));
            heard = e;
        }
        if (heard is null) return after?.Invoke() ?? new([]);
        // A summon is still waiting for its window: a card made for it joins this chain, and the window does not open again (demo duel
        // 1797971144 #240-259: Torrential Tribute onto Card of Safe Return, both about the revived monster). A draw's opens after the chain
        // (perdi-por-cartas 161-169: Solemn Wishes, then Royal Decree).
        var chain = heard is { Kind: DuelEventKind.MonsterSummoned } summon
            ? new Chain(() => EventResponders(summon), (card, at) => EventSteps(card, at, summon), after, null) { Answered = summon }
            : new Chain(() => [], (card, at) => [], after, null);
        return chain.BeginTriggers(this, links);
    }

    // OnArrivedInGraveyard triggers raised while an effect was paused or a chain open; they run before the waiting face-up triggers.
    private readonly Queue<(Card Card, int Side, IEnumerator<EffectStep> Steps)> deferredArrivals = new();

    private bool HasDeferredTriggers => deferredTriggers.Count > 0 || deferredArrivals.Count > 0;

    private ActionContinuationStep FlushDeferredTriggers(Func<ActionContinuationStep>? after)
    {
        if (deferredArrivals.Count > 0)
        {
            var arrivals = new Queue<(Card Card, int Side, IEnumerator<EffectStep> Steps)>(deferredArrivals);
            deferredArrivals.Clear();
            return RunOwnTriggers(arrivals, () => FlushDeferredTriggers(after));
        }
        var pending = deferredTriggers.ToList();
        deferredTriggers.Clear();
        return RunTriggers(pending, after);
    }

    private List<(Card Card, CardTarget At)> EventWatchers()
    {
        var found = new List<(Card, CardTarget)>();
        for (int side = 0; side < 2; side++)
        {
            for (int slot = 0; slot < 5; slot++)
                if (Monsters[side, slot] is Card monster && !MonsterFaceDown[side, slot] &&
                    Overrides(monster, nameof(CardBehavior.OnDuelEvent)) &&
                    TryCaptureCardTarget(side, DuelZone.Monster, slot, out var at))
                    found.Add((monster, at));
            for (int slot = 0; slot < 5; slot++)
                if (Spells[side, slot] is Card spell && !SpellFaceDown[side, slot] &&
                    !CardEffectsNegated(spell, side) && Overrides(spell, nameof(CardBehavior.OnDuelEvent)) &&
                    TryCaptureCardTarget(side, DuelZone.SpellTrap, slot, out var at))
                    found.Add((spell, at));
        }
        return found;
    }

    internal List<CardChoiceOption> ChoiceOptions(ChooseMonster choose, Card? source = null)
    {
        var options = new List<CardChoiceOption>();
        foreach (var monster in Board().Monsters)
            if (!IsMarkedForBattleDestruction(monster.Side, monster.Slot) && (choose.IgnoresShield || !monster.Shielded) &&
                !(source is { ClassCode: 22 } && !choose.IgnoresShield && monster.UnaffectedBySpells) &&
                choose.Filter(monster) &&
                TryCaptureCardTarget(monster.Side, DuelZone.Monster, monster.Slot, out var target))
                options.Add(new(target, monster));
        return options;
    }

    private List<CardChoiceOption> ChoiceOptions(ChooseSpellTrap choose)
    {
        var options = new List<CardChoiceOption>();
        foreach (var card in Board().SpellTraps)
            if (choose.Filter(card) && TryCaptureCardTarget(card.Side, card.IsFieldSpell ? DuelZone.FieldSpell : DuelZone.SpellTrap,
                    card.IsFieldSpell ? 0 : card.Slot, out var target))
                options.Add(new(target, null, card));
        return options;
    }

    private ActionContinuationStep OpenCardChoice(Card source, int chooser, IReadOnlyList<CardChoiceOption> options,
        Func<CardChoiceOption, int> cpuPreference, bool optional, Action<CardChoiceOption?> answer,
        IEnumerator<EffectStep> steps, Func<ActionContinuationStep>? after, string? prompt = null)
    {
        PendingCardChoice = new(++nextCardChoiceId, chooser, source, options, cpuPreference, optional, prompt);
        cardChoiceResume = (source, answer, steps, after);
        return new([]);
    }

    internal bool CanAdmitCardChoice() => admittingCardChoice &&
        (PendingCardChoice is not null || PendingCardSelection is not null);

    /// <summary>Answer the pending choice with one of its options.</summary>
    public bool TrySubmitCardChoice(PendingCardChoice choice, CardTarget? target, out string message,
        ActionOrigin origin = ActionOrigin.Player)
    {
        message = "Choose one of the highlighted cards.";
        if (!ReferenceEquals(PendingCardChoice, choice) || primitiveActionQueue is not { IsBusy: false } queue ||
            (target is null ? !choice.MayDecline : !choice.Options.Any(option => option.Target == target)))
            return false;
        admittingCardChoice = true;
        try { queue.Enqueue(new ResolveCardChoiceCommand(choice.Owner, choice.Id, target), origin); }
        finally { admittingCardChoice = false; }
        message = "Choice admitted.";
        return true;
    }

    public bool TrySubmitCardChoice(PendingCardChoice choice, int side, int slot, out string message,
        ActionOrigin origin = ActionOrigin.Player)
    {
        message = "Choose one of the highlighted cards.";
        return TryCaptureCardTarget(side, DuelZone.Monster, slot, out var target) &&
            TrySubmitCardChoice(choice, target, out message, origin);
    }

    /// <summary>Pick a Spell/Trap Zone (slot 0-4) or the Field Spell Zone (slot 5).</summary>
    public bool TrySubmitSpellTrapChoice(PendingCardChoice choice, int side, int slot, out string message,
        ActionOrigin origin = ActionOrigin.Player)
    {
        message = "Choose one of the highlighted cards.";
        return TryCaptureCardTarget(side, slot == 5 ? DuelZone.FieldSpell : DuelZone.SpellTrap, slot == 5 ? 0 : slot, out var target) &&
            TrySubmitCardChoice(choice, target, out message, origin);
    }

    /// <summary>Pick nothing, when the effect allows it.</summary>
    public bool TryDeclineCardChoice(PendingCardChoice choice, out string message, ActionOrigin origin = ActionOrigin.Player) =>
        TrySubmitCardChoice(choice, null, out message, origin);

    private CommandResult ResolveCardChoice(ResolveCardChoiceCommand command, IActionCommandSink followups)
    {
        CardChoiceOption? picked = null;
        if (PendingCardChoice is not { } choice || choice.Id != command.ChoiceId || cardChoiceResume is not { } resume ||
            (command.Target is { } target ? (picked = choice.Options.FirstOrDefault(option => option.Target == target)) is null
                                          : !choice.MayDecline))
            return new(CommandOutcome.Rejected, "No matching pending choice.");
        PendingCardChoice = null;
        cardChoiceResume = null;
        // The pick is re-read now: the card may have changed since the choice opened.
        resume.Answer(picked is null ? null : Reread(picked));
        followups.ScheduleContinuation(answer => RunSteps(resume.Source, resume.Steps, resume.After));
        return new(CommandOutcome.Applied);
    }

    private CardChoiceOption? Reread(CardChoiceOption picked)
    {
        if (!TryResolveCardTarget(picked.Target, out int slot, out var card)) return null;
        if (picked.Monster is not null) return picked with { Monster = Monster(picked.Target.Side, slot, card) };
        bool field = picked.Target.Zone == DuelZone.FieldSpell;
        return picked with { SpellTrap = new(picked.Target.Side, field ? 5 : slot, CardEffects.Info(card),
            field ? FieldSpellFaceDown[picked.Target.Side] : SpellFaceDown[picked.Target.Side, slot], field) };
    }
}
