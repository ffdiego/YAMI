using Joey.Cards;
using Joey.Core;

namespace Joey.AI;

/// <summary>
/// When Joey wants to play a card of <see cref="NativeCpuActivations"/>: the functions of the original read so far, one line
/// each. The rules decide separately whether he may. Evidence: RE/docs/research/ai-turn-order-2026-12-22.md.
/// </summary>
public static class NativeCpuWishes
{
    private const ushort HarpiesFeatherDuster = 671, SoulRelease = 1024, ChangeOfHeart = 1027, HeavyStorm = 1061,
        MysticalSpaceTyphoon = 1079, GiantTrunade = 1080, PrematureBurial = 1160, TremendousFire = 346;

    /// <summary>Null: the original's function for this card has not been read.</summary>
    public static bool? Wants(Duel duel, int side, Card card)
    {
        int enemy = 1 - side;
        return card.Id switch
        {
            // 005B5120: a monster to Tribute this turn, not one to attack with.
            ChangeOfHeart => Monsters(duel, enemy) > 0 && duel.NormalSummonAvailable(side) && duel.HandFor(side).Any(held => NeedsTribute(duel, side, held)),
            MysticalSpaceTyphoon => SpellTraps(duel, enemy, faceUpOnly: true) > 0, // 005B49A0
            HarpiesFeatherDuster => SpellTraps(duel, enemy) > 1, // 005B4970
            HeavyStorm => SpellTraps(duel, enemy) > SpellTraps(duel, side), // 005B4AE0
            // 005B49D0: to reuse Premature Burial, or to clear the way for a direct attack. Its third case, a Call Of The Haunted
            // left without its monster, is not here.
            GiantTrunade => Enumerable.Range(0, 5).Any(z => duel.Spells[side, z]?.Id == PrematureBurial) ||
                Monsters(duel, enemy) == 0 && Monsters(duel, side) > 0 && SpellTraps(duel, enemy) > 0,
            SoulRelease => duel.Graveyard(enemy).Count >= 5, // 005B4B50
            TremendousFire => duel.Life[enemy] < duel.Life[side] + 500, // 005B4910
            _ => null,
        };
    }

    /// <summary>Level 5 or 6, or 7 and up with a monster of his own to go along; never one that has no Normal Summon.</summary>
    private static bool NeedsTribute(Duel duel, int side, Card card) =>
        card.IsMonster && MonsterSubtypeCatalog.Kind(card.Id) is not (MonsterKind.Fusion or MonsterKind.Ritual) &&
        (card.Level is 5 or 6 || card.Level >= 7 && Monsters(duel, side) > 0);

    private static int Monsters(Duel duel, int side) => Enumerable.Range(0, 5).Count(z => duel.Monsters[side, z] is not null);

    /// <summary>The five zones and the Field Spell (0056A320).</summary>
    private static int SpellTraps(Duel duel, int side, bool faceUpOnly = false) =>
        Enumerable.Range(0, 5).Count(z => duel.Spells[side, z] is not null && !(faceUpOnly && duel.SpellFaceDown[side, z])) +
        (duel.FieldSpells[side] is not null && !(faceUpOnly && duel.FieldSpellFaceDown[side]) ? 1 : 0);
}
