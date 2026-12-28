using YAMI.LookAndFeel;
using YAMI.LookAndFeel.Enhanced;
using YAMI.LookAndFeel.Enhanced.Board;

/// <summary>E13: every arrangement of the duel screen fits its own screen and leaves the table alone.</summary>
static class DuelLayoutChecks
{
    public static void Run(Action<bool, string> check)
    {
        var (originals, high) = (new DuelLookAndFeel(), new EnhancedLookAndFeel());
        var plain = originals.Layouts;
        check(originals.DefaultLayout is ClassicDuelLayout && high.DefaultLayout is TallCardDuelLayout && high.Layouts.Select(l => l.Id).SequenceEqual(["classic", "tall-card"]) &&
            !high.Layouts.Any(l => high.ShelvedLayouts.Any(shelved => shelved.Id == l.Id)), "E13 the Tall card is Enhanced's own layout, and the others are not offered");
        DuelLayout[] enhanced = [.. high.Layouts, .. high.ShelvedLayouts];
        check(plain[0] is ClassicDuelLayout && enhanced[0] is ClassicDuelLayout && enhanced.Select(l => l.Id).Distinct().Count() == enhanced.Length &&
            plain.All(l => enhanced.Any(e => e.Id == l.Id)), "E13 the original's layout is the default, and Enhanced keeps the plain ones");
        check(originals.DefaultLayout.CardBesideLists is null && high.DefaultLayout is { CardBesideLists: { } beside } tall && tall.Card(DuelLayout.Wide) is { } inDuel &&
            (beside.Width, beside.Height) == (inDuel.Width, inDuel.Height) && beside.Y >= DuelLayout.ListSigns && beside.Y + beside.Height <= DuelLayout.Height,
            "E26 the lists show the inspected card as large as the duel does, under their signs; the original's look keeps its own panel");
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
