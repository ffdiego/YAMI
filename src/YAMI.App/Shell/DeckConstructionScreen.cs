using System.Numerics;
using YAMI.Core;
using YAMI.LookAndFeel;
using Raylib_cs;

// U4: Deck Construction, on the original's own art (j/deck_c). Positions measured on the original under Proton
// (RE/docs/research/deck-construction-screen-2026-12-21.md). Unlike it, the trunk holds every card, has a name search,
// and decks are text files named after the deck.
static partial class Game
{
    const string DeckArt = @"j\deck_c\";
    // The original opens the trunk like a drawer over the Deck. On a wide window it fits beside the Deck, so it stays open,
    // and shows two columns when there is room (U3).
    const int TrunkClosedX = 683, TrunkArtWidth = 192, TrunkTwoColumns = 330, TrunkRowTop = 44, TrunkRowPitch = 55, TrunkRows = 10;
    const int DeckLeft = 263, DeckCardWidth = 50, DeckCardHeight = 72;
    static readonly int[] mainRowTops = [24, 119, 214, 309];
    const int SideTop = 413, FusionTop = 514;

    enum TrunkSort { Name, Type, Attack, Attribute, Defense, Level }

    static readonly DeckEditor ownDeckEditor = new();
    /// <summary>The Deck on the screen: the player's own, or the Match's copy in the CARD SWAP.</summary>
    static DeckEditor deckEditor => CardSwapOpen ? swapEditor : ownDeckEditor;
    static readonly TextFieldModel trunkSearch = new(50);
    static readonly TextFieldModel deckNameField = new(DeckLibrary.MaximumNameLength);
    static bool trunkOpen = true, trunkSortOpen;
    static DeckCardKind? trunkKind;
    static TrunkSort trunkSort = TrunkSort.Name;
    static List<Card>? trunkCards;
    static int trunkScroll, deckTextScroll;
    static bool trunkBarHeld;
    static Card? deckDetail;
    static readonly CardPreviewSpin<Card> deckPreview = new();

    sealed record DeckGrip(Card Card, DeckZone? From, Vector2 At);
    static DeckGrip? deckGrip;
    static bool deckDragging;
    static (Card Card, DeckZone? From, double At)? deckLastClick;

    static string deckNotice = "";
    static double deckNoticeUntil;

    static int TrunkRightX => ListWidth - 33;
    static int TrunkOpenX => Math.Min(TrunkClosedX, TrunkRightX - TrunkArtWidth);
    static bool TrunkBeside => TrunkOpenX == TrunkClosedX;
    static bool TrunkShown => trunkOpen || TrunkBeside;
    static int TrunkX => CardSwapOpen ? TrunkClosedX : TrunkShown ? TrunkOpenX : TrunkClosedX;

    static void OpenDeckConstruction()
    {
        screen = "deck";
        (deckDialog, deckGrip, deckDragging, trunkSortOpen) = (null, null, false, false);
        deckPreview.Jump(deckDetail = null);
        if (duelDeckChooser is not { } chooser || deckEditor.Changed) return;
        if (playerOptions.Deck is { } id && chooser.Library.List().FirstOrDefault(deck => deck.Id == id) is { } saved) OpenSavedDeck(saved);
    }

    static bool OpenSavedDeck(SavedDeck saved)
    {
        try { deckEditor.Open(saved.Name, duelDeckChooser!.Library.Load(saved.Id), cards); }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        { DeckNotice($"{saved.Name}: {ex.Message}"); return false; }
        if (playerOptions.Deck != saved.Id) ChangePlayerOptions(playerOptions with { Deck = saved.Id });
        if (deckEditor.Problems() is { Count: > 0 } problems) DeckNotice("It cannot be played yet. " + problems[0]);
        return true;
    }

    static void LeaveDeckConstruction()
    {
        if (deckDialog is not null) { deckDialog = null; return; }
        if (trunkSortOpen) { trunkSortOpen = false; return; }
        if (!deckEditor.Changed) { ReturnToMenu(); return; }
        deckDialog = new(DeckDialogKind.Ask)
        {
            Text = deckEditor.Name.Length > 0 ? $"Save the changes to {deckEditor.Name}?" : "Save this deck?",
            Yes = () => OpenDeckFiles(DeckDialogKind.Export),
            No = () => { deckEditor.Clear(); ReturnToMenu(); },
        };
    }

