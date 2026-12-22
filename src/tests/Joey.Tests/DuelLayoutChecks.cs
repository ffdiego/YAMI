using Joey.LookAndFeel;
using Joey.LookAndFeel.Enhanced;

/// <summary>E13: every arrangement of the duel screen fits its own screen and leaves the table alone.</summary>
static class DuelLayoutChecks
{
    public static void Run(Action<bool, string> check)
    {
        var plain = new DuelLookAndFeel().Layouts;
        var enhanced = new EnhancedLookAndFeel().Layouts;
        check(plain[0] is ClassicDuelLayout && enhanced[0] is ClassicDuelLayout && enhanced.Select(l => l.Id).Distinct().Count() == enhanced.Count &&
            plain.All(l => enhanced.Any(e => e.Id == l.Id)), "E13 the original's layout is the default, and Enhanced keeps the plain ones");
        foreach (var layout in enhanced)
            foreach (double shape in new[] { 4 / 3.0, 16 / 10.0, 16 / 9.0, 21 / 9.0, 0.6 })
            {
                int width = layout.Width(shape), left = layout.TableLeft(width), right = left + DuelLayout.TableWidth;
                bool Beside(CardBounds place) => place.X >= 0 && place.Y >= 0 && place.X + place.Width <= width && place.Y + place.Height <= DuelLayout.Height &&
                    (place.X + place.Width <= left || place.X >= right);
                var parts = new List<CardBounds>();
                foreach (bool near in new[] { false, true })
                {
                    var life = layout.Life(near, width);
                    parts.AddRange([life.Number, life.Meter, new(life.Marks.X, life.Marks.Y, 13, 38)]);
                }
                if (layout.Card(width) is { } card) parts.Add(card);
                if (layout.Text(width) is { } text) parts.AddRange([text.Heading, text.Description]);
                bool Apart(CardBounds a, CardBounds b) => a.X + a.Width <= b.X || b.X + b.Width <= a.X || a.Y + a.Height <= b.Y || b.Y + b.Height <= a.Y;
                check(left >= 0 && right <= width && parts.All(Beside) && (layout is ClassicDuelLayout || !parts.SelectMany((a, i) => parts.Skip(i + 1).Select(b => (a, b))).Any(p => !Apart(p.a, p.b))),
                    $"E13 {layout.Id} at {shape:0.00}: everything on the screen, beside the table and apart");
                check(layout.Card(width) is not null || layout.FloatingCardHeight > 0, $"E13 {layout.Id} shows the inspected card somewhere");
            }
    }
}
