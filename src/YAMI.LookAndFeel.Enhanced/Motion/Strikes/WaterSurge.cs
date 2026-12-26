using System.Numerics;

namespace YAMI.LookAndFeel.Enhanced.Motion.Strikes;

/// <summary>Aqua, Fish and Sea Serpents: a surge of water that breaks on the card. A Sea Serpent's winds around itself.</summary>
/// <param name="coils">Turns of the streams around each other on the way; 0 runs straight.</param>
public sealed class WaterSurge(int seed, float coils = 0) : BattleStrike(seed)
{
    private const int Drops = 80;
    private static readonly StrikeTint deep = new(8, 48, 110), blue = new(28, 112, 214), pale = new(90, 170, 255), foam = new(214, 244, 255);

    public override float Lunge => 0.2f;

    public override IEnumerable<StrikeMark> At(float time, StrikeField field)
    {
        var way = field.Target - field.From;
        // It runs on past the middle of the card.
        float head = 1.3f * Part(time, -9, 1), tail = 1.3f * Part(time, 8, 18);
        if (head > 0 && tail < 1.3f)
        {
            // The body of the water, broader towards the card, then the currents in it and the foam on them.
            (Vector2, float)[] Body(float width) => [.. Enumerable.Range(0, 24).Select(i =>
            {
                float along = tail + (head - tail) * i / 23f;
                float swell = 1 + 0.14f * MathF.Sin(along * 8 - time * 0.9f);
                return (Along(along, 0), width * (0.14f + 0.7f * along * along) * swell * MathF.Min(1, i / 3f) * MathF.Min(1, (23 - i) / 4f + 0.25f));
            })];
            yield return new Ribbon(Body(400), deep, 0.85f) { Covers = true };
            yield return new Ribbon(Body(320), blue, 0.9f) { Covers = true };
            yield return new Ribbon(Body(150), pale, 0.5f) { Covers = true };
            int currents = coils > 0 ? 3 : 5;
            foreach (var (width, tint, light) in new[] { (30f, deep, 0.4f), (11f, foam, 0.85f) })
                for (int current = 0; current < currents; current++)
                    yield return new Ribbon([.. Enumerable.Range(0, 22).Select(i =>
                    {
                        float along = tail + (head - tail) * i / 21f, place = (current - (currents - 1) / 2f) / (currents / 2f);
                        float wave = coils > 0 ? MathF.Sin(along * coils * MathF.Tau - time * 0.5f + current * MathF.Tau / currents)
                            : place * 0.75f + 0.16f * MathF.Sin(along * 7 - time * 0.8f + current * 1.7f);
                        return (Along(along, wave * 104 * (0.12f + 0.75f * along * along)), width * (0.3f + 0.7f * along) * MathF.Sin(i / 21f * MathF.PI));
                    })], tint, light) { Covers = true };
            // The front of it, all foam.
            for (int i = 0; i < 24 && time < 12; i++)
                yield return new Glow(Along(head - Between(i + 500, 0, 0.12f), Between(i + 520, -112, 112) * (0.12f + 0.68f * head * head)) + new Vector2(0, 4 * MathF.Sin(time + i)), Between(i + 540, 30, 66), foam, 0.55f) { Covers = true };
        }
        Vector2 Along(float along, float aside) => field.From + way * along + new Vector2(0, aside);
        if (time < 0) yield break;
        for (int i = 0; i < Drops; i++)
        {
            float age = time - Between(i, 0, 14), life = Between(i + 100, 9, 17);
            if (age < 0 || age > life) continue;
            float part = age / life, turn = Between(i + 200, 0, MathF.Tau), speed = Between(i + 300, 8, 19);
            var move = Around(turn) * speed;
            // Thrown up and out, and down again.
            var at = field.Target + new Vector2(move.X * age * (1 - 0.35f * part), (move.Y - 5) * age * (1 - 0.35f * part) + 0.42f * age * age);
            yield return new Glow(at, Between(i + 400, 18, 44) * (1 - 0.6f * part), i % 3 == 0 ? foam : i % 3 == 1 ? pale : blue, 1 - part * part) { Covers = true };
        }
        for (int ring = 0; ring < 3; ring++)
        {
            float part = Part(time, ring * 4, 14 + ring * 4);
            if (part is > 0 and < 1) yield return Ring(field.Target, 20 + 130 * part, 26 * (1 - part), foam, 0.8f * (1 - part)) with { Covers = true };
        }
        yield return new Glow(field.Target, 220, pale, 0.22f * (1 - Part(time, 6, 20)));
    }
}