    static void DeckNotice(string text) => (deckNotice, deckNoticeUntil) = (text, Raylib.GetTime() + 4);

    static void DrawDeckConstruction()
    {
        bool input = deckDialog is null && !trunkSortOpen && !ConsoleCapturesInput;
        if (TallCard is null) DrawKeyed("kabegami\\kabegami_l_e.bmp", 0, 0);
        else DrawTallDeckPanel();
        using var beside = new CanvasShift(ListShift);
        Raylib.DrawTexture(graphics.Texture(DeckArt + "kabegami\\kabegami_c.bmp"), 217, 0, Color.White);
        Card? hovered = DrawDeckZones(input);
        hovered = DrawTrunk(input) ?? hovered;
        if (hovered is not null && !deckDragging && !ReferenceEquals(hovered, deckDetail)) (deckDetail, deckTextScroll) = (hovered, 0);
        DrawDeckCounters();
        using (new CanvasShift(-ListShift)) DrawDeckDetail(input);
        int sign = DeckSignLeft - ListShift; // the lists' coordinates are moved by ListShift
        if (DeckButton("export", sign + 10, 59, input)) OpenDeckFiles(DeckDialogKind.Export);
        if (DeckButton("import", sign + 112, 59, input)) OpenDeckFiles(DeckDialogKind.Import);
        // The tall card covers the BACK of the original; the right button and Esc leave.
        if (TallCard is null && DeckButton("back", 61, 548, input)) LeaveDeckConstruction();
        UpdateDeckDrag(input);
        DrawDeckNotice();
        if (trunkSortOpen) DrawTrunkSortMenu();
        else if (deckDialog is not null) DrawDeckDialog(deckDialog);
        else if (input && ButtonPressed(MouseButton.Right)) LeaveDeckConstruction();
    }

    static void DrawKeyed(string name, int x, int y) => Raylib.DrawTexture(graphics.CornerKeyedBitmapTexture(DeckArt + name), x, y, Color.White);

    /// <summary>One frame of a horizontal strip.</summary>
    static void DrawStrip(string name, int frames, int frame, float x, float y)
    {
        var strip = graphics.CornerKeyedBitmapTexture(DeckArt + name);
        float width = strip.Width / (float)frames;
        Raylib.DrawTextureRec(strip, new Rectangle(frame * width, 0, width, strip.Height), new(x, y), Color.White);
    }

    static bool DeckButton(string name, int x, int y, bool input)
    {
        // The background has the button unlit.
        var lit = graphics.CornerKeyedBitmapTexture($"{DeckArt}kabegami\\{name}_1_e.bmp");
        if (input) Focusable(new(x, y, lit.Width, lit.Height));
        if (!input || deckDragging || !Hit(new Rectangle(x, y, lit.Width, lit.Height))) return false;
        Raylib.DrawTexture(lit, x, y, Color.White);
        return PointerPressed(MouseButton.Left);
    }

    // ------------------------------------------------------------------ the three decks

    static IEnumerable<(DeckZone Zone, int Index, Rectangle Bounds)> DeckSlots()
    {
        int right = TrunkX - 8 - DeckCardWidth;
        // Eleven to a row as in the original, more when the Deck passes 44 cards.
        int perRow = Math.Max(11, (deckEditor.Main.Count + 3) / 4);
        float pitch = (right - DeckLeft) / (float)(perRow - 1);
        for (int i = 0; i < deckEditor.Main.Count; i++)
            yield return (DeckZone.Main, i, new(DeckLeft + i % perRow * pitch, mainRowTops[i / perRow], DeckCardWidth, DeckCardHeight));
        foreach (var (zone, top) in new[] { (DeckZone.Side, SideTop), (DeckZone.Fusion, FusionTop) })
        {
            int count = deckEditor[zone].Count;
            float step = Math.Min(35.4f, (right - DeckLeft) / (float)Math.Max(1, count - 1));
            for (int i = 0; i < count; i++) yield return (zone, i, new(DeckLeft + i * step, top, DeckCardWidth, DeckCardHeight));
        }
    }

