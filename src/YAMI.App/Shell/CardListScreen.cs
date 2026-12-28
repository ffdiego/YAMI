using YAMI.Core;
using YAMI.LookAndFeel;
using Raylib_cs;
using System.Numerics;

// U5: the Card List, on the original's own resources (j/list), with a name search the original does not have.
static partial class Game
{
    static readonly TextFieldModel cardSearch = new(50);
    static readonly CardBounds cardListText = new(14, 398, 180, 190);
    static List<Card>? cardListMatches;
    static bool cardListMatchesJoey;
    static int cardListColumns;

    static void DrawCards()
    {
        // On a wide window the shutter is wider and has more columns; what is on its right moves along (U3).
        int extra = ListWidth - 800;
        using (new CanvasShift(ListShift)) DrawCardListBackground(extra);
        DrawTallCardWall();
        using var beside = new CanvasShift(ListShift);
        Raylib.DrawTexture(graphics.Texture(@"j\list\e_cardlistmoji2.bmp"), 205, 0, Color.White);
        bool back = Raylib.CheckCollisionPointRec(mouse, new Rectangle(692 + extra, 0, 108, 93));
        Focusable(new(692 + extra, 0, 108, 93));
        Raylib.DrawTexture(graphics.Texture(back ? @"j\list\e_back2.bmp" : @"j\list\e_back1.bmp"), 692 + extra, 0, Color.White);
        if (back && ButtonPressed(MouseButton.Left) || ButtonPressed(MouseButton.Right)) ReturnToMenu();

        var resources = graphics.CardList;
        var grid = resources.Grid.Widened(extra);
        if (grid.Columns != cardListColumns) (page, cardListColumns) = (selected / grid.PageSize, grid.Columns); // keeps the card in sight
        SceneSprite Moved(SceneSprite sprite, int by) => sprite with { X = sprite.X + by };
        void Restart() { page = selected = detailScroll = 0; cardListMatches = null; }
        if (TextField(cardSearch, new(225, 83, 455 + extra, 26), "Search by name")) Restart();
        if (SpriteButton(joeyOnly ? CardListResources.All : CardListResources.AllSelected, resources.AllPosition, joeyOnly))
        { joeyOnly = false; Restart(); }
        if (SpriteButton(joeyOnly ? CardListResources.JoeySelected : CardListResources.Joey, Moved(resources.JoeyPosition, extra), !joeyOnly))
        { joeyOnly = true; Restart(); }
        if (cardListMatches is null || cardListMatchesJoey != joeyOnly)
        {
            cardListMatches = CardSearch.ByName(joeyOnly ? joeyCards : orderedCards, cardSearch.Text, cardTexts.Translated);
            cardListMatchesJoey = joeyOnly;
        }
        var found = cardListMatches;

        int lastPage = grid.LastPage(found.Count);
        page = Math.Clamp(page, 0, lastPage);
        int wheel = Math.Sign(Raylib.GetMouseWheelMove());
        int turn = PageArrow(CardListResources.Left, Moved(resources.Previous, extra / 2), page > 0) ? -1 : 0;
        if (PageArrow(CardListResources.Right, Moved(resources.Next, extra / 2), page < lastPage)) turn = 1;
        if (KeyTyped(KeyboardKey.PageUp)) turn = -1;
        if (KeyTyped(KeyboardKey.PageDown)) turn = 1;
        if ((mouse.X >= 210 || TallCard is not null) && wheel != 0) turn = -wheel;
        if (turn != 0 && Math.Clamp(page + turn, 0, lastPage) is var next && next != page)
        {
            page = next;
            selected = page * grid.PageSize;
            detailScroll = 0;
        }
        SpriteNumber(found.Count == 0 ? 0 : page + 1, Moved(resources.CurrentPage, extra / 2));
        SpriteNumber(found.Count == 0 ? 0 : lastPage + 1, Moved(resources.TotalPages, extra / 2));
        // The original counts the unlocked cards here; nothing is locked in this one, so it is matches / all.
        DrawCardCount(found.Count, (joeyOnly ? joeyCards : orderedCards).Count, Moved(resources.CountPosition, extra));
        if (found.Count == 0) { UiText("No card has that name.", 232, 122, Color.Black); return; }

        int first = page * grid.PageSize, hover = grid.Hit(mouse.X, mouse.Y);
        if (hover >= 0 && first + hover < found.Count && selected != first + hover) { selected = first + hover; detailScroll = 0; }
        selected = Math.Clamp(selected, 0, found.Count - 1);
        for (int slot = 0; slot < grid.PageSize && first + slot < found.Count; slot++)
        {
            var (x, y) = grid.Cell(slot);
            Focusable(new(x, y, CardGrid.CardWidth, CardGrid.CardHeight));
            DrawLoadingArtwork(found[first + slot], x, y, CardGrid.CardWidth, CardGrid.CardHeight);
            if (first + slot == selected) Raylib.DrawTexture(graphics.Texture(CardListResources.Frame), x - 4, y - 4, Color.White);
        }
        // Once this page is ready, the next one starts loading.
        if (ActiveCardFaces is { Pending: 0 } faces)
            foreach (var card in found.Skip(first + grid.PageSize).Take(grid.PageSize)) faces.Request(card);

        if (TallCard is { } tall) { using (new CanvasShift(-ListShift)) DrawInspectedCard(tall, found[selected]); return; }
        DrawLoadingArtwork(found[selected], 6, 87, 200, 290);
        if (mouse.X < 210) detailScroll -= wheel * 3;
        DrawCardListText(found[selected]);
    }

