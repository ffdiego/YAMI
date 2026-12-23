using System.Numerics;
using Joey.LookAndFeel.Enhanced.Motion;

/// <summary>E14: the cards tremble when a monster summoned with Tributes lands.</summary>
static class ShockwaveChecks
{
    public static void Run(Action<bool, string> check)
    {
        var landed = new Vector2(400, 330);
        var cards = Enumerable.Range(0, 20).Select(i => new Vector2(300 + i % 5 * 80, 130 + i / 5 * 110)).Append(landed).ToArray();
        // The most each card moves, whether it is where it was at the end, and how far off it still was one frame earlier.
        (float[] Most, bool Settled, float Last) Play(int tributes)
        {
            var wave = new Shockwave(landed, tributes);
            var most = new float[cards.Length];
            float last = 0;
            while (!wave.Over)
            {
                wave.Advance(1 / 60f);
                float now = cards.Max(card => wave.At(card).Offset.Length());
                if (now > 0) last = now;
                for (int i = 0; i < cards.Length; i++) most[i] = MathF.Max(most[i], wave.At(cards[i]).Offset.Length());
            }
            return (most, cards.All(card => wave.At(card) == default), last);
        }
        var (one, oneSettled, oneLast) = Play(1);
        var (two, twoSettled, twoLast) = Play(2);
        check(oneSettled && twoSettled, "E14 every card ends exactly where it was");
        check(oneLast < 0.1f && twoLast < 0.1f, "E14 no card jumps into place at the end");
        int[] byDistance = [.. Enumerable.Range(0, cards.Length - 1).OrderBy(i => Vector2.Distance(cards[i], landed))];
        float nearest = one[byDistance[0]], farthest = one[byDistance[^1]];
        check(nearest > 3 && farthest is > 0.2f and < 3 && nearest > 3 * farthest, "E14 the near cards tremble a lot, the far ones a little");
        check(byDistance.All(i => two[i] > 1.5f * one[i]) && one[^1] == 0 && two[^1] == 0, "E14 two Tributes hit harder everywhere, and the monster that landed stays put");
    }
}
