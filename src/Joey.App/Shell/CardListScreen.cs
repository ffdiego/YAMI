using Joey.Core;
using Joey.LookAndFeel;
using Raylib_cs;

// U5: the Card List, on the original's own resources (j/list), with a name search the original does not have.
static partial class Game
{
    static readonly TextFieldModel cardSearch = new(50);
    static readonly CardBounds cardListText = new(14, 398, 180, 190);
    static List<Card>? cardListMatches;
    static bool cardListMatchesJoey;

    static void DrawCards()
    {
        Raylib.DrawTexture(graphics.Texture(@"j\list\list_bg.bmp"), 0, 0, Color.White);
        Raylib.DrawTexture(graphics.Texture(@"j\list\e_cardlistmoji2.bmp"), 205, 0, Color.White);
        bool back = Raylib.CheckCollisionPointRec(mouse, new Rectangle(692, 0, 108, 93));
        Raylib.DrawTexture(graphics.Texture(back ? @"j\list\e_back2.bmp" : @"j\list\e_back1.bmp"), 692, 0, Color.White);
        if (back && Raylib.IsMouseButtonPressed(MouseButton.Left) || Raylib.IsMouseButtonPressed(MouseButton.Right)) ReturnToMenu();

        var resources = graphics.CardList;
        void Restart() { page = selected = detailScroll = 0; cardListMatches = null; }
        if (TextField(cardSearch, new(225, 83, 455, 26), "Search by name")) Restart();
        if (SpriteButton(joeyOnly ? CardListResources.All : CardListResources.AllSelected, resources.AllPosition, joeyOnly))
        { joeyOnly = false; Restart(); }
        if (SpriteButton(joeyOnly ? CardListResources.JoeySelected : CardListResources.Joey, resources.JoeyPosition, !joeyOnly))
        { joeyOnly = true; Restart(); }
        if (cardListMatches is null || cardListMatchesJoey != joeyOnly)
        {
            cardListMatches = CardSearch.ByName(joeyOnly ? joeyCards : orderedCards, cardSearch.Text);
            cardListMatchesJoey = joeyOnly;
        }
        var found = cardListMatches;

        int lastPage = CardGrid.LastPage(found.Count);
        page = Math.Clamp(page, 0, lastPage);
        int wheel = Math.Sign(Raylib.GetMouseWheelMove());
        int turn = PageArrow(CardListResources.Left, resources.Previous, page > 0) ? -1 : 0;
        if (PageArrow(CardListResources.Right, resources.Next, page < lastPage)) turn = 1;
        if (KeyTyped(KeyboardKey.PageUp)) turn = -1;
        if (KeyTyped(KeyboardKey.PageDown)) turn = 1;
        if (mouse.X >= 210 && wheel != 0) turn = -wheel;
        if (turn != 0 && Math.Clamp(page + turn, 0, lastPage) is var next && next != page)
        {
            page = next;
            selected = page * CardGrid.PageSize;
            detailScroll = 0;
        }
        SpriteNumber(found.Count == 0 ? 0 : page + 1, resources.CurrentPage);
        SpriteNumber(found.Count == 0 ? 0 : lastPage + 1, resources.TotalPages);
        // The original counts the unlocked cards here; nothing is locked in this one, so it is matches / all.
        DrawCardCount(found.Count, (joeyOnly ? joeyCards : orderedCards).Count, resources.CountPosition);
        if (found.Count == 0) { UiText("No card has that name.", 232, 122, Color.Black); return; }

        int first = page * CardGrid.PageSize, hover = resources.Grid.Hit(mouse.X, mouse.Y);
        if (hover >= 0 && first + hover < found.Count && selected != first + hover) { selected = first + hover; detailScroll = 0; }
        selected = Math.Clamp(selected, 0, found.Count - 1);
        for (int slot = 0; slot < CardGrid.PageSize && first + slot < found.Count; slot++)
        {
            var (x, y) = resources.Grid.Cell(slot);
            DrawLoadingArtwork(found[first + slot], x, y, CardGrid.CardWidth, CardGrid.CardHeight);
            if (first + slot == selected) Raylib.DrawTexture(graphics.Texture(CardListResources.Frame), x - 4, y - 4, Color.White);
        }
        // Once this page is ready, the next one starts loading.
        if (ActiveCardFaces is { Pending: 0 } faces)
            foreach (var card in found.Skip(first + CardGrid.PageSize).Take(CardGrid.PageSize)) faces.Request(card);

        DrawLoadingArtwork(found[selected], 6, 87, 200, 290);
        if (mouse.X < 210) detailScroll -= wheel * 3;
        DrawCardListText(found[selected]);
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

    /// <summary>Name, type, ATK/DEF and text with the duel panel's fonts and colours (NativeDetailPanel).</summary>
    static void DrawCardListText(Card card)
    {
        const int size = NativeDetailPanel.EnglishTextSize, advance = NativeDetailPanel.EnglishLineAdvance;
        Font normal = duelTheme.DetailTextFont(bold: false) ?? Raylib.GetFontDefault();
        Font bold = duelTheme.DetailTextFont(bold: true) ?? normal;
        string? stats = card.IsMonster
            ? $"{NativeDetailPanel.TypeLine(card.ClassCode)}\nLevel {card.Level}\n{NativeDetailPanel.StatsText(card.Attack, card.Defense)}" : null;
        var lines = NativeDetailPanel.Wrap(card.Name, stats, card.Description,
            text => (int)MathF.Ceiling(Raylib.MeasureTextEx(bold, text, size, 0).X), cardListText.Width);
        int visible = cardListText.Height / advance;
        detailScroll = NativeDetailPanel.ClampScroll(detailScroll, lines.Count, visible);
        BeginLogicalScissor(cardListText.X, cardListText.Y, cardListText.Width, cardListText.Height);
        for (int i = 0; i < visible && detailScroll + i < lines.Count; i++)
        {
            var line = lines[detailScroll + i];
            var (r, g, b) = NativeDetailPanel.DecodeColorRef(line.Kind switch
            {
                NativeDetailPanel.LineKind.Name => NativeDetailPanel.NameColorRef,
                NativeDetailPanel.LineKind.Stats => NativeDetailPanel.StatsColorRef,
                _ => NativeDetailPanel.DescriptionColorRef,
            });
            Raylib.DrawTextEx(line.Kind == NativeDetailPanel.LineKind.Name ? bold : normal, line.Value,
                new(cardListText.X, cardListText.Y + i * advance), size, 0, new Color((int)r, (int)g, (int)b, 255));
        }
        Raylib.EndScissorMode();
        if (lines.Count <= visible) return;
        // Where the visible part is in the whole text; the wheel moves it.
        int track = cardListText.Height, thumb = Math.Max(12, track * visible / lines.Count);
        int offset = (track - thumb) * detailScroll / (lines.Count - visible);
        Raylib.DrawRectangle(cardListText.X + cardListText.Width + 3, cardListText.Y, 3, track, new Color(0, 0, 0, 50));
        Raylib.DrawRectangle(cardListText.X + cardListText.Width + 3, cardListText.Y + offset, 3, thumb, new Color(90, 50, 20, 220));
    }
}
