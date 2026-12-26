using System.Numerics;

namespace YAMI.LookAndFeel.Enhanced.Motion.Strikes;

/// <summary>Rocks: boulders fall on the card, break on it and raise dust.</summary>
public sealed class RockFall(int seed) : BattleStrike(seed)
{
    private const int Boulders = 9, Sides = 7;
    private static readonly StrikeTint lit = new(196, 180, 156), side = new(138, 122, 102), shade = new(74, 64, 54), dust = new(188, 172, 148);

    public override float Lunge => 0.2f;

    public override IEnumerable<StrikeMark> At(float time, StrikeField field)
    {
        for (int rock = 0; rock < Boulders; rock++)
        {
            float land = rock == 0 ? 0 : -1 + rock * 1.7f, age = time - land, size = rock == 0 ? 62 : Between(rock, 26, 46);
            var spot = field.Target + (rock == 0 ? default : new Vector2(Between(rock + 10, -0.42f, 0.42f) * field.Card.X, Between(rock + 20, -0.3f, 0.42f) * field.Card.Y));
            float spin = Between(rock + 30, 0, MathF.Tau);
            if (age is > -8 and < 0)
            {
                // Falling: faster and faster, from out of the screen.
                float left = -age / 8, high = 1 - (1 - left) * (1 - left);
                yield return new Glow(spot + new Vector2(0, size * 0.4f), size * 2 * (1 - left), new(8, 6, 4), 0.5f * (1 - left)) { Covers = true };
                foreach (var mark in Boulder(spot - new Vector2(0, high * (spot.Y + 90)), size, spin + age * 0.12f, rock, 1)) yield return mark;
                continue;
            }
            if (age < 0 || age > 24) continue;
            // Broken into pieces that jump and drop.
            for (int piece = 0; piece < 6; piece++)
            {
                float turn = (piece + Between(rock * 10 + piece + 100, 0, 0.8f)) / 6 * MathF.Tau, far = size * Between(rock * 10 + piece + 200, 0.8f, 2) * (1 - MathF.Exp(-age * 0.22f));
                var at = spot + new Vector2(MathF.Cos(turn) * far, MathF.Sin(turn) * far * 0.6f - 34 * MathF.Sin(Part(age, 0, 9) * MathF.PI) + 1.1f * MathF.Max(0, age - 9));
                foreach (var mark in Boulder(at, size * 0.36f, spin + age * 0.25f + piece, rock * 10 + piece, 1 - Part(age, 12, 24))) yield return mark;
            }
            float puff = Part(age, 0, 16);
            for (int cloud = 0; cloud < 5; cloud++)
                yield return new Glow(spot + Around(cloud * 1.3f + spin) * new Vector2(size * 1.7f * puff, size * puff), size * (1.2f + 1.7f * puff), dust, 0.34f * (1 - puff)) { Covers = true };
            if (age < 4) yield return new Glow(spot, size * 3, new(255, 236, 200), 0.6f * (1 - age / 4));
        }
    }

    /// <summary>A rough stone lit from above: its outline in the shade, and two faces.</summary>
    private IEnumerable<StrikeMark> Boulder(Vector2 middle, float size, float turn, int dice, float opacity)
    {
        if (opacity <= 0) yield break;
        var rim = new Vector2[Sides];
        for (int i = 0; i < Sides; i++) rim[i] = Around(turn + i * MathF.Tau / Sides) * size * Between(dice * 7 + i + 400, 0.8f, 1.08f);
        Vector2[] Face(float scale, Vector2 shift) => [.. rim.Select(corner => middle + corner * scale + shift * size)];
        yield return new Facet(Face(1, default), shade, opacity);
        yield return new Facet(Face(0.84f, new(-0.05f, -0.09f)), side, opacity);
        yield return new Facet(Face(0.5f, new(-0.13f, -0.26f)), lit, opacity);
    }
}
