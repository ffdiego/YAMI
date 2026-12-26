using YAMI.Cards;
using YAMI.Core;

namespace YAMI.AI;

/// <summary>
/// When Joey wants to play a card of <see cref="NativeCpuActivations"/>: the functions of the original read so far, one line
/// each. The rules decide separately whether he may. Evidence: RE/docs/research/ai-turn-order-2026-12-22.md.
/// </summary>
public static class NativeCpuWishes
{
    private const ushort HarpiesFeatherDuster = 671, SoulRelease = 1024, ChangeOfHeart = 1027, HeavyStorm = 1061,
        MysticalSpaceTyphoon = 1079, GiantTrunade = 1080, SoulExchange = 1220, PrematureBurial = 1160, CallOfTheHaunted = 1095, TremendousFire = 346,
        DarkHole = 335, Raigeki = 336, ColdWave = 1312, FusionGate = FusionRules.FusionGate, TimeWizard = 15, AmazonArcher = 1432;

    internal const ushort Graverobber = 1091;

    /// <summary>00598C40, asked before anything else: a card that would do nothing is kept (Royal Decree, Imperial Order).</summary>
    internal static bool WouldBeNegated(Duel duel, int side, Card card) =>
        card.ClassCode == 21 && card.Id != 1033 && duel.TrapEffectsNegated(side) || card.ClassCode == 22 && duel.SpellEffectsNegated(side);

    /// <summary>Null: the original's function for this card has not been read.</summary>
    public static bool? Wants(Duel duel, int side, Card card)
    {
        int enemy = 1 - side;
        return card.Id switch
        {
            // 005B5120: a monster to Tribute this turn, not one to attack with.
            ChangeOfHeart or SoulExchange => Enumerable.Range(0, 5).Any(z => duel.CanTributeForSummon(enemy, z)) && duel.NormalSummonAvailable(side) && duel.HandFor(side).Any(held => NeedsTribute(duel, side, held)),
            MysticalSpaceTyphoon => SpellTraps(duel, enemy, faceUpOnly: true) > 0, // 005B49A0
            HarpiesFeatherDuster => SpellTraps(duel, enemy) > 1, // 005B4970
            HeavyStorm => SpellTraps(duel, enemy) > SpellTraps(duel, side), // 005B4AE0
            // 005B49D0: to reuse Premature Burial, or to clear the way for a direct attack. Its third case, a Call Of The Haunted
            // left without its monster (demo duel 1797929310 #503), or on one he may lose.
            GiantTrunade => FaceUpAt(duel, side, PrematureBurial) >= 0 ||
                FaceUpAt(duel, side, CallOfTheHaunted) is >= 0 and var called && duel.LinkedMonsterAt(side, called)?.Id is null or 0x2F or 0x23D ||
                Monsters(duel, enemy) == 0 && Monsters(duel, side) > 0 && SpellTraps(duel, enemy) > 0,
            SoulRelease => duel.Graveyard(enemy).Count >= 5, // 005B4B50
            TremendousFire => duel.Life[enemy] < duel.Life[side] + 500, // 005B4910
            FusionGate => duel.FieldSpells[side] is null, // 005B5010, as for every Field Spell
            ColdWave => new NativeCpuField(duel, side).Balance > 0, // 005B48F0
            // 005B5060, 005B50A0: when he could lose next turn or is behind on the field; Raigeki also against three monsters.
            DarkHole => Pressed(duel, side) || new NativeCpuField(duel, side).Balance < 0,
            Raigeki => Pressed(duel, side) || new NativeCpuField(duel, side).Balance < 0 || Monsters(duel, enemy) > 2,
            TimeWizard => new NativeCpuField(duel, side).Balance <= 0, // 005B5B60
            AmazonArcher => duel.Life[enemy] <= 1200 || Monsters(duel, side) > 2, // 005B5BA0
            Graverobber => GraverobberPick(duel, side) is not null,
            _ => new NativeCpuBoardWishes(duel, side).Wants(card),
        };
    }

    /// <summary>005B5650: with more than 2000 LP to pay for it, the first Spell of his own Main Phase list that lies in the opponent's
    /// Graveyard and that he would want to play now.</summary>
    public static Card? GraverobberPick(Duel duel, int side)
    {
        if (duel.Life[side] <= 2000) return null;
        foreach (var entry in NativeCpuActivations.AfterSummon)
        {
            if (entry.Card == Graverobber) break;
            if (duel.Graveyard(1 - side).FirstOrDefault(card => card.Id == entry.Card && card.ClassCode == 22) is { } spell &&
                (Wants(duel, side, spell) ?? (entry.Always || duel.CpuWantsToActivate(spell, side)))) return spell;
        }
        return null;
    }

    /// <summary>005B3D30: the opponent's ATK beyond his own reaches his Life Points.</summary>
    internal static bool Pressed(Duel duel, int side) => new NativeCpuField(duel, side) is var field && duel.Life[side] <= field.EnemyAttackSum - field.OwnAttackSum;

    /// <summary>Level 5 or 6, or 7 and up with a monster of his own to go along; never one that has no Normal Summon.</summary>
    private static bool NeedsTribute(Duel duel, int side, Card card) =>
        card.IsMonster && MonsterSubtypeCatalog.Kind(card.Id) is not (MonsterKind.Fusion or MonsterKind.Ritual) &&
        GraveyardBanishSummonRules.QueuedRequiredCount(card) == 0 && duel.NamedTributeIds(card) is null &&
        (card.Level is 5 or 6 || card.Level >= 7 && Monsters(duel, side) > 0);

    private static int FaceUpAt(Duel duel, int side, ushort id) =>
        Enumerable.Range(0, 5).FirstOrDefault(z => duel.Spells[side, z]?.Id == id && !duel.SpellFaceDown[side, z], -1);

    private static int Monsters(Duel duel, int side) => Enumerable.Range(0, 5).Count(z => duel.Monsters[side, z] is not null);

    /// <summary>The five zones and the Field Spell (0056A320).</summary>
    private static int SpellTraps(Duel duel, int side, bool faceUpOnly = false) =>
        Enumerable.Range(0, 5).Count(z => duel.Spells[side, z] is not null && !(faceUpOnly && duel.SpellFaceDown[side, z])) +
        (duel.FieldSpells[side] is not null && !(faceUpOnly && duel.FieldSpellFaceDown[side]) ? 1 : 0);
}
