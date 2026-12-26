using System.Numerics;

namespace YAMI.LookAndFeel.Enhanced.Motion.Strikes;

/// <summary>Machines: a volley of shots; each one flashes at the gun, crosses the table and leaves its hole.</summary>
public sealed class CannonVolley(int seed) : BattleStrike(seed)
{
    private const int Shots = 13;
    private const float First = -9, Pause = 1.5f, Flight = 3;

    public override float Lunge => 0.12f;

    public override IEnumerable<StrikeMark> At(float time, StrikeField field)
    {
        for (int shot = 0; shot < Shots; shot++)
        {
            float age = time - (First + shot * Pause);
            if (age < 0) yield break;
            // Two guns, one over the other.
            var gun = field.From + new Vector2(0, shot % 2 == 0 ? -34 : 34);
            var hole = field.Target + new Vector2(Between(shot, -0.34f, 0.34f) * field.Card.X, Between(shot + 20, -0.36f, 0.36f) * field.Card.Y);
            var way = hole - gun;
            if (age < 3)
            {
                float left = 1 - age / 3;
                yield return new Glow(gun, 90 * left, new(255, 206, 110), left);
                yield return new Ribbon([(gun, 26 * left), (gun + Vector2.Normalize(way) * 60 * left, 0)], new(255, 236, 180), left);
            }
            if (age < Flight)
            {
                float head = age / Flight, tail = MathF.Max(0, head - 0.34f);
                yield return new Ribbon([(gun + way * tail, 0), (gun + way * ((head + tail) / 2), 9), (gun + way * head, 14)], new(255, 214, 120), 1);
                continue;
            }
            float since = age - Flight, fade = 1 - Part(since, 10, 24);
            if (fade <= 0) continue;
            yield return new Glow(hole, 24, new(12, 10, 10), 0.95f * fade) { Covers = true };
            yield return new Glow(hole, 34 * (1 - Part(since, 0, 14)), new(255, 120, 40), fade * 0.8f);
            if (since > 7) continue;
            float burst = since / 7;
            yield return new Glow(hole, 40 + 70 * burst, new(255, 220, 150), 1 - burst);
            for (int i = 0; i < 6; i++)
            {
                float turn = (i + Chance(shot * 10 + i + 400)) / 6 * MathF.Tau;
                var out_ = new Vector2(MathF.Cos(turn), MathF.Sin(turn)) * Between(shot * 10 + i + 700, 30, 64);
                yield return new Ribbon([(hole + out_ * burst * 0.5f, 0), (hole + out_ * burst, 5 * (1 - burst)), (hole + out_ * burst * 1.15f, 0)], new(255, 236, 190), 1 - burst);
            }
        }
    }
}