    /// <summary>The inspected card at the duel's size, where the layout gives it to these screens: its own text is large enough, so there is none beside it.</summary>
    static CardBounds? TallCard => screen is "deck" or "cards" ? ActiveDuelLayout.CardBesideLists : null;
    /// <summary>How far the rest of the screen goes to the right to make room for it, and what is left for that rest.</summary>
    static int ListShift => TallCard is { } card ? 2 * card.X + card.Width - ListPanelWidth : 0;
    static int ListWidth => logicalWidth - ListShift;
    const int ListPanelWidth = 217;

    /// <summary>The wall of list_bg.bmp behind the tall card, without the board of the text.</summary>
    static void DrawTallCardWall()
    {
        if (TallCard is null) return;
        var art = graphics.Texture(@"j\list\list_bg.bmp");
        // The plain part of the wall, between the poster and the board, and the edge of the shutter.
        const int wall = 205, bricks = 83, plain = 185, board = 325;
        void Piece(int x, int width, int at, int wide) =>
            Raylib.DrawTexturePro(art, new(x, plain, width, board - plain), new(at, bricks, wide, DuelLayout.Height - bricks), Vector2.Zero, 0, Color.White);
        Piece(0, wall, 0, ListShift + wall);
        Piece(wall, ListPanelWidth - wall, ListShift + wall, ListPanelWidth - wall);
        Raylib.DrawTextureRec(art, new(0, 0, wall, bricks), new(0, 0), Color.White);
        Raylib.DrawTextureRec(art, new(300, 0, ListShift, bricks), new(wall, 0), Color.White);
    }

    /// <summary>list_bg.bmp, pulled apart where that does not show: the shutter's slats and the dark floor are stretched, the
    /// bricks above repeated, and the drawings, the sign and the page plate keep their size.</summary>
    static void DrawCardListBackground(int extra)
    {
        var art = graphics.Texture(@"j\list\list_bg.bmp");
        if (extra == 0) { Raylib.DrawTexture(art, 0, 0, Color.White); return; }
        void Piece(int from, int to, int top, int bottom, int x, int width) => Raylib.DrawTexturePro(art,
            new Rectangle(from, top, to - from, bottom - top), new Rectangle(x, top, width, bottom - top), Vector2.Zero, 0, Color.White);
        const int bricks = 83, floor = 543;
        Piece(0, 560, 0, bricks, 0, 560);
        Piece(560 - extra, 560, 0, bricks, 560, extra);
        Piece(560, 800, 0, bricks, 560 + extra, 240);
        Piece(0, 250, bricks, floor, 0, 250);
        Piece(250, 740, bricks, floor, 250, 490 + extra);
        Piece(740, 800, bricks, floor, 740 + extra, 60);
        int half = extra / 2;
        Piece(0, 340, floor, 600, 0, 340);
        Piece(340, 385, floor, 600, 340, 45 + half);
        Piece(385, 620, floor, 600, 385 + half, 235);
        Piece(620, 655, floor, 600, 620 + half, 35 + extra - half);
        Piece(655, 800, floor, 600, 655 + extra, 145);
    }

