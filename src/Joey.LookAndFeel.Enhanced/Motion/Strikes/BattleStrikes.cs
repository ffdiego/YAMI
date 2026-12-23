namespace Joey.LookAndFeel.Enhanced.Motion.Strikes;

/// <summary>Which strike each monster type has. The numbers are the game's own (1 Dragon to 20 Reptile).</summary>
public static class BattleStrikes
{
    private static readonly Dictionary<int, Func<int, BattleStrike>> byType = new()
    {
        [1] = seed => new FlameBreath(seed), // Dragon
        [4] = seed => new FlameBreath(seed), // Pyro
        [7] = seed => new CannonVolley(seed), // Machine
        [9] = seed => new ClawRake(seed), // Dinosaur
        [11] = seed => new ClawRake(seed), // Beast
        [12] = seed => new BladeSlash(seed), // Beast-Warrior
        [15] = seed => new BladeSlash(seed), // Warrior
        [19] = seed => new LightningBolt(seed), // Thunder
    };

    /// <param name="seed">Two battles of the same monster do not look quite the same.</param>
    public static BattleStrike For(int monsterType, int seed) => byType.TryGetValue(monsterType, out var strike) ? strike(seed) : new PlainBlow(seed);
}
