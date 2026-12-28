namespace YAMI.Core;

/// <summary>
/// A rule request is independent of how it is shown (raylib, AI, or replay).
/// Optional costs and effects share the same decision lifecycle.
/// </summary>
/// <summary><see cref="SummonPosition"/>: Accept = Attack, Decline = Defense (native window 0xF7, index 0/1).</summary>
/// <summary><see cref="CoinCall"/>: Accept calls Heads, Decline calls Tails.</summary>
/// <summary><see cref="Notice"/>: a card's native text with OK only; any answer goes on.</summary>
public enum EffectDecisionKind { PayLifePointsForRevival, ActivateCard, OptionalEffect, SummonPosition, CoinCall, RitualTribute, Notice, ChooseOption,
    /// <summary>Pick <see cref="PendingEffectDecision.OptionCount"/> Attributes among <see cref="PendingEffectDecision.AttributeMask"/>:
    /// the answer's option is the picked mask (window type 5, 00442640); Accept alone takes the CPU's mask.</summary>
    ChooseAttributes,
    /// <summary>Pick one Monster Type: the answer's option is the Type's index 0-19 (class code − 1; window type 4,
    /// 00441C90); Accept alone takes the CPU's Type (<see cref="PendingEffectDecision.DefaultOption"/>, −1 = none).</summary>
    ChooseMonsterType,
    /// <summary>Point at a free Monster Card Zone: the answer's option is side * 5 + slot, one of the bits of
    /// <see cref="PendingEffectDecision.AttributeMask"/>; Accept alone takes <see cref="PendingEffectDecision.DefaultOption"/>.</summary>
    ChooseMonsterZone }
public enum EffectDecisionAnswer { Accept, Decline }
public enum EffectPromptMode { Ask, Automatic, Off }

/// <param name="Choices">
/// ActivateCard only: every Set card this player may activate now. The native
/// window asks once ("activate a card?"); on yes the player picks one of these
/// on the field. <paramref name="Source"/> is the first choice.
/// </param>
public sealed record PendingEffectDecision(
    long Id, int Owner, Card Source, EffectDecisionKind Kind, int LifePointCost, int CreatedTurn,
    IReadOnlyList<CardTarget>? Choices = null, ActivationPrompt? Prompt = null)
{
    /// <summary>RitualTribute only: the stars the Ritual asks for (window type 9, 00441780).</summary>
    public int RitualRequiredLevel { get; init; }

    /// <summary>ActivateCard after a duel event: the event the candidates answer (what the CPU weighs).</summary>
    public YAMI.Cards.DuelEventView? Event { get; init; }

    /// <summary>RitualTribute only: the stars still to match (00599840).</summary>
    public int RitualRemainingLevel { get; init; }

    /// <summary>SummonPosition only: the Defense option is face-down.</summary>
    public bool DefenseFaceDown { get; init; }

    /// <summary>OptionalEffect: the card's own question (native dlg text), instead of dlg 0xFA.</summary>
    public string? Text { get; init; }

    /// <summary>The answer a CPU-owned decision gives, when the card fixes it.</summary>
    public EffectDecisionAnswer? CpuAnswer { get; init; }

    /// <summary>ChooseOption only: how many options (buttons) the window has; <see cref="Text"/> lists them on its last lines.</summary>
    public int OptionCount { get; init; }

    /// <summary>ChooseOption only: the option an Accept without an explicit option takes (the CPU's).</summary>
    public int DefaultOption { get; init; }

    /// <summary>ChooseAttributes: the Attributes offered (bit n = Attribute n + 1). ChooseMonsterZone: the zones offered (bit = option).</summary>
    public int AttributeMask { get; init; }

    /// <summary>ChooseOption only: the option the window's cancel gives (native default answer ≥ 0); null: no cancel.</summary>
    public int? CancelOption { get; init; }
}

