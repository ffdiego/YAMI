using Joey.Cards;
using Joey.Core;
namespace Joey.AI;

// Card values and board readings shared by the decisions. Hidden opponent cards use fixed priors
// (1200 power), never their actual DAT stats.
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
    private static int KnownPower(Duel d, int p, int z) => d.MonsterFaceDown[p, z] ? 1200 :
        d.DefensePosition[p, z] ? d.DefenseValue(p, z) : d.AttackValue(p, z);
    private int MaxVisibleEnemyAttack(Duel d) => Enumerable.Range(0, 5)
        .Where(z => d.Monsters[1 - Player, z] is not null)
        .Select(z => d.MonsterFaceDown[1 - Player, z] ? 1200 : d.AttackValue(1 - Player, z)).DefaultIfEmpty(0).Max();
    private static bool HasFlip(Card c) => CardRegistry.For(c.Id) is FlipMonster;

    private bool FlipUseful(Duel d, Card c) =>
        CardRegistry.For(c.Id) is FlipMonster flip && flip.CpuWantsToFlip(d.ActivationContext(c, Player));
}
