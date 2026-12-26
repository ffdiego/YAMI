using System.Drawing;
using System.Numerics;
using YAMI.LookAndFeel;
using YAMI.LookAndFeel.Enhanced.Motion;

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

        foreach (var character in DuelCharacter.All)
            foreach (int reaction in character.Reactions)
            {
                var (x, y, width, height) = ReactionFrame.Face(character.Id, reaction);
                check(x >= 0 && y >= 0 && Math.Abs(width * ReactionFrame.Height - height * ReactionFrame.Width) <= 2 * ReactionFrame.Width, $"E7 the face of {character.Name}'s reaction{reaction:00} keeps the panel's proportions");
            }
        foreach (var (who, scene) in new[] { ("kaiba", 100), ("yugi", 100), ("yugi", 101) }.Concat(Enumerable.Range(110, 6).Select(scene => ("yugi", scene))))
        {
            var (x, y, width, height) = ReactionFrame.Face(who, scene);
            check(x >= 0 && y >= 0 && x + width <= 800 && y + height <= 600 && Math.Abs(width * ReactionFrame.Height - height * ReactionFrame.Width) <= 2 * ReactionFrame.Width, $"I08 {who}'s scene {scene} has a face for the panel");
        }
        check(MathF.Abs(ReactionFrame.Growth(0, null)) < 0.001f && ReactionFrame.Growth(ReactionFrame.In / 2f, null) > 0.9f && MathF.Abs(ReactionFrame.Growth(200, null) - 1) < 0.001f &&
            ReactionFrame.Growth(200, 0) == 0 && MathF.Abs(ReactionFrame.Growth(200, ReactionFrame.Out) - 1) < 0.001f, "E22 the panel springs up, stays and shrinks away");
        var corners = ReactionFrame.Corners(new Vector2(100, 50), 1, 0);
        check(corners.All(c => MathF.Abs(c.X - 100) <= ReactionFrame.Width / 2f && MathF.Abs(c.Y - 50) <= ReactionFrame.Height / 2f), "E7 the slanted panel stays in its box");
        check(ReactionFrame.Corners(new(100, 50), 0.5f, 5).All(c => Vector2.Distance(c, new(100, 50)) <= Vector2.Distance(default, new(ReactionFrame.Width, ReactionFrame.Height)) / 4 + 0.01f), "E22 a smaller panel is smaller, tilted or not");

        var table = new RectangleF(205, 0, 595, 600);
        var random = new Random(22);
        RectangleF[] some = [new(300, 200, 80, 114), new(500, 80, 80, 114), new(420, 330, 80, 114)];
        var places = Enumerable.Range(0, 60).Select(_ => ReactionPlace.Choose(table, some, null, random)).ToArray();
        check(places.All(place => place.Cost(some) == 0 && place.Size == 1), "E22 with room, no card is under the picture");
        check(places.Select(place => place.Middle).Distinct().Count() > 30 && places.All(place => ReactionFrame.Corners(place.Middle, 1, 0).All(c => c.X >= table.Left && c.X <= table.Right && c.Y >= 0 && c.Y <= 600)),
            "E22 the place is drawn by lot, on the table");
        check(places.All(place => Vector2.Distance(ReactionPlace.Choose(table, some, place.Middle, random).Middle, place.Middle) > ReactionFrame.Width), "E22 the next one is somewhere else");
        // Cards everywhere but for a gap where only the smaller picture fits.
        RectangleF[] narrow = [new(205, 0, 595, 240), new(205, 360, 595, 240), new(205, 240, 200, 120), new(600, 240, 200, 120)];
        check(ReactionPlace.Choose(table, narrow, null, random) is { Size: < 1 } small && small.Cost(narrow) == 0, "E22 a smaller picture rather than a covered card");
        // The same gap, over the phase buttons: they give way to a card, not to an empty table.
        check(ReactionPlace.Choose(table, narrow, null, random, [new(405, 240, 195, 120)]).Cost(narrow) == 0 &&
            Enumerable.Range(0, 20).All(_ => ReactionPlace.Choose(table, some, null, random, [new(205, 0, 60, 600)]) is { Middle.X: > 340 }), "E22 the buttons are covered only to spare a card");
        // Each side keeps to its half, with its picture whole, even when every zone of it is taken.
        RectangleF[] rows = [.. from y in new[] { 104, 212, 316, 424 } from x in Enumerable.Range(0, 5) select new RectangleF(344 + x * 78, y, 50, 72)];
        check(new[] { true, false }.All(near => Enumerable.Range(0, 30).All(_ => ReactionPlace.Choose(ReactionPlace.Half(table, near), rows, new(500, near ? 450 : 150), random) is var place &&
            ReactionFrame.Corners(place.Middle, place.Size, 0).All(c => near ? c.Y >= 300 : c.Y <= 300))), "E22 a reaction stays on the side of who reacts, even on a full table");
        RectangleF[] full = [new(205, 0, 595, 400), new(205, 400, 300, 200), new(505, 400, 295, 180)];
        var least = ReactionPlace.Choose(table, full, null, random);
        check(least.Cost(full) > 0 && least.Middle.X > 500 && least.Middle.Y > 500, "E22 on a full table, where it hides the least");
    }
}