    static Rectangle DeckZoneBounds(DeckZone zone) => zone switch
    {
        DeckZone.Main => new(253, 10, TrunkX - 253, 378),
        DeckZone.Side => new(253, 400, TrunkX - 253, 96),
        _ => new(253, 500, TrunkX - 253, 98),
    };

    static Card? DrawDeckZones(bool input)
    {
        (DeckZone Zone, int Index, Rectangle Bounds)? over = null;
        foreach (var slot in DeckSlots())
            if (input && !deckDragging && Hit(slot.Bounds)) over = slot; // the later card lies on top
        if (input)
        {
            var slots = DeckSlots().ToList();
            for (int i = 0; i < slots.Count; i++)
            {
                // Only the part of a card that the next one leaves in sight.
                var bounds = slots[i].Bounds;
                if (i + 1 < slots.Count && slots[i + 1].Bounds is var after && after.Y == bounds.Y && after.X < bounds.X + bounds.Width) bounds.Width = after.X - bounds.X;
                Focusable(bounds);
            }
        }
        bool lifted = false;
        foreach (var (zone, index, bounds) in DeckSlots())
        {
            var card = deckEditor[zone][index];
            if (deckDragging && !lifted && deckGrip is { } grip && grip.From == zone && grip.Card.Id == card.Id) { lifted = true; continue; }
            DrawLoadingArtwork(card, (int)bounds.X, (int)bounds.Y, DeckCardWidth, DeckCardHeight);
        }
        if (over is not { } hit) return null;
        var pointed = deckEditor[hit.Zone][hit.Index];
        DrawArtwork(pointed, (int)hit.Bounds.X, (int)hit.Bounds.Y, DeckCardWidth, DeckCardHeight);
        Raylib.DrawRectangleLinesEx(new(hit.Bounds.X - 1, hit.Bounds.Y - 1, DeckCardWidth + 2, DeckCardHeight + 2), 2, Color.White);
        if (PointerPressed(MouseButton.Left)) GripDeckCard(pointed, hit.Zone);
        return pointed;
    }

    static void DrawDeckCounters()
    {
        int Of(DeckCardKind kind) => deckEditor.Main.Count(card => DeckEditor.Kind(card) == kind);
        // The lamps from top to bottom: yellow, orange, green, pink and blue; then the three totals.
        (int Count, int Y, bool Wrong)[] counters =
        [
            (Of(DeckCardKind.Normal), 79, false), (Of(DeckCardKind.Effect), 126, false), (Of(DeckCardKind.Spell), 173, false),
            (Of(DeckCardKind.Trap), 220, false), (Of(DeckCardKind.Ritual), 267, false),
            (deckEditor.Main.Count, 353, deckEditor.Main.Count is < DeckRules.MinimumMain or > DeckRules.MaximumMain),
            (deckEditor.Side.Count, 459, deckEditor.Side.Count > DeckRules.MaximumSide),
            (deckEditor.Fusion.Count, 566, deckEditor.Fusion.Count > DeckRules.MaximumFusion),
        ];
        foreach (var (count, y, wrong) in counters)
            for (int digit = 0; digit < 2; digit++)
                DrawStrip(wrong ? "font\\font_big_red.bmp" : "font\\font_big.bmp", 10, digit == 0 ? count / 10 % 10 : count % 10, 226 + digit * 9, y);
    }

    static void DrawDeckDetail(bool input)
    {
        deckPreview.Show(deckDetail);
        deckPreview.Advance(presentation.Style.PlayAnimations ? Raylib.GetFrameTime() * presentation.Style.UpdatesPerSecond : 16);
        if (TallCard is { } tall)
        {
            DrawInspectedCard(tall, deckPreview.Shown, (float)deckPreview.Opacity(SmoothMotion), (float)deckPreview.Width(SmoothMotion));
            return;
        }
        DrawTurningCard(deckPreview.Shown, 8, 90, 200, 290, deckPreview.Width(SmoothMotion), deckPreview.Opacity(SmoothMotion));
        if (deckDetail is not { } card) return;
        var area = new CardBounds(13, 392, 174, card.IsMonster ? 126 : 142);
        if (input && mouse.X < 215) deckTextScroll -= Math.Sign(Raylib.GetMouseWheelMove()) * 2;
        var scrolled = DrawCardText(card, card.IsMonster ? NativeDetailPanel.TypeLine(card.ClassCode) : null, area, ref deckTextScroll);
        if (scrolled is { } bar) DrawKeyed("kabegami\\bar.bmp", 191, 407 + (int)(bar.Position * 78));
        if (!card.IsMonster) return;
        Raylib.DrawRectangle(13, 522, 174, 1, new Color(30, 30, 30, 255));
        DrawDetailMonsterRow(card, duelTheme.DetailTextFont(bold: true), NativeDetailPanel.EnglishTextSize, 13, 187, 525);
    }