/// <summary>
/// The event behind a native "activate a card?" question. 00597B50 turns the
/// latest registered event into the first line (e.g. "Your opponent has
/// declared battle."), followed by dlg 0x10D. Presentation picks the text.
/// </summary>
public enum ActivationPromptEvent
{
    Summoned, FlipSummoned, SpecialSummoned, MonsterSet, PositionChanged,
    BattleDeclared, BattleDamage, Damage, SentToGraveyard, TurnEnding, BattlePhaseEnding, CardsDrawn,
    /// <summary>00597B50 case 0x1C with the hand as destination: dlg 0xC7.</summary>
    ReturnedToHand,
    /// <summary>00597B50 case 0x1C with the destroyed bit (0x4000): dlg 0x10B.</summary>
    DestroyedOnField,
    /// <summary>00597B50 case 0x1A (an Equip Card attached, registered with command 0xB2 by 005749B0): dlg 0xC4.</summary>
    Equipped,
    /// <summary>"&lt;card&gt; is activated. Chain another card?" (dlg 8, or 7 for a monster's effect).</summary>
    ChainLink,
    /// <summary>00597B50 case 0x1E: dlg 0xC9/0xCA.</summary>
    Discarded,
    /// <summary>00597B50 case 0x13, before the damage: dlg 0xB1 with the attacked monster; no line for a direct attack.</summary>
    BattleStep,
    /// <summary>00597B50 case 0xD, once the ATK and DEF of the battle are calculated: dlg 0x10A with both.</summary>
    BattleCalculated,
}

/// <param name="Actor">The player who caused the event (for damage: the damaged player).</param>
/// <param name="ChainedTo">For <see cref="ActivationPromptEvent.ChainLink"/>: the card just activated; for
/// <see cref="ActivationPromptEvent.BattleStep"/>: the attacked monster.</param>
public sealed record ActivationPrompt(ActivationPromptEvent Event, int Actor, Card? ChainedTo = null)
{
    /// <summary>For <see cref="ActivationPromptEvent.BattleCalculated"/>: the attacker's ATK and what it meets.</summary>
    public (int Attack, int Opposing) Values { get; init; }
}

/// <summary>A promise to try to revive this exact Card occurrence, not any card with its ID.</summary>
public sealed record PendingDelayedRevival(long DecisionId, int Owner, Card Source, int DueTurn);

public sealed record EffectDecisionResolution(
    long Id, int Owner, EffectDecisionKind Kind, EffectDecisionAnswer Answer,
    int Turn, int LifeBefore, int LifeAfter);

/// <summary>
/// Presentation policy: Ask returns null. Off declines OPTIONAL effects; it never
/// silently pays a cost. Automatic requires an explicit decision strategy; absent
/// one, it conservatively declines instead of pretending to be native AI.
/// </summary>
public static class EffectDecisionPolicies
{
    public static EffectDecisionAnswer? Choose(
        EffectPromptMode mode, PendingEffectDecision request,
        Func<PendingEffectDecision, EffectDecisionAnswer>? automatic = null) =>
        // A position is never optional: it is asked unless an automatic strategy answers it.
        request.Kind == EffectDecisionKind.SummonPosition
            ? mode == EffectPromptMode.Automatic ? automatic?.Invoke(request) ?? EffectDecisionAnswer.Accept : null
            : mode switch
    {
        EffectPromptMode.Ask => null,
        EffectPromptMode.Off => EffectDecisionAnswer.Decline,
        EffectPromptMode.Automatic => automatic?.Invoke(request) ?? EffectDecisionAnswer.Decline,
        _ => throw new ArgumentOutOfRangeException(nameof(mode))
    };
}

public static class RevivalJamRules
{
    public const ushort ResourceId = 1405;
    public const int LifePointCost = 1000;

    // Paying exactly the remaining 1000 LP would reduce LP to 0; not an
    // eligible payment in this bounded experimental sandbox.
    public static bool MayPay(int lifePoints) => lifePoints > LifePointCost;
}
