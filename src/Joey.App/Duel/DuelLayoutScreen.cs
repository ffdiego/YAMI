using System.Numerics;
using Joey.Core;
using Joey.LookAndFeel;
using Joey.LookAndFeel.Enhanced.CardFaces;
using Raylib_cs;

// E13: the arrangements of the duel screen. A DuelLayout only gives positions; everything is drawn here with the original's
// art. The table keeps its own coordinates, so its code does not know about layouts: the whole of it is drawn, and the
// pointer read, some pixels to the side.
static partial class Game
{
    /// <summary>What is drawn, and the pointer, moved sideways until it is disposed.</summary>
    readonly struct CanvasShift : IDisposable
    {
        private readonly int by;
        public CanvasShift(int by)
        {
            this.by = by;
            if (by == 0) return;
            canvasShift += by;
            mouse.X -= by;
            Rlgl.PushMatrix();
            Rlgl.Translatef(by, 0, 0);
        }
        public void Dispose()
        {
            if (by == 0) return;
            Rlgl.PopMatrix();
            mouse.X += by;
            canvasShift -= by;
        }
    }

    static int canvasShift;
    static CardFaceRenderer? largeCardFaces;
    static readonly DuelLookAndFeel plainLookAndFeel = new();

    static DuelLookAndFeel LayoutsFrom => enhanced is not null && enhancedView ? enhanced : plainLookAndFeel;
    static IReadOnlyList<DuelLayout> DuelLayouts => LayoutsFrom.Layouts;

    /// <summary>The player's choice, or <c>--duel-layout=ID</c>. What this look and feel does not offer falls back to its default,
    /// and the runs that measure the original's timing always take the original's.</summary>
    static DuelLayout ActiveDuelLayout
    {
        get
        {
            var layouts = DuelLayouts;
            if (replayFrameElapsed is not null) return layouts[0];
            string? id = playerOptions.DuelLayout ?? Option(startupArgs, "--duel-layout=");
            return layouts.FirstOrDefault(layout => layout.Id == id) ?? LayoutsFrom.DefaultLayout;
        }
    }

    static int DuelWidth() => ActiveDuelLayout.Width(Raylib.GetScreenWidth() / (double)Math.Max(1, Raylib.GetScreenHeight()));
    static int DuelTableShift => ActiveDuelLayout.TableLeft(logicalWidth) - DuelLayout.NativeTableLeft;

    /// <summary>F2 in a duel: the next arrangement, at once.</summary>
    static void ReadDuelLayoutKey()
    {
        if (ConsoleCapturesInput || !Raylib.IsKeyPressed(KeyboardKey.F2)) return;
        var layouts = DuelLayouts;
        if (layouts.Count < 2) return;
        int next = (layouts.ToList().IndexOf(ActiveDuelLayout) + 1) % layouts.Count;
        ChangePlayerOptions(playerOptions with { DuelLayout = layouts[next].Id }, applyStyle: false);
        layoutNoticeUntil = Raylib.GetTime() + 2.5;
    }
    static double layoutNoticeUntil;

    /// <summary>What is behind and around the table.</summary>
    static void DrawDuelSurround()
    {
        var background = graphics.Texture(DatGraphics.DuelDetailBackground);
        var layout = ActiveDuelLayout;
        if (layout is ClassicDuelLayout) { Raylib.DrawTexture(background, 0, 0, Color.White); return; }
        using var canvas = new CanvasShift(-canvasShift);
        int left = layout.TableLeft(logicalWidth), right = left + DuelLayout.TableWidth;
        DrawBricks(background, 0, left);
        if (layout.Text(logicalWidth) is { } text)
        {
            // The original's parchment, between the two brick bands.
            int top = layout.Life(near: false, logicalWidth).Meter is var meter ? meter.Y * 2 + meter.Height - 2 : 0;
            Raylib.DrawTexturePro(background, new(4, 80, 180, 280), new(0, top, left, DuelLayout.Height - 2 * top), Vector2.Zero, 0, Color.White);
        }
        // The torn edge, on both sides when the table does not reach the border.
        const int edge = DuelSurfaceLayout.SidebarWidth - DuelLayout.NativeTableLeft;
        Raylib.DrawTextureRec(background, new(DuelLayout.NativeTableLeft, 0, edge, DuelLayout.Height), new(left, 0), Color.White);
        if (right >= logicalWidth) return;
        DrawBricks(background, right + edge, logicalWidth);
        Raylib.DrawTextureRec(background, new(DuelLayout.NativeTableLeft, 0, -edge, DuelLayout.Height), new(right, 0), Color.White);
    }

    /// <summary>Two courses of the panel's own bricks, repeated.</summary>
    static void DrawBricks(Texture2D background, int from, int to)
    {
        const int sourceX = 12, sourceY = 571, width = 160, height = 29;
        for (int row = 0; row * height < DuelLayout.Height; row++)
            for (int x = from - row * 57 % width; x < to; x += width)
            {
                int start = Math.Max(x, from), end = Math.Min(x + width, to);
                if (end > start)
                    Raylib.DrawTextureRec(background, new(sourceX + start - x, sourceY, end - start, height), new(start, row * height), Color.White);
            }
    }