    /// <summary>The bricks of kabegami_l behind the tall card. Its sign stays beside the Deck, where the pointer is.</summary>
    static void DrawTallDeckPanel()
    {
        var art = graphics.CornerKeyedBitmapTexture(DeckArt + "kabegami\\kabegami_l_e.bmp");
        const int top = 208, height = 106, from = 4, width = 200, edge = 205;
        int right = ListShift + edge;
        for (int y = 0; y < DuelLayout.Height; y += height)
        {
            int tall = Math.Min(height, DuelLayout.Height - y);
            for (int x = 0; x < right; x += width) Raylib.DrawTextureRec(art, new(from, top, Math.Min(width, right - x), tall), new(x, y), Color.White);
            Raylib.DrawTextureRec(art, new(edge, top, ListPanelWidth - edge, tall), new(right, y), Color.White);
        }
        // The sign alone, without the wall around it; its corners are round.
        foreach (var (x, y, wide, tall) in new[] { (9, 4, 197, 84), (7, 7, 201, 78) })
            Raylib.DrawTextureRec(art, new(x, y, wide, tall), new(DeckSignLeft + x, y), Color.White);
    }

    /// <summary>Where the picture with the sign (EXPORT and IMPORT) starts: over the middle of the tall card, or in its own place.</summary>
    static int DeckSignLeft => TallCard is { } card ? card.X + card.Width / 2 - 107 : 0;

    /// <summary>A card, or the back for null, squeezed on its vertical axis.</summary>
    static void DrawTurningCard(Card? card, int x, int y, int width, int height, double scale, double opacity)
    {
        if (scale >= 1)
        {
            if (card is null) DrawCardBack(x, y, width, height); else DrawLoadingArtwork(card, x, y, width, height);
            return;
        }
        int shown = (int)Math.Round(width * scale);
        if (shown <= 0) return;
        var tint = new Color(255, 255, 255, (int)Math.Round(255 * opacity));
        var area = new Rectangle(x + (width - shown) / 2f, y, shown, height);
        if (card is not null && ActiveCardFaces?.TryDraw(card, area, Vector2.Zero, 0, tint) == true) return;
        var texture = card is null ? duelTheme.CardBack
            : graphics.Texture(DuelArtworkPolicy.Require(card, graphics.Artwork.For(card), false));
        if (texture is Texture2D image)
            Raylib.DrawTexturePro(image, new Rectangle(0, 0, image.Width, image.Height), area, Vector2.Zero, 0, tint);
    }

    // ------------------------------------------------------------------ the trunk

    static readonly (DeckCardKind? Kind, string Art, int X, int Y)[] trunkKinds =
    [
        (null, "all", 7, 8), (DeckCardKind.Normal, "nor", 32, 8), (DeckCardKind.Effect, "eff", 57, 8), (DeckCardKind.Fusion, "fus", 82, 8),
        (DeckCardKind.Spell, "mag", 32, 20), (DeckCardKind.Trap, "tra", 57, 20), (DeckCardKind.Ritual, "rit", 82, 20),
    ];

