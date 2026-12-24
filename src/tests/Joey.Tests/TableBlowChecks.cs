using System.Numerics;
using Joey.LookAndFeel.Enhanced.Motion;

/// <summary>E14: the cards jump and lean when a monster summoned with Tributes hits the table.</summary>
static class TableBlowChecks
{
    public static void Run(Action<bool, string> check)
    {
        var landed = new Vector2(400, 330);
        var cards = Enumerable.Range(0, 20).Select(i => new Vector2(300 + i % 5 * 80, 130 + i / 5 * 110)).Append(landed).ToArray();
        (float[] Hop, float[] Lean, bool Settled, float Last, float FirstMoved, float LastMoved) Play(int tributes, int seed)
        {
            var blow = new TableBlow(landed, tributes, seed);
            var hop = new float[cards.Length];
            var lean = new float[cards.Length];
            var started = new float[cards.Length];
            float last = 0;
            for (int frame = 1; !blow.Over; frame++)
            {
                blow.Advance(1 / 60f);
                float now = 0;
                for (int i = 0; i < cards.Length; i++)
                {
                    var jolt = blow.At(cards[i]);
                    if (jolt != default && started[i] == 0) started[i] = frame / 60f;
                    (hop[i], lean[i]) = (MathF.Max(hop[i], jolt.Hop), MathF.Max(lean[i], MathF.Abs(jolt.Lean)));
                    now = MathF.Max(now, MathF.Abs(jolt.Lean) + jolt.Hop);
                }
                if (now > 0) last = now;
            }
            return (hop, lean, cards.All(card => blow.At(card) == default), last, started[..^1].Min(), started[..^1].Max());
        }
        var one = Play(1, 7);
        var two = Play(2, 7);
        var other = Play(1, 8);
        check(one.Settled && two.Settled && one.Last < 0.2f && two.Last < 0.3f, "E14 every card ends flat where it was, without a jump at the end");
        check(one.Hop[..^1].All(hop => hop > 2) && one.Lean[..^1].All(lean => lean is > 5 and < 28) && two.Lean[..^1].All(lean => lean < 39), "E14 every card on the table jumps and leans a little");
        check(one.LastMoved - one.FirstMoved < 0.15f, "E14 they jump at nearly the same moment, as from a fist on the table");
        check(Enumerable.Range(0, cards.Length - 1).All(i => two.Hop[i] > 1.5f * one.Hop[i]) && one.Hop[^1] == 0 && two.Hop[^1] == 0, "E14 two Tributes hit harder everywhere, and the monster that landed stays put");
        check(Enumerable.Range(0, cards.Length - 1).Count(i => MathF.Abs(one.Lean[i] - other.Lean[i]) > 0.01f) > 15, "E14 the next blow leans them other ways");

        // The drawing: the middle stays over its place, a flat card is left as it is, and the raised side is the larger one.
        static Vector2 Seen(Matrix4x4 m, float x, float y)
        {
            float w = m.M41 * x + m.M42 * y + m.M44;
            return new((m.M11 * x + m.M12 * y + m.M14) / w, (m.M21 * x + m.M22 * y + m.M24) / w);
        }
        Vector2 middle = new(620, 500);
        var flat = LeaningCard.Projection(default, middle, 2, 0, 72);
        check(Vector2.Distance(Seen(flat, 570, 430), new(570, 430)) < 0.01f, "E14 a card that lies still is drawn as it is");
        var jolt = new Jolt(0, 90, 20, 0);
        float up = LeaningCard.Height(jolt, 50, 72, 0);
        var leaning = LeaningCard.Projection(jolt, middle, 2, up, 72);
        float Side(float x) => Vector2.Distance(Seen(leaning, x, 428), Seen(leaning, x, 572));
        check(MathF.Abs(up - 25 * MathF.Sin(20 * MathF.PI / 180)) < 0.01f && MathF.Abs(MathF.Min(Side(570), Side(670)) - 144) < 0.5f && MathF.Max(Side(570), Side(670)) > 150 &&
            MathF.Abs(Seen(leaning, middle.X, middle.Y).X - middle.X) < 0.01f, "E14 a leaning card rests on one edge and shows the other nearer to the eye");
    }
}
