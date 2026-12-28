using YAMI.Core;

/// <summary>
/// V71: where a Set Trap is offered. A Trap with no condition of its own (null availability in 005ED0A8) answers any window that takes a Trap (005976F0),
/// and event 0xD, once ATK and DEF are calculated, is a window of its own (005A2740).
/// </summary>
internal static class TrapWindowChecks
{
    static Card Monster(ushort id, uint attack, uint defense) => new(id, id, $"Monster {id}", "", (1u << 20) | (4u << 25) | (attack / 10u << 9) | defense / 10u);
    static Card Trap(ushort id) => new(id, id, $"Trap {id}", "", 21u << 20);

    // The player of side 1 attacks a Set monster of side 0, which has this Trap Set since the turn before.
    static (Duel Duel, List<ActivationPrompt> Asked) Attack(Card trap, Card attacker, Card defender, Func<ActivationPromptEvent, bool> accept)
    {
        Card draw = Monster(900, 1000, 1000);
        var duel = Duel.FromPartialObservation(0, [trap], [defender, null, null, null, null], [attacker, null, null, null, null], 8000,
            side0Deck: [draw, draw, draw], side1Deck: [draw, draw, draw]);
        duel.MonsterFaceDown[0, 0] = duel.DefensePosition[0, 0] = true;
        TurnFixture.SetFromHand(duel, 0, out _);
        var asked = new List<ActivationPrompt>();
        void Drain()
        {
            for (int tick = 0; tick < 400 && duel.Actions.IsBusy; tick++)
            {
                if (duel.Actions.PendingDecision is { } decision)
                {
                    if (decision.Kind != EffectDecisionKind.ActivateCard) { duel.Actions.SubmitDecision(decision.Id, EffectDecisionAnswer.Decline); continue; }
                    asked.Add(decision.Prompt!);
                    if (accept(decision.Prompt!.Event)) duel.Actions.SubmitDecision(decision.Id, EffectDecisionAnswer.Accept, decision.Choices![0]);
                    else duel.Actions.SubmitDecision(decision.Id, EffectDecisionAnswer.Decline);
                }
                duel.Actions.Tick();
            }
        }
        duel.TryQueueEndTurn(out _); Drain();
        duel.TryQueueTurnDraw(out _); Drain();
        duel.TryQueueBattlePhaseChange(true, out _); Drain();
        duel.TryQueueTargetedAttack(0, 0, out _); Drain();
        return (duel, asked);
    }

    public static void Run(Action<bool, string> check)
    {
        Card weak = Monster(901, 1000, 500), wall = Monster(902, 500, 2000);
        var (duel, asked) = Attack(Trap(1535), weak, wall, _ => true);
        check(asked is [{ Event: ActivationPromptEvent.BattleCalculated, Values: (1000, 2000) }], "V71: Destruction Punch is offered once, after the Set target is revealed and the battle calculated");
        check(duel.Life[1] == 7000 && duel.Life[0] == 8000 && duel.Monsters[1, 0] is null && duel.Monsters[0, 0] is not null && !duel.MonsterFaceDown[0, 0],
            "V71: the battle gives its damage, and then the attacker is destroyed");
        (duel, asked) = Attack(Trap(1535), weak, wall, _ => false);
        check(asked.Count == 1 && duel.Life[1] == 7000 && duel.Monsters[1, 0] is not null, "V71: a declined Destruction Punch leaves the battle as it was");
        (_, asked) = Attack(Trap(1535), Monster(903, 2500, 500), wall, _ => true);
        check(asked.Count == 0, "V71: it is not offered against an attacker that is not weaker");

        // Sanga, Kazejin and Suijin answer the same event, also when the attack has just revealed them; the attacker keeps its ATK.
        Card strong = Monster(904, 2400, 2000), guardian = Monster(371, 2400, 2200);
        (duel, asked) = Attack(Trap(1536), strong, guardian, step => step == ActivationPromptEvent.BattleCalculated);
        check(asked.Count(prompt => prompt.Event == ActivationPromptEvent.BattleCalculated) == 1 && asked[^1].Event == ActivationPromptEvent.BattleCalculated,
            "V72: Kazejin is asked once the battle is calculated, though it was Set");
        check(duel.Life[1] == 8000 - 2200 && duel.Monsters[0, 0] is not null && duel.AttackValue(1, 0) == 2400, "V72: the attacker's ATK counts as 0 in that battle only");

        foreach (ushort free in new ushort[] { 1145, 1305, 1055, 1099, 348 })
        {
            (_, asked) = Attack(Trap(free), weak, wall, _ => false);
            check(asked.Select(prompt => prompt.Event).SequenceEqual([ActivationPromptEvent.CardsDrawn, ActivationPromptEvent.BattleDeclared]),
                $"V71: Trap {free} has no condition of its own: offered at the opponent's draw and at the attack");
        }
    }
}
