using System.Numerics;
using Joey.LookAndFeel.Enhanced.Motion;

/// <summary>E11: the scenes start and end on the table, and a broken card starts whole.</summary>
static class ShowcaseChecks
{
    public static void Run(Action<bool, string> check)
    {
        check(ActivationShowcase.Lift(0) == 0 && ActivationShowcase.Lift(ActivationShowcase.Rise) == 1 && ActivationShowcase.Lift(ActivationShowcase.Updates) == 0 &&
            Enumerable.Range(0, ActivationShowcase.Updates).All(i => MathF.Abs(ActivationShowcase.Lift(i + 1) - ActivationShowcase.Lift(i)) < 0.15f),
            "E11 the activated card leaves its zone and comes back without a jump");
        check(BattleShowcase.Outside(0) == 1 && BattleShowcase.Outside(BattleShowcase.Enter) == 0 && BattleShowcase.Lunge(BattleShowcase.Enter) == 0 &&
            MathF.Abs(BattleShowcase.Lunge(BattleShowcase.Strike) - 1) < 0.001f && BattleShowcase.Flash(BattleShowcase.Strike) == 1 && BattleShowcase.Flash(BattleShowcase.Strike - 1) == 0 &&
            BattleShowcase.Broken(BattleShowcase.Strike) == 0 && BattleShowcase.Broken(BattleShowcase.Leave) == 1 && BattleShowcase.Presence(BattleShowcase.Updates) == 0,
            "E11 the attacker strikes before the other card breaks, and the scene goes away");

        check(BattleShowcase.Clock(50, reveals: false) == 50 && BattleShowcase.Length(false) == BattleShowcase.Updates &&
            BattleShowcase.FaceUp(BattleShowcase.Enter, true) == 0 && BattleShowcase.FaceUp(BattleShowcase.Enter + BattleShowcase.TurnEnd, true) == 1 && BattleShowcase.FaceUp(0, false) == 1 &&
            Enumerable.Range(BattleShowcase.Enter, BattleShowcase.Reveal + 1).All(i => BattleShowcase.Clock(i, true) == BattleShowcase.Enter) &&
            BattleShowcase.Clock(BattleShowcase.Length(true), true) == BattleShowcase.Updates,
            "E12 a Set defender lies face-down, turns over and is seen face-up before the blow");

        var shards = new CardShards(new Random(3), new(1, 0));
        var whole = shards.At(0).ToArray();
        check(whole.Length == CardShards.Columns * CardShards.Rows && whole.All(s => s.Degrees == 0 && s.Opacity == 1 &&
            Vector2.Distance(s.From, new(s.X + s.Width / 2 - 0.5f, s.Y + s.Height / 2 - 0.5f)) < 0.0001f), "E11 the pieces start as the whole card");
        var gone = shards.At(1).ToArray();
        check(gone.All(s => s.Opacity == 0) && gone.Average(s => s.From.X) > 0.4f, "E11 the pieces fly the way of the blow and vanish");
    }
}
