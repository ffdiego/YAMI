using Joey.Cards;
using Joey.Core;
namespace Joey.AI;

// Card values shared by the decisions.
public sealed partial class CpuDuelController
{
    private const ushort PotOfGreed = 1010;

    private static int CardValue(Card c) => c.IsMonster ? Math.Max(c.Attack, c.Defense) +
        (HasFlip(c) ? 800 : 0) : c.Id == PotOfGreed ? 2400 : c.Id is >= 338 and <= 345 or 1007 or 1315 ? 1800 : // LP Spells
        IsResponseTrap(c) ? 2000 : 100;
    // Traps that answer an attack or a summon are worth Setting early.
    private static bool IsResponseTrap(Card c) => c.ClassCode == 21 &&
        CardRegistry.For(c.Id) is AttackResponseTrap or EventResponseTrap;
    private static bool HasFlip(Card c) => CardRegistry.For(c.Id) is FlipMonster;
}
