using System.Numerics;

namespace Joey.LookAndFeel.Enhanced.Motion.Strikes;

/// <summary>Warriors: two crossed cuts of a blade, the second a moment after the first, that stay open on the card.</summary>
public sealed class BladeSlash(int seed) : BattleStrike(seed)
{
    private static readonly StrikeTint steel = new(120, 185, 255);

    public override IEnumerable<StrikeMark> At(float time, StrikeField field)
    {
        foreach (var mark in Slash(time + 2, field, up: false, 0)) yield return mark;
        foreach (var mark in Slash(time - 3, field, up: true, 40)) yield return mark;
    }

    private IEnumerable<StrikeMark> Slash(float time, StrikeField field, bool up, int dice)
    {
        if (time is < 0 or > 24) yield break;
        float drawn = Part(time, 0, 4), fade = 1 - Part(time, 6, 24), edge = up ? -1 : 1;
        var reach = new Vector2(field.Card.X * 0.72f * field.Forward, field.Card.Y * 0.44f * edge);
        var from = field.Target - reach;
        var to = field.Target + reach;
        var bend = field.Target + new Vector2(field.Card.X * 0.16f * field.Forward, -field.Card.Y * 0.2f * edge);
        yield return new Ribbon(Cut(from, bend, to, 20, drawn), new(10, 14, 26), 0.75f * fade) { Covers = true };
        yield return new Ribbon(Cut(from, bend, to, 46 * (0.4f + 0.6f * fade), drawn), steel, 0.8f * fade);
        yield return new Ribbon(Cut(from, bend, to, 13, drawn), White, fade);
        // Sparks thrown off along the cut.
        for (int i = 0; i < 16; i++)
        {
            float along = Chance(dice + i), age = time - along * 4;
            if (age is < 0 or > 12) continue;
            float left = 1 - age / 12, back = 1 - along;
            var at = from * (back * back) + bend * (2 * back * along) + to * (along * along);
            float turn = Between(dice + i + 100, 0, MathF.Tau);
            yield return new Glow(at + new Vector2(MathF.Cos(turn), MathF.Sin(turn)) * (Between(dice + i + 200, 20, 80) * (1 - left * left)), 13 * left, new(210, 232, 255), left);
        }
    }
}
