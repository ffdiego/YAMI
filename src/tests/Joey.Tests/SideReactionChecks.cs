using System.Numerics;
using Joey.LookAndFeel.Enhanced.Motion;

/// <summary>E7: the reactions beside the duel take turns, and their panel shows a face.</summary>
static class SideReactionChecks
{
    public static void Run(Action<bool, string> check)
    {
        var turn = new ReactionTurn<string>();
        check(turn.Offer("voice", false, 0) && turn.Offer("face", true, 0.1) && turn.Current == "face", "E7 a picture takes the place of a mere voice");
        check(!turn.Offer("second", true, 1) && !turn.Offer("mumble", false, 1.2) && turn.Current == "face" && turn.Next(2) && turn.Current == "second", "E7 a second picture waits for the first, and a voice does not take its place");
        check(!turn.Offer("old", true, 3) && !turn.Offer("new", true, 4) && turn.Next(5) && turn.Current == "new", "E7 only the latest of the pictures waits");
        check(!turn.Offer("late", true, 6) && !turn.Next(6 + ReactionTurn<string>.Patience + 0.1) && turn.Current is null, "E7 what waited too long is not said");
        turn.Offer("a", true, 0);
        turn.Offer("b", true, 0);
        turn.Clear();
        check(turn.Current is null && !turn.Next(0), "E7 a duel that ends leaves no reaction waiting");

        foreach (int reaction in new[] { 1, 2, 4, 5, 6, 7, 8, 10, 12, 13 })
        {
            var (x, y, width, height) = ReactionFrame.Face(reaction);
            check(x >= 0 && y >= 0 && Math.Abs(width * ReactionFrame.Height - height * ReactionFrame.Width) <= 2 * ReactionFrame.Width, $"E7 the face of reaction{reaction:00} keeps the panel's proportions");
        }
        check(MathF.Abs(ReactionFrame.Outside(0, null) - 1) < 0.001f && MathF.Abs(ReactionFrame.Outside(ReactionFrame.In, null)) < 0.001f && MathF.Abs(ReactionFrame.Outside(200, null)) < 0.001f && ReactionFrame.Outside(200, 0) == 1 &&
            MathF.Abs(ReactionFrame.Outside(200, ReactionFrame.Out)) < 0.001f, "E7 the panel comes from the border, stays and goes back to it");
        var corners = ReactionFrame.Corners(new Vector2(100, 50));
        check(corners.All(c => c.X >= 100 && c.X <= 100 + ReactionFrame.Width && c.Y >= 50 && c.Y <= 50 + ReactionFrame.Height), "E7 the slanted panel stays in its box");
    }
}
