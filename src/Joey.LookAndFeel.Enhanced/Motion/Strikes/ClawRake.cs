using System.Numerics;

namespace Joey.LookAndFeel.Enhanced.Motion.Strikes;

/// <summary>Beasts: four claws rake the card from the top down and leave their furrows.</summary>
public sealed class ClawRake(int seed) : BattleStrike(seed)
{
    private const int Claws = 4;

    public override IEnumerable<StrikeMark> At(float time, StrikeField field)
    {
        for (int claw = 0; claw < Claws; claw++)
        {
            // The outer claws land a little later and cut less.
            float middle = MathF.Abs(claw - (Claws - 1) / 2f), since = time + 2 - middle * 0.7f;
            if (since is < 0 or > 26) continue;
            float drawn = Part(since, 0, 4.5f), fade = 1 - Part(since, 8, 26), length = field.Card.Y * (0.44f - 0.05f * middle);
            float across = (claw - (Claws - 1) / 2f) * field.Card.X * 0.24f, slant = field.Card.X * 0.2f * field.Forward;
            var from = field.Target + new Vector2(across - slant, -length + Between(claw, -8, 8));
            var to = field.Target + new Vector2(across + slant, length + Between(claw + 10, -8, 8));
            var bend = field.Target + new Vector2(across + slant * 0.7f, -length * 0.1f);
            yield return new Ribbon(Cut(from, bend, to, 24, drawn), new(24, 6, 4), 0.9f * fade) { Covers = true };
            yield return new Ribbon(Cut(from, bend, to, 34, drawn), new(255, 84, 40), 0.75f * fade);
            yield return new Ribbon(Cut(from, bend, to, 7, drawn), new(255, 236, 214), (1 - Part(since, 4, 12)) * fade);
        }
    }
}
