using Joey.Cards;
using Joey.Core;
namespace Joey.AI;

// Card values shared by the decisions.
public sealed partial class CpuDuelController
{
    private bool ShouldClearSpellTraps(Duel duel, ushort resourceId, int excludedSlot = -1)
    {
        if (!SpellTrapWipeRules.SupportsQueued(resourceId))
            return false;
        bool hitsOwnSide = SpellTrapWipeRules.HitsOwnSideQueued(resourceId);
        int own = hitsOwnSide
            ? SpellTrapWipeRules.CountOnSide(Player, duel.Spells, duel.FieldSpells, excludedSlot) : 0;
        return SpellTrapWipeRules.CountOnSide(1 - Player, duel.Spells, duel.FieldSpells) > own;
    }

    private static int CardValue(Card c) => c.IsMonster ? Math.Max(c.Attack, c.Defense) +
        (HasFlip(c) ? 800 : 0) : DrawSpellRules.Effect(c) is { Cards: 2 } ? 2400 : LifePointSpellRules.Supports(c.Id) ? 1800 :
        IsResponseTrap(c) ? 2000 : 100;
    // Traps that answer an attack or a summon are worth Setting early.
    private static bool IsResponseTrap(Card c) => c.ClassCode == 21 &&
        CardRegistry.For(c.Id) is AttackResponseTrap or EventResponseTrap;
    private static bool HasFlip(Card c) => CardRegistry.For(c.Id) is FlipMonster;
}
