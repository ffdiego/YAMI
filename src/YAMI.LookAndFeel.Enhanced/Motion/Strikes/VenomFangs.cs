using System.Numerics;

namespace YAMI.LookAndFeel.Enhanced.Motion.Strikes;

/// <summary>Reptiles: jaws close on the card, and the venom runs down from the bite.</summary>
public sealed class VenomFangs(int seed) : BattleStrike(seed)
{
    private static readonly StrikeTint ivory = new(246, 240, 214), root = new(190, 172, 130), venom = new(120, 240, 60), dark = new(16, 44, 10);

    public override float Lunge => 0.8f;

    public override IEnumerable<StrikeMark> At(float time, StrikeField field)
    {
        // Open, a sudden snap, held, and off again.
        float shown = Part(time, -9, -5) * (1 - Part(time, 5, 9)), snap = Part(time, -2.5f, 0), open = (1 - snap * snap) * 96 + 130 * Part(time, 4, 9);
        for (int bite = 0; bite < 4 && time >= 0; bite++)
        {
            var hole = field.Target + new Vector2(bite % 2 == 0 ? -46 : 46, bite < 2 ? -26 : 30);
            float fade = 1 - Part(time, 20, 34);
            yield return new Glow(hole, 34, dark, 0.95f * fade) { Covers = true };
            // Down the card, each at its own pace.
            float run = Between(bite, 60, 120) * (1 - MathF.Exp(-time * Between(bite + 10, 0.07f, 0.13f)));
            var end = hole + new Vector2(Between(bite + 20, -6, 6), run);
            yield return new Ribbon([(hole, 13), (Vector2.Lerp(hole, end, 0.6f), 9), (end, 13)], dark, 0.6f * fade) { Covers = true };
            yield return new Ribbon([(hole, 16), (Vector2.Lerp(hole, end, 0.6f), 9), (end, 15)], venom, 0.95f * fade);
            yield return new Glow(end, 26, venom, 0.9f * fade);
            yield return new Glow(hole, 46, venom, 0.6f * fade);
        }
        if (shown > 0)
            foreach (int jaw in new[] { -1, 1 })
                for (int tooth = -3; tooth <= 3; tooth++)
                {
                    bool fang = tooth is -2 or 2;
                    float wide = fang ? 17 : 10, length = fang ? 92 : 34, x = field.Target.X + tooth * 23, gum = field.Target.Y + jaw * (open + 98 - 6 * MathF.Abs(tooth));
                    Vector2 tip = new(x - MathF.Sign(tooth) * (fang ? 8 : 2), gum - jaw * length), left = new(x - wide, gum), right = new(x + wide, gum);
                    yield return new Facet([left, tip, right], root, shown);
                    yield return new Facet([left + new Vector2(wide * 0.45f, 0), tip, right - new Vector2(wide * 0.35f, 0)], ivory, shown);
                }
        if (time is < 0 or > 14) yield break;
        float burst = time / 14;
        yield return new Glow(field.Target, 150 + 130 * burst, venom, 0.7f * (1 - burst));
        for (int i = 0; i < 20; i++)
        {
            var out_ = Around(Between(i + 100, 0, MathF.Tau)) * Between(i + 200, 50, 150);
            yield return new Glow(field.Target + out_ * (1 - (1 - burst) * (1 - burst)) + new Vector2(0, 40 * burst * burst), Between(i + 300, 10, 22) * (1 - burst), venom, 1 - burst);
        }
    }
}