    static void DrawLayoutPanel()
    {
        var layout = ActiveDuelLayout;
        using var canvas = new CanvasShift(-canvasShift);
        foreach (bool near in new[] { false, true }) DrawLayoutLife(layout.Life(near, logicalWidth), near);
        DrawMatchMarks(near => layout.Life(near, logicalWidth).Marks);
        if (layout.Card(logicalWidth) is { } place) DrawInspectedCard(place, detailShowsBack ? null : detailCard);
        if (layout.Text(logicalWidth) is { } text && !detailShowsBack && detailCard is { } card) DrawCardWords(text, card);
    }

    static void DrawLayoutLife(DuelLifePlace place, bool near)
    {
        int displayed = lifeDisplays[near ? ViewPlayer : 1 - ViewPlayer].Displayed;
        var trough = graphics.Texture(near ? DatGraphics.LifeBackgroundNear : DatGraphics.LifeBackgroundFar);
        var fill = graphics.Texture(near ? DatGraphics.LifeFillNear : DatGraphics.LifeFillFar);
        var meter = place.Meter;
        // The heart is at the number's end. An upright bar is the same one turned.
        float length = place.Vertical ? meter.Height : meter.Width, thickness = place.Vertical ? meter.Width : meter.Height;
        const int heart = 28, inset = 2; // the heart, then the trough the fill goes in, as in lifepoint.txt
        float across = thickness / trough.Height, along = (length - heart * across) / (trough.Width - heart);
        float degrees = !place.Vertical ? 0 : near ? -90 : 90;
        Vector2 At(float u, float v) => !place.Vertical ? new(meter.X + u, meter.Y + v)
            : near ? new(meter.X + v, meter.Y + meter.Height - u) : new(meter.X + meter.Width - v, meter.Y + u);
        // Only the trough is stretched; the heart keeps its shape.
        void Piece(Texture2D texture, float from, float width, float u, float v, float stretch)
        {
            var at = At(u, v * across);
            Raylib.DrawTexturePro(texture, new(from, 0, width, texture.Height), new(at.X, at.Y, width * stretch, texture.Height * across), Vector2.Zero, degrees, Color.White);
        }
        Piece(trough, 0, heart, 0, 0, across);
        Piece(trough, heart, trough.Width - heart, heart * across, 0, along);
        int filled = NativeLifeHud.FilledBarPixels(displayed, fill.Width);
        if (filled > 0) Piece(fill, 0, filled, heart * across, inset, along);

        var font = graphics.Texture(DatGraphics.LifeNumberFont);
        int glyph = NativeLifeHud.GlyphWidth(font.Width, NativeLifeHud.DigitGlyphCount);
        int[] digits = NativeLifeHud.DecimalGlyphs(displayed);
        float size = Math.Min(place.Number.Height / (float)font.Height, place.Number.Width / (float)(glyph * Math.Max(4, digits.Length)));
        float x = place.Number.X + (place.Number.Width - digits.Length * glyph * size) / 2, y = place.Number.Y + (place.Number.Height - font.Height * size) / 2;
        foreach (int digit in digits)
        {
            Raylib.DrawTexturePro(font, new(digit * glyph, 0, glyph, font.Height), new(x, y, glyph * size, font.Height * size), Vector2.Zero, 0, Color.White);
            x += glyph * size;
        }
        if (place.Vertical) return;
        var background = graphics.Texture(DatGraphics.DuelDetailBackground);
        Raylib.DrawTextureRec(background, new(12, near ? 527 : 0, 46, 38), new(12, place.Number.Y - 1), Color.White);
    }

    /// <summary>The card, or the back of one, as large as fits the place.</summary>
    static void DrawInspectedCard(CardBounds place, Card? card, float opacity = 1)
    {
        var tint = new Color(255, 255, 255, (int)(255 * opacity));
        void Fit(Texture2D texture, bool upsideDown)
        {
            float scale = Math.Min(place.Width / (float)texture.Width, place.Height / (float)texture.Height);
            float width = texture.Width * scale, height = texture.Height * scale;
            Raylib.DrawTexturePro(texture, new(0, 0, texture.Width, upsideDown ? -texture.Height : texture.Height),
                new(place.X + (place.Width - width) / 2, place.Y + (place.Height - height) / 2, width, height), Vector2.Zero, 0, tint);
        }
        if (card is null) { if (duelTheme.CardBack is Texture2D back) Fit(back, false); return; }
        if (enhanced is not null && enhancedView && place.Height * canvasZoom > CardFaceRenderer.Height)
        {
            if (largeCardFaces!.TryTexture(card, out var large)) { Fit(large, true); return; }
        }
        var (texture, turned) = LargeCard(card);
        Fit(texture, turned);
    }