    static List<Card> TrunkCards()
    {
        if (trunkCards is not null) return trunkCards;
        var found = CardSearch.ByName(playableCards, trunkSearch.Text, cardTexts.Translated).Where(card => trunkKind is null || DeckEditor.Kind(card) == trunkKind);
        // Within a tie, and for Spells and Traps in the monster orders, the Card List's own order stays.
        IOrderedEnumerable<Card> Monsters(Func<Card, int> key) => found.OrderBy(card => card.IsMonster ? 0 : 1).ThenBy(card => card.IsMonster ? key(card) : 0);
        return trunkCards = [.. trunkSort switch
        {
            TrunkSort.Type => Monsters(card => card.ClassCode),
            TrunkSort.Attack => Monsters(card => -card.Attack),
            TrunkSort.Defense => Monsters(card => -card.Defense),
            TrunkSort.Level => Monsters(card => -card.Level),
            TrunkSort.Attribute => Monsters(card => NativeDetailPanel.AttributeCode(card.ClassCode, card.Properties)),
            _ => found,
        }];
    }

    static void RefreshTrunk() => (trunkCards, trunkScroll) = (null, 0);

    static Card? DrawTrunk(bool input)
    {
        int x = TrunkX;
        DrawTrunkPanel(x);
        bool ready = input && !deckDragging;
        if (TrunkShown) DrawTrunkBar(x, ready);
        if (!TrunkBeside && ready) Focusable(new(x + 8, 8, 31, 24));
        if (!TrunkBeside && ready && Hit(new Rectangle(x + 8, 8, 31, 24)))
        {
            Raylib.DrawTexture(graphics.Texture(DeckArt + "kabegami\\yajirusi_2.bmp"), x + 8, 8, Color.White);
            if (PointerPressed(MouseButton.Left)) { trunkOpen = !trunkOpen; return null; }
        }

        // The first row of the open trunk is the search.
        int first = TrunkShown ? 1 : 0, rows = TrunkRows - first;
        var search = new Rectangle(x + 9, TrunkRowTop + 10, TrunkRightX - x - 12, 26);
        if (TrunkShown && ready && TextField(trunkSearch, search, "Search by name")) RefreshTrunk();
        else if (TrunkShown && !ready) DrawIdleField(trunkSearch.Text, search);
        var found = TrunkCards();
        int columns = TrunkRightX - x >= TrunkTwoColumns ? 2 : 1, pitch = (TrunkRightX - x - (columns - 1) * 4) / columns;
        int lines = (found.Count + columns - 1) / columns;
        if (ready && mouse.X >= x) trunkScroll -= Math.Sign(Raylib.GetMouseWheelMove()) * 3;
        if (ready && Raylib.IsKeyPressed(KeyboardKey.PageDown)) trunkScroll += rows;
        if (ready && Raylib.IsKeyPressed(KeyboardKey.PageUp)) trunkScroll -= rows;
        int last = Math.Max(0, lines - rows);
        DrawTrunkScroll(lines, rows, last, input);
        trunkScroll = Math.Clamp(trunkScroll, 0, last);

        Card? hovered = null;
        for (int cell = 0; cell < rows * columns && trunkScroll * columns + cell < found.Count; cell++)
        {
            var card = found[trunkScroll * columns + cell];
            int left = x + cell % columns * (pitch + 4), y = TrunkRowTop + (cell / columns + first) * TrunkRowPitch;
            var line = new Rectangle(left + 6, y - 2, pitch - 6, TrunkRowPitch - 2);
            if (input) Focusable(line, Scroll);
            bool over = ready && Hit(line);
            BeginLogicalScissor(left, 0, pitch, 600);
            DrawTrunkRow(card, left, y, pitch, over);
            Raylib.EndScissorMode();
            if (!over) continue;
            hovered = card;
            if (PointerPressed(MouseButton.Left)) GripDeckCard(card, null);
        }
        bool Scroll(PointerDirection arrow)
        {
            int before = trunkScroll;
            trunkScroll = Math.Clamp(before + (arrow == PointerDirection.Down ? 1 : -1), 0, last);
            return trunkScroll != before;
        }
        if (TrunkShown && found.Count == 0) UiText("No card found.", x + 14, TrunkRowTop + TrunkRowPitch + 14, Color.White);
        return hovered;
    }

