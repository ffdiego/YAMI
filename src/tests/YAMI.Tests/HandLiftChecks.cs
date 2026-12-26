using System.Numerics;
using YAMI.LookAndFeel;
using YAMI.LookAndFeel.Enhanced.Motion;
using YAMI.LookAndFeel.Enhanced.Sprites;

/// <summary>The hovered hand card stays up, E16 the slammed monster, E17 the rounded corners.</summary>
static class HandLiftChecks
{
    public static void Run(Action<bool, string> check)
    {
        var style = new DuelLookAndFeel();
        object a = new(), b = new(), c = new(), drawn = new();
        var hand = new HandLift<object>();
        hand.Synchronize([a, b, c]);
        hand.Hovered = 2;
        for (int i = 0; i < 40; i++) hand.Move(1, style);
        int up = hand.At(2);
        hand.Synchronize([b, c, drawn]);
        check(up == HandPresentation.HoverOffset && hand.Hovered == 1 && hand.At(1) == up && hand.At(0) == 0 && hand.At(2) == 0, "V62 a hovered card keeps its height when another leaves or arrives");
        hand.Synchronize([b, drawn]);
        check(hand.Hovered == -1 && hand.At(0) == 0 && hand.At(1) == 0 && hand.At(9) == 0, "V62 the height goes away with its card");

        foreach (int tributes in new[] { 1, 2 })
        {
            Vector2 from = new(525, 600), zone = new(440, 370);
            var landing = new TributeLanding(from, zone, 0.5f, 0.25f, tributes);
            float Fallen(int update) => landing.Height(update - 1) - landing.Height(update);
            const int still = TributeLanding.Rise + TributeLanding.Hold, end = TributeLanding.Updates;
            check(landing.Center(0) == from && landing.Scale(0) == 0.5f && landing.Center(still).X == zone.X && landing.Center(still).Y < zone.Y && MathF.Abs(landing.Scale(still) - TributeLanding.ShownScale) < 0.001f &&
                landing.Center(end) == zone && MathF.Abs(landing.Scale(end) - 0.25f) < 0.001f && TributeLanding.Lean(end) == 0 && TributeLanding.Upright(end) == 0 && TributeLanding.Dark(end) == 0,
                $"E16 {tributes} Tribute(s): from the hand, shown over its own zone, and exactly onto it");
            check(Enumerable.Range(end - TributeLanding.Fall + 1, TributeLanding.Fall - 1).All(i => Fallen(i + 1) > Fallen(i)) && landing.Height(end - TributeLanding.Fall) > landing.Height(still) &&
                Enumerable.Range(TributeLanding.Rise, end - TributeLanding.Rise).All(i => landing.Center(i).X == zone.X) && MathF.Abs(landing.Scale(TributeLanding.Rise - 0.01f) - landing.Scale(TributeLanding.Rise)) < 0.01f,
                $"E16 {tributes} Tribute(s): it is drawn up, falls straight down and hits at its fastest");
        }

        foreach (var (width, height) in new[] { (472, 688), (944, 1376), (400, 580), (200, 288) })
        {
            var card = new byte[width * height * 4];
            card.AsSpan().Fill(255);
            CardCorners.Round(card, width, height);
            int Alpha(int x, int y) => card[(y * width + x) * 4 + 3];
            int radius = (int)MathF.Ceiling(CardCorners.Radius(width));
            check(Alpha(0, 0) == 0 && Alpha(width - 1, 0) == 0 && Alpha(0, height - 1) == 0 && Alpha(width - 1, height - 1) == 0 && Alpha(radius, 0) == 255 && Alpha(0, radius) == 255 &&
                Alpha(radius, radius) == 255 && Alpha(width / 2, height / 2) == 255 && card[0] == 255, $"E17 the corners of a {width}x{height} card are cut, 12 in 440, and nothing else");
        }
    }
}