    static void DrawCardCount(int shown, int total, SceneSprite topRight)
    {
        var digits = graphics.CornerKeyedBitmapTexture(CardListResources.CountDigits);
        var symbols = graphics.CornerKeyedBitmapTexture(CardListResources.CountSymbols);
        int width = digits.Width / 10;
        string text = $"{shown}/{total}";
        int x = topRight.X - text.Sum(c => c == '/' ? CardListResources.SlashWidth : width);
        foreach (char c in text)
        {
            var source = c == '/' ? new Rectangle(0, 0, CardListResources.SlashWidth, symbols.Height)
                : new Rectangle((c - '0') * width, 0, width, digits.Height);
            Raylib.DrawTextureRec(c == '/' ? symbols : digits, source, new(x, topRight.Y), Color.White);
            x += (int)source.Width;
        }
    }

    static void DrawCardListText(Card card)
    {
        string? stats = card.IsMonster
            ? $"{NativeDetailPanel.TypeLine(card.ClassCode)}\nLevel {card.Level}\n{NativeDetailPanel.StatsText(card.Attack, card.Defense)}" : null;
        var scrolled = DrawCardText(card, stats, cardListText, ref detailScroll);
        if (scrolled is not { } bar) return;
        // Where the visible part is in the whole text; the wheel moves it.
        int track = cardListText.Height, thumb = Math.Max(12, (int)(track * bar.Visible));
        int offset = (int)((track - thumb) * bar.Position);
        Raylib.DrawRectangle(cardListText.X + cardListText.Width + 3, cardListText.Y, 3, track, new Color(0, 0, 0, 50));
        Raylib.DrawRectangle(cardListText.X + cardListText.Width + 3, cardListText.Y + offset, 3, thumb, new Color(90, 50, 20, 220));
    }

    /// <summary>A card's name, the given lines and its text, with the duel panel's fonts and colours (NativeDetailPanel).</summary>
    /// <returns>When it does not all fit: the visible share and the position, from 0 to 1.</returns>
    static (float Visible, float Position)? DrawCardText(Card card, string? stats, CardBounds area, ref int scroll)
    {
        const int size = NativeDetailPanel.EnglishTextSize, advance = NativeDetailPanel.EnglishLineAdvance;
        Font normal = duelTheme.DetailTextFont(bold: false) ?? Raylib.GetFontDefault();
        Font bold = duelTheme.DetailTextFont(bold: true) ?? normal;
        var lines = NativeDetailPanel.Wrap(CardName(card), stats, CardDescription(card),
            text => (int)MathF.Ceiling(TextWidth(bold, text, size, 0)), area.Width);
        int visible = area.Height / advance;
        scroll = NativeDetailPanel.ClampScroll(scroll, lines.Count, visible);
        BeginLogicalScissor(area.X, area.Y, area.Width, area.Height);
        for (int i = 0; i < visible && scroll + i < lines.Count; i++)
        {
            var line = lines[scroll + i];
            var (r, g, b) = NativeDetailPanel.DecodeColorRef(line.Kind switch
            {
                NativeDetailPanel.LineKind.Name => NativeDetailPanel.NameColorRef,
                NativeDetailPanel.LineKind.Stats => NativeDetailPanel.StatsColorRef,
                _ => NativeDetailPanel.DescriptionColorRef,
            });
            DrawTextAt(line.Kind == NativeDetailPanel.LineKind.Name ? bold : normal, line.Value,
                new(area.X, area.Y + i * advance), size, 0, new Color((int)r, (int)g, (int)b, 255));
        }
        Raylib.EndScissorMode();
        return lines.Count <= visible ? null : ((float)visible / lines.Count, (float)scroll / (lines.Count - visible));
    }
}