    /// <summary>The trunk's art, repeated to the right when it is wider than the original's.</summary>
    static void DrawTrunkPanel(int x)
    {
        BeginLogicalScissor(x, 0, ListWidth - x, 600);
        DrawKeyed("kabegami\\kaban.bmp", x, 0);
        var art = graphics.CornerKeyedBitmapTexture(DeckArt + "kabegami\\kaban.bmp");
        const int from = 126, piece = 64;
        for (int at = x + from + piece; at < TrunkRightX; at += piece)
            Raylib.DrawTextureRec(art, new Rectangle(from, 0, Math.Min(piece, TrunkRightX - at), 600), new(at, 0), Color.White);
        // Beside the Deck there is nothing to open: hatched metal in place of the button.
        if (TrunkBeside) Raylib.DrawTextureRec(art, new Rectangle(46, 6, 36, 28), new(x + 7, 6), Color.White);
        Raylib.EndScissorMode();
    }

    static void DrawTrunkBar(int x, bool ready)
    {
        int left = x + 47;
        const int top = 2;
        DrawKeyed("kabegami\\filter_mini.bmp", left, top);
        foreach (var (kind, art, dx, dy) in trunkKinds)
        {
            var button = graphics.Texture($"{DeckArt}kabegami\\f_{art}_1.bmp");
            if (ready) Focusable(new(left + dx, top + dy, button.Width, button.Height));
            bool over = ready && Hit(new Rectangle(left + dx, top + dy, button.Width, button.Height));
            Raylib.DrawTexture(over || kind == trunkKind ? graphics.Texture($"{DeckArt}kabegami\\f_{art}_2.bmp") : button, left + dx, top + dy, Color.White);
            if (kind == trunkKind) Raylib.DrawRectangleLines(left + dx - 1, top + dy - 1, button.Width + 2, button.Height + 2, Color.White);
            if (over && PointerPressed(MouseButton.Left)) { trunkKind = kind; RefreshTrunk(); }
        }
        // icon_sort.bmp: name, ATK, DEF, Type, Attribute, Level, new; then the same, unlit.
        int icon = trunkSort switch
        { TrunkSort.Attack => 1, TrunkSort.Defense => 2, TrunkSort.Type => 3, TrunkSort.Attribute => 4, TrunkSort.Level => 5, _ => 0 };
        var sort = graphics.Texture(DeckArt + "icon\\icon_sort.bmp");
        Raylib.DrawTextureRec(sort, new Rectangle(icon * 22, 0, 22, 21), new(left + 113, top + 8), Color.White);
        if (ready) Focusable(new(left + 113, top + 8, 22, 21));
        if (ready && Hit(new Rectangle(left + 113, top + 8, 22, 21)) && PointerPressed(MouseButton.Left)) trunkSortOpen = true;
    }

    static void DrawTrunkRow(Card card, int x, int y, int width, bool over)
    {
        if (over) Raylib.DrawRectangle(x + 46, y, width - 46, 44, new Color(255, 255, 255, 40));
        int allowed = DeckRules.CopiesAllowed(card), left = deckEditor.CopiesLeft(card);
        // Darkened when every copy it may have is already in the Deck, as the original does with the copies owned.
        DrawArtwork(card, x + 10, y, 34, 48, tint: left > 0 ? Color.White : new Color(90, 90, 110, 255));
        if (allowed < YAMI.Cards.CardLimits.Default) DrawStrip("icon\\icon_seigen.bmp", 3, allowed, x + 3, y - 4);
        if (left < allowed)
        {
            // How many are in the Deck, over the foot of the picture.
            string copies = $"{allowed - left}/{allowed}";
            Raylib.DrawRectangle(x + 10, y + 34, 34, 14, new Color(16, 20, 40, 220));
            DrawTextAt(SmallFont, copies, new(x + 27 - MathF.Round(TextWidth(SmallFont, copies, SmallTextSize, 0) / 2), y + 35), SmallTextSize, 0, Color.White);
        }
        if (!TrunkShown)
        {
            if (!card.IsMonster) return;
            DrawTrunkNumber(card.Attack, 4, x + 72, y + 7);
            DrawTrunkNumber(card.Defense, 4, x + 72, y + 24);
            return;
        }
        DrawTextAt(SmallFont, FitSmallText(CardName(card), width - 54), new(x + 50, y + 5), SmallTextSize, 0, new Color(255, 224, 64, 255));
        int attribute = NativeDetailPanel.AttributeCode(card.ClassCode, card.Properties);
        if (!card.IsMonster)
        {
            DrawStrip("icon\\icon_zokusei.bmp", 10, attribute - 1, x + 50, y + 24);
            if (card.SpellSubtype is >= 1 and <= 6) DrawStrip("icon\\icon_mahouwana.bmp", 6, card.SpellSubtype - 1, x + 68, y + 24);
        }
        else
        {
            DrawTrunkNumber(card.Attack, 4, x + 74, y + 25);
            DrawKeyed("font\\font_k_sura.bmp", x + 74, y + 25);
            DrawTrunkNumber(card.Defense, 4, x + 104, y + 25);
            // The icons close up in the narrower rows of two columns.
            int close = width < TrunkArtWidth - 8 ? 1 : 0;
            if (attribute >= 1) DrawStrip("icon\\icon_zokusei.bmp", 10, attribute - 1, x + 112 - close * 4, y + 24);
            DrawStrip("icon\\icon_syuzoku.bmp", 20, card.ClassCode - 1, x + 129 - close * 5, y + 24);
            DrawKeyed("icon\\icon_star.bmp", x + 149 - close * 9, y + 24);
            if (card.Level is >= 1 and <= 12) DrawStrip("font\\font_k_star.bmp", 12, card.Level - 1, x + 169 - close * 12, y + 27);
        }
    }

