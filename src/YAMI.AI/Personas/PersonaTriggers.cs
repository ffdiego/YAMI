using YAMI.Core;

namespace YAMI.AI;

/// <summary>
/// When a persona is asked to react, from Core types only: the App's presentation and the online server's
/// <see cref="PersonaDirector"/> share these conditions, so both ask at the same points. "Starting" conditions read the
/// duel before the command executes (the queue's OnStarting); "presented" ones read it after an applied command, with
/// the action captured before it (the App's action visual).
/// </summary>
public static class PersonaTriggers
{
    /// <summary>0x91 and CF: a Spell or Trap activated from the hand or from a face-down Set card.</summary>
    public static bool ActivationReacts(DuelActionPresentation action, bool sourceFaceDown) =>
        action.Kind == ActionPresentationKind.Activate && action.Card.ClassCode is 21 or 22 &&
        (action.Source.Zone == DuelZone.Hand || action.Source.Zone == DuelZone.SpellTrap && sourceFaceDown);

    /// <summary>The face of the activated card before the command moves or flips it.</summary>
    public static bool SourceFaceDown(Duel duel, DuelActionPresentation? action) =>
        action is { Kind: ActionPresentationKind.Activate } a && a.Source.Zone switch
        {
            DuelZone.SpellTrap => duel.SpellFaceDown[a.Source.Side, a.SourceIndex],
            DuelZone.FieldSpell => duel.FieldSpellFaceDown[a.Source.Side],
            _ => false
        };

    /// <summary>The Spell subtype bits of the card properties.</summary>
    public static int SpellSubtype(Card card) => (int)((card.Properties >> 17) & 7);

    /// <summary>00A577FA: bit 0 is the turn player, bits 1..3 the phase (3 = Battle Phase). Six picks when the side
    /// answers in the other player's Battle Phase.</summary>
    public static bool OpponentBattlePhase(Duel duel, int side) =>
        side != duel.ActivePlayer && duel.Phase == DuelPhase.Battle;

    /// <summary>CF case 0: a Spell or Trap Set from the hand.</summary>
    public static bool SetReacts(DuelActionPresentation action) =>
        action.Kind == ActionPresentationKind.Set && action.Source.Zone == DuelZone.Hand &&
        action.Destination is DuelZone.SpellTrap or DuelZone.FieldSpell;

    /// <summary>The Set reaction's turn (00A577F8).</summary>
    public static int SetTurn(Duel duel) => duel.Turn - 1;

    /// <summary>0xAD: a monster flipped by a Flip Summon or an attack whose FLIP effect is live; battle when attacked.</summary>
    public static bool FlipEffectReacts(Duel duel, DuelActionPresentation action, DuelCommand? command, out bool battle)
    {
        battle = command is { } c && Duel.IsBattleFlip(c);
        return action.Kind == ActionPresentationKind.Flip &&
            action.Source.Zone is not (DuelZone.Graveyard or DuelZone.SpellTrap or DuelZone.FieldSpell or DuelZone.Hand) &&
            (command is FlipCommand || battle) && duel.HasLiveFlipEffect(action.Card, action.Source.Side, action.SourceIndex);
    }

    /// <summary>0xE6 type 3: the face-down monster a Flip Summon turns over.</summary>
    public static Card? FlipSummoned(Duel duel, FlipCommand flip)
    {
        int side = flip.Target.Side;
        int slot = MonsterSlot(duel, flip.Target);
        return slot >= 0 && duel.MonsterFaceDown[side, slot] ? duel.Monsters[side, slot] : null;
    }

    /// <summary>0x79 stage 3: the monster an effect destroys.</summary>
    public static Card? DestroyedMonster(Duel duel, DestroyCommand destroy)
    {
        if (destroy.Target.Zone != DuelZone.Monster) return null;
        int slot = MonsterSlot(duel, destroy.Target);
        return slot >= 0 && duel.Monsters[destroy.Target.Side, slot] is { IsMonster: true } card ? card : null;
    }

    /// <summary>0xE6 for a Normal Summon: the card and the event type (the Tribute count, at most 2).</summary>
    public static bool TributeSummon(Duel duel, DuelCommand command, out Card card, out int eventType)
    {
        eventType = 0;
        if (!duel.TryDescribeTributeSummon(command, out card, out int tributes)) return false;
        eventType = Math.Min(tributes, 2);
        // A Level 5+ monster summoned without Tributes by its own rule (The Fiend Megacyber) is logged by the original as a
        // Special Summon from the hand: 0xE6 type 5 (replaycomrelinquishe 341/460, the other side's reaction01 with voice
        // 0x55 for 74 updates; exodia's Joey-side sample has no reaction).
        if (tributes == 0 && card.Level >= 5) eventType = 5;
        return true;
    }

    /// <summary>0xE6 type 4: the monster a card effect Special Summons face-up (Premature Burial, Monster Reborn...).</summary>
    public static bool EffectSpecialSummon(Duel duel, DuelCommand command, out Card card) =>
        duel.TryDescribeEffectSpecialSummon(command, out card);

    /// <summary>The 0xE6 a command raises before it runs: the card and the native summon type (0-2 Tributes, 5 without the Tributes a Level 5+ needs, 4 by an
    /// effect). Flip Summons (type 3) are asked separately (<see cref="FlipSummoned"/>).</summary>
    public static bool SummonEvent(Duel duel, DuelCommand command, out Card card, out int eventType)
    {
        if (TributeSummon(duel, command, out card, out eventType)) return true;
        eventType = 4;
        return EffectSpecialSummon(duel, command, out card);
    }

    private static int MonsterSlot(Duel duel, CardTarget target) =>
        Enumerable.Range(0, 5).FirstOrDefault(z =>
            duel.TryCaptureCardTarget(target.Side, DuelZone.Monster, z, out var at) && at == target, -1);
}
