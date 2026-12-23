using System.Numerics;

namespace Joey.LookAndFeel.Enhanced.Motion.Strikes;

/// <summary>The manner of the types without one of their own: a burst where the cards meet.</summary>
public sealed class PlainBlow(int seed) : BattleStrike(seed)
{
    private const int Rays = 14;

    public override IEnumerable<StrikeMark> At(float time, StrikeField field)
    {
        if (time is < 0 or > 12) yield break;
        float left = 1 - time / 12, out_ = 1 - left * left;
        yield return new Glow(field.Target, 150 + 160 * out_, new(255, 226, 170), left * 0.9f);
        for (int i = 0; i < Rays; i++)
        {
            float turn = (i + Between(i, 0, 0.8f)) / Rays * MathF.Tau, reach = Between(i + 50, 90, 190);
            var way = new Vector2(MathF.Cos(turn), MathF.Sin(turn));
            yield return new Ribbon([(field.Target + way * reach * out_ * 0.5f, 0), (field.Target + way * reach * out_ * 0.8f, 9 * left), (field.Target + way * reach * out_, 0)],
                new(255, 240, 205), left);
        }
    }
}