    static void DrawCardWords(DuelTextPlace place, Card card)
    {
        Color Ink(uint code) { var (r, g, b) = NativeDetailPanel.DecodeColorRef(code); return new((int)r, (int)g, (int)b, 255); }
        var regular = duelTheme.ReadingFont(bold: false) ?? Raylib.GetFontDefault();
        var bold = duelTheme.ReadingFont(bold: true) ?? regular;
        float Measure(Font font, string text, float size) => TextWidth(font, text, size, 0);
        var heading = place.Heading;
        float y = heading.Y;
        void Line(Font font, string text, float size, Color color)
        {
            foreach (var line in NativeDetailPanel.Wrap(text, null, "", value => (int)MathF.Ceiling(Measure(font, value, size)), heading.Width))
            {
                if (line.Value.Length == 0) continue;
                DrawTextAt(font, line.Value, new(heading.X, y), size, 0, color);
                y += size * 1.12f;
            }
        }
        Line(bold, card.Name, place.TextSize * 1.5f, Ink(NativeDetailPanel.NameColorRef));
        y += 6;
        Line(regular, card.IsMonster ? NativeDetailPanel.TypeLine(card.ClassCode) ?? "" : card.ClassCode == 21 ? "[Trap Card]" : "[Spell Card]", place.TextSize, Ink(NativeDetailPanel.StatsColorRef));
        if (card.IsMonster)
        {
            Line(regular, $"Level {card.Level}", place.TextSize, Ink(NativeDetailPanel.DescriptionColorRef));
            y = heading.Y + heading.Height - place.TextSize * 1.4f * 2 - 4;
            Line(bold, $"ATK  {card.Attack}", place.TextSize * 1.4f, Ink(NativeDetailPanel.NameColorRef));
            Line(bold, $"DEF  {card.Defense}", place.TextSize * 1.4f, Ink(NativeDetailPanel.NameColorRef));
        }

        var box = place.Description;
        float advance = place.TextSize * 1.16f;
        var words = NativeDetailPanel.Wrap("", null, card.Description, value => (int)MathF.Ceiling(Measure(regular, value, place.TextSize)), box.Width)
            .Where(line => line.Kind == NativeDetailPanel.LineKind.Description).ToArray();
        int visible = (int)(box.Height / advance);
        if (!GraveyardBrowseOpen) duelDescriptionScroll -= (int)Raylib.GetMouseWheelMove() * 2;
        duelDescriptionScroll = Math.Clamp(duelDescriptionScroll, 0, Math.Max(0, words.Length - visible));
        for (int i = 0; i < visible && i + duelDescriptionScroll < words.Length; i++)
            DrawTextAt(regular, words[i + duelDescriptionScroll].Value, new(box.X, box.Y + i * advance), place.TextSize, 0, Ink(NativeDetailPanel.DescriptionColorRef));
        if (words.Length > visible) // where the text is, as the original's scroll line
            Raylib.DrawRectangle(box.X + box.Width + 2, (int)(box.Y + box.Height * duelDescriptionScroll / (float)words.Length), 3, (int)(box.Height * visible / (float)words.Length), Ink(NativeDetailPanel.StatsColorRef));
    }

    static Card? floatingCard;
    static double floatingSince;
    static bool floatingDismissed;

    /// <summary>The card under the pointer, over the table on the other side. A click puts it away until another card is pointed at.</summary>
    static void DrawFloatingInspection(bool allowed)
    {
        int height = ActiveDuelLayout.FloatingCardHeight;
        var pointed = height == 0 || !allowed ? null : listCardPointed ?? (FindHoveredDuelCard() is { Back: false, Card: { } hovered } ? hovered : null);
        if (!ReferenceEquals(pointed, floatingCard))
        {
            floatingCard = pointed;
            floatingSince = Raylib.GetTime();
            floatingDismissed = false;
        }
        if (Raylib.IsMouseButtonDown(MouseButton.Left) || Raylib.IsMouseButtonDown(MouseButton.Right)) floatingDismissed = true;
        const double wait = 0.35, fade = 0.12;
        double shown = Raylib.GetTime() - floatingSince - wait;
        if (floatingCard is not { } card || floatingDismissed || shown <= 0) return;

        using var canvas = new CanvasShift(-canvasShift);
        int table = ActiveDuelLayout.TableLeft(logicalWidth), width = height * CardFaceRenderer.Width / CardFaceRenderer.Height;
        bool right = mouse.X < table + DuelLayout.TableWidth / 2;
        int free = right ? logicalWidth - mouse.X is var room ? (int)room - 40 : 0 : (int)mouse.X - 40;
        if (listCardPointed is not null || free < width)
        {
            width = Math.Clamp(free, 180, width);
            height = width * CardFaceRenderer.Height / CardFaceRenderer.Width;
        }
        float opacity = (float)Math.Min(1, shown / fade);
        int x = right ? logicalWidth - width - 14 : 14, y = (DuelLayout.Height - height) / 2;
        DrawCardShadow(new(x + 10 + width / 2f, y + 12 + height / 2f), width, height, 0, 110 * opacity);
        DrawInspectedCard(new(x, y, width, height), card, opacity);
    }

    static void DrawLayoutNotice()
    {
        if (Raylib.GetTime() >= layoutNoticeUntil) return;
        using var canvas = new CanvasShift(-canvasShift);
        UiMessage($"Layout: {ActiveDuelLayout.Name}  (F2)", logicalWidth / 2, 20);
    }
}
