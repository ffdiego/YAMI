namespace Joey.LookAndFeel.Enhanced.Motion.Strikes;

/// <summary>Which strike each monster type has. The numbers are the game's own (1 Dragon to 20 Reptile).</summary>
public static class BattleStrikes
{
    private static readonly Dictionary<int, Func<int, BattleStrike>> byType = new()
    {
        [1] = seed => new FlameBreath(seed), // Dragon
        [2] = seed => new GraveMist(seed), // Zombie
        [3] = seed => new DarkFire(seed), // Fiend
        [4] = seed => new FlameBreath(seed), // Pyro
        [5] = seed => new WaterSurge(seed, coils: 1.4f), // Sea Serpent
        [6] = seed => new RockFall(seed), // Rock
        [7] = seed => new CannonVolley(seed), // Machine
        [8] = seed => new WaterSurge(seed), // Fish
        [9] = seed => new ClawRake(seed), // Dinosaur
        [10] = seed => new InsectSwarm(seed), // Insect
        [11] = seed => new ClawRake(seed), // Beast
        [12] = seed => new BladeSlash(seed), // Beast-Warrior
        [13] = seed => new ThornVines(seed), // Plant
        [14] = seed => new WaterSurge(seed), // Aqua
        [15] = seed => new BladeSlash(seed), // Warrior
        [16] = seed => new WindBlades(seed), // Winged Beast
        [17] = seed => new HolyBeam(seed), // Fairy
        [18] = seed => new ArcaneOrb(seed), // Spellcaster
        [19] = seed => new LightningBolt(seed), // Thunder
        [20] = seed => new VenomFangs(seed), // Reptile
    };

    /// <param name="seed">Two battles of the same monster do not look quite the same.</param>
    public static BattleStrike For(int monsterType, int seed) => byType.TryGetValue(monsterType, out var strike) ? strike(seed) : new PlainBlow(seed);
}