    const int SmallTextSize = 13;

    static string FitSmallText(string text, float width)
    {
        if (TextWidth(SmallFont, text, SmallTextSize, 0) <= width) return text;
        while (text.Length > 1 && TextWidth(SmallFont, text + "...", SmallTextSize, 0) > width) text = text[..^1];
        return text.TrimEnd() + "...";
    }

    static Font SmallFont => duelTheme.SmallTextFont() ?? Raylib.GetFontDefault();

    static void DrawTrunkNumber(int value, int digits, int right, int y)
    {
        string text = value.ToString(System.Globalization.CultureInfo.InvariantCulture);
        for (int i = 0; i < text.Length; i++) DrawStrip("font\\font_k_kousyu.bmp", 11, text[i] - '0', right - (text.Length - i) * 6, y);
    }

    static void DrawTrunkScroll(int count, int rows, int last, bool input)
    {
        DrawKeyed("kabegami\\right.bmp", TrunkRightX, 0);
        const int track = 66, travel = 533 - 60 - 66;
        if (!ButtonDown(MouseButton.Left)) trunkBarHeld = false;
        if (input && !deckDragging && PointerPressed(MouseButton.Left) && mouse.X >= TrunkRightX + 6)
        {
            if (mouse.Y is >= 44 and < track) trunkScroll--;
            else if (mouse.Y is >= 533 and < 556) trunkScroll++;
            else if (mouse.Y is >= track and < 533) trunkBarHeld = true;
        }
        if (trunkBarHeld && last > 0) trunkScroll = (int)MathF.Round(Math.Clamp((mouse.Y - track - 30) / travel, 0, 1) * last);
        if (count > rows) DrawKeyed("kabegami\\kaban_bar.bmp", TrunkRightX + 8, track + travel * Math.Clamp(trunkScroll, 0, last) / Math.Max(1, last));
    }

    static void DrawTrunkSortMenu()
    {
        const int y = 222;
        int x = 193 + (ListWidth - 800) / 2;
        Raylib.DrawTexture(graphics.Texture(DeckArt + "filter_small_e\\w_filter_small.bmp"), x, y, Color.White);
        (TrunkSort Sort, string Art, int X, int Y)[] buttons =
        [
            (TrunkSort.Name, "name", 38, 21), (TrunkSort.Type, "type", 210, 21), (TrunkSort.Attack, "atk", 38, 60),
            (TrunkSort.Attribute, "attribute", 210, 60), (TrunkSort.Defense, "def", 38, 98), (TrunkSort.Level, "level", 210, 98),
        ];
        foreach (var (sort, art, dx, dy) in buttons)
        {
            var button = graphics.Texture($"{DeckArt}filter_small_e\\{art}_1.bmp");
            Focusable(new(x + dx, y + dy, button.Width, button.Height));
            bool over = Hit(new Rectangle(x + dx, y + dy, button.Width, button.Height));
            if (over || sort == trunkSort) Raylib.DrawTexture(graphics.Texture($"{DeckArt}filter_small_e\\{art}_2.bmp"), x + dx, y + dy, Color.White);
            if (!over || !PointerPressed(MouseButton.Left)) continue;
            PlayDuelSound(DuelSoundCue.Decide);
            (trunkSort, trunkSortOpen) = (sort, false);
            RefreshTrunk();
        }
        if (ButtonPressed(MouseButton.Right)) trunkSortOpen = false;
    }

    // ------------------------------------------------------------------ moving cards

    static void GripDeckCard(Card card, DeckZone? from)
    {
        double now = Raylib.GetTime();
        if (ConfirmPressed || deckLastClick is { } last && last.Card.Id == card.Id && last.From == from && now - last.At < 0.4)
        {
            // A double click, or one press of the key that confirms, puts the card in or takes it out, without dragging.
            deckLastClick = null;
            deckGrip = null;
            if (CardSwapOpen && from is { } place) MoveDeckCard(card, place, place == DeckZone.Side ? DeckEditor.HomeOf(card) : DeckZone.Side);
            else if (from is { } zone) TakeDeckCard(card, zone);
            else PutDeckCard(card, DeckEditor.HomeOf(card));
            return;
        }
        deckLastClick = (card, from, now);
        deckGrip = new(card, from, mouse);
    }

    static void PutDeckCard(Card card, DeckZone zone)
    {
        if (deckEditor.Add(card, zone, out string? refusal)) PlayDuelSound(DuelSoundCue.CardMove);
        else DeckNotice(refusal!);
    }

    static void TakeDeckCard(Card card, DeckZone zone)
    {
        if (deckEditor.Remove(card, zone)) PlayDuelSound(DuelSoundCue.CardMove);
    }

    static void MoveDeckCard(Card card, DeckZone from, DeckZone to)
    {
        if (deckEditor.Move(card, from, to, out string? refusal)) PlayDuelSound(DuelSoundCue.CardMove);
        else if (refusal is not null) DeckNotice(refusal);
    }

    static void UpdateDeckDrag(bool input)
    {
        if (deckGrip is not { } grip) { deckDragging = false; return; }
        if (!input) { (deckGrip, deckDragging) = (null, false); return; }
        if (!deckDragging && Vector2.Distance(grip.At, mouse) > 5) deckDragging = true;
        if (deckDragging)
        {
            int x = (int)mouse.X - DeckCardWidth / 2, y = (int)mouse.Y - DeckCardHeight / 2;
            DrawArtwork(grip.Card, x, y, DeckCardWidth, DeckCardHeight);
            Raylib.DrawRectangleLinesEx(new(x - 3, y - 3, DeckCardWidth + 6, DeckCardHeight + 6), 3, new Color(0, 220, 40, 255));
        }
        if (ButtonDown(MouseButton.Left)) return;
        bool dropped = deckDragging;
        (deckGrip, deckDragging) = (null, false);
        if (!dropped) return;
        if (mouse.X >= TrunkX)
        {
            if (grip.From is { } source && !CardSwapOpen) TakeDeckCard(grip.Card, source);
            return;
        }
        foreach (var zone in new[] { DeckZone.Main, DeckZone.Side, DeckZone.Fusion })
        {
            if (!Hit(DeckZoneBounds(zone))) continue;
            // Dropped on the wrong one of the two decks, the card goes to the one it belongs to.
            var target = zone == DeckZone.Side ? zone : DeckEditor.HomeOf(grip.Card);
            if (grip.From is not { } from) PutDeckCard(grip.Card, target);
            else MoveDeckCard(grip.Card, from, target);
            return;
        }
    }

    static void DrawDeckNotice()
    {
        // The deck's name, over the rim of the board.
        string name = deckEditor.Name.Length > 0 ? deckEditor.Name : "New deck";
        if (deckEditor.Changed) name += " *";
        Raylib.DrawRectangle(DeckLeft - 5, 6, (int)TextWidth(SmallFont, name, SmallTextSize, 0) + 10, 16, new Color(16, 28, 48, 230));
        DrawTextAt(SmallFont, name, new(DeckLeft, 7), SmallTextSize, 0, Color.White);
        if (Raylib.GetTime() > deckNoticeUntil) return;
        UiMessage(deckNotice, 414, 276);
    }
}
