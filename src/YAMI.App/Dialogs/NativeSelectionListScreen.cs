using YAMI.Core;
using YAMI.LookAndFeel;
using Raylib_cs;
using System.Numerics;

static partial class Game
{
    static bool useLegacySelection;

    // A partial renderer of the stable branch of 0043B280, integrated
    // into live Core selections. The existing controls still submit the
    // same requests; no synthetic card effects or second rules queue.
    sealed class SelectionListView(NativeSelectionManifest manifest, int count, int mode, NativeListScrollBar? scroll)
    {
        public int Mode { get; } = mode;
        /// <summary>V48: the native scroll bar, when the list holds more than five cards.</summary>
        public NativeListScrollBar? Scroll { get; } = scroll;
        public PresentationTickClock ScrollClock { get; } = new();
        public bool ScrollPressPending { get; set; }
        public NativeSelectionManifest Manifest { get; } = manifest;
        public NativeSelectionWindow Window { get; } = new(count);
        public NativeSelectionBackground Background => Manifest.Background(Window.TotalCards);
        public Vector2? LastPointer { get; set; }
        public bool PointerOnCard { get; set; }
        /// <summary>The focused card the detail panel last showed.</summary>
        public int ShownFocus { get; set; } = -1;
        /// <summary>Whose each card is, and the icons over it.</summary>
        public IReadOnlyList<(bool Own, NativeListCardNote Note)> Marks { get; init; } = [];
        /// <summary>0040CAF0: a card of the opponent kept face-down outside the game is listed, but only its back is seen.</summary>
        public bool ShowsBack(int index) => index >= 0 && index < Marks.Count && Marks[index] is { Own: false, Note: var note } && note.HasFlag(NativeListCardNote.HeldByLightforceSword);
        /// <summary>V47: the list is a native window too (0043AD50 → 0043E140).</summary>
        public NativeWindowDrag Drag { get; } = new();

        public void EnterStableBranch()
        {
            // Skip, rather than approximate, the unresolved transition.
            // The clock and origin will be wired once evidenced.
            Window.AdvanceOpening(8);
        }
    }

    static SelectionListView? CreateSelectionList(int mode, int owner, IReadOnlyList<Card> candidates)
    {
        if (useLegacySelection) return null;
        var manifest = graphics.SelectionManifest(mode, owner, ViewPlayer);
        if (manifest is null) return null;
        if (candidates.Any(card => graphics.Artwork.MiniFor(card) is null))
        {
            Console.Error.WriteLine("[selection] legacy fallback: missing original miniature");
            return null;
        }
        NativeListScrollBar? scroll = null;
        if (candidates.Count > NativeSelectionWindow.VisibleSlots)
        {
            try
            {
                scroll = NativeListScrollBar.Parse(graphics.ReadText(manifest.ScrollManifest), @"j\duel\list\", hangs: mode == 1);
                scroll.SetRange(candidates.Count);
            }
            catch (Exception ex) when (ex is InvalidDataException or IOException or KeyNotFoundException)
            {
                Console.Error.WriteLine("[selection] no scroll bar: " + ex.Message);
            }
        }
        var view = new SelectionListView(manifest, candidates.Count, mode, scroll) { Marks = [.. candidates.Select(card => ListedCardMark(card, owner))] };
        view.EnterStableBranch();
        return view;
    }

    static (bool Own, NativeListCardNote Note) ListedCardMark(Card card, int owner)
    {
        bool In(IEnumerable<Card> zone) => zone.Any(held => ReferenceEquals(held, card));
        for (int side = 0; side < 2; side++)
        {
            if (In(duel.SetAside(side))) return (side == ViewPlayer, NativeListCardNote.Banished | NativeListCardNote.HeldByLightforceSword);
            var note = In(duel.Graveyard(side)) ? NativeListCardNote.Graveyard : In(duel.Banished(side)) ? NativeListCardNote.Banished :
                In(duel.FusionDeck(side)) ? NativeListCardNote.FusionDeck : In(duel.HandFor(side)) ? NativeListCardNote.Hand :
                In(duel.DeckSnapshot(side)) ? NativeListCardNote.Deck : NativeListCardNote.None;
            if (note == NativeListCardNote.None) continue;
            if (card.IsMonster && note is NativeListCardNote.Graveyard or NativeListCardNote.Banished)
            {
                if (note == NativeListCardNote.Graveyard && duel.SentAsFusionMaterial(card)) note |= NativeListCardNote.FusionMaterial;
                if (note == NativeListCardNote.Banished && duel.BanishedByFusionGate(card)) note |= NativeListCardNote.FusionGate;
                if (note.HasFlag(NativeListCardNote.Banished) && duel.IsHeld(card)) note |= NativeListCardNote.HeldByDimensionhole;
                if (duel.AwaitsProperSummon(card)) note |= NativeListCardNote.CannotBeRevived;
            }
            return (side == ViewPlayer, note);
        }
        return (owner == ViewPlayer, NativeListCardNote.None);
    }

    static void DrawListCardMarks(SelectionListView view, Card card, int index, CardPoint slot)
    {
        if (index >= 0 && index < view.Marks.Count)
        {
            var (own, note) = view.Marks[index];
            var band = graphics.CornerKeyedBitmapTexture(own ? NativeListCardMarks.OwnBand : NativeListCardMarks.OpponentBand);
            var at = NativeListCardMarks.BandCenter(slot);
            Raylib.DrawTexture(band, at.X - band.Width / 2, at.Y - band.Height / 2, Color.White);
            foreach (var (sprite, x, y) in NativeListCardMarks.IconsOf(note, slot)) Raylib.DrawTexture(graphics.CornerKeyedBitmapTexture(sprite), x, y, Color.White);
        }
        if (!card.IsMonster || view.ShowsBack(index)) return;
        var font = graphics.CornerKeyedBitmapTexture(NativePileCount.FontResource);
        int width = font.Width / NativePileCount.Columns;
        foreach (var (glyph, x, y) in NativeListCardMarks.Numbers(card.Attack, card.Defense, slot, width))
            Raylib.DrawTextureRec(font, new(glyph * width, 0, width, font.Height), new(x, y), Color.White);
    }

    /// <summary>00480690: the number of the pick, centred on its card.</summary>
    static void DrawListPickNumber(int pick, CardPoint slot)
    {
        var font = graphics.CornerKeyedBitmapTexture(NativeListCardMarks.PickFont);
        int width = font.Width / NativeListCardMarks.PickColumns;
        string digits = pick.ToString(System.Globalization.CultureInfo.InvariantCulture);
        for (int i = 0; i < digits.Length; i++)
            Raylib.DrawTextureRec(font, new((digits[i] - '0') * width, 0, width, font.Height), new(slot.X - digits.Length * width / 2 + i * width, slot.Y - font.Height / 2), Color.White);
    }

    /// <summary>A list window is under the pointer: the cards of the table behind it are not inspected.</summary>
    static bool listUnderPointer;
    static Card? listCardPointed;

    static void ShowListedCardDetail(Card? card)
    {
        if (ReferenceEquals(detailCard, card) && detailShowsBack == card is null) return;
        detailCard = card;
        detailShowsBack = card is null;
        duelDescriptionScroll = 0;
        activatedDetail = false;
    }

    static void DrawNativeSelectionBackground(SelectionListView view, Func<int, Card> candidateAt)
    {
        listWindowFrames = 2;
        var texture = graphics.Texture(view.Background.Resource);
        var bounds = NativeSelectionManifest.BackgroundBounds(texture.Width, texture.Height);
        bool dragging = ContinueWindowDrag(view.Drag, true, texture.Width, texture.Height);
        bool onCard = false;
        if (view.Window.VisibleCount > 0 && !ConsoleCapturesInput)
        {
            int slot = Math.Max(0, view.Window.SelectedSlot);
            var art = graphics.Texture(graphics.Artwork.MiniFor(candidateAt(view.Window.CardIndexAtSlot(slot)))!);
            var first = NativeSelectionManifest.SlotBounds(slot, texture.Height, view.Background.SlotYOffset, art.Width, art.Height);
            PointAtFirst(view, first.X + first.Width / 2, first.Y + first.Height / 2, view.Drag);
        }
        using (var space = new WindowSpace(view.Drag, draw: true))
        {
            Raylib.DrawTexture(texture, bounds.X, bounds.Y, Color.White);
            if (!dragging) onCard = FocusSelectionUnderPointer(view, candidateAt, texture.Height);
            listUnderPointer = Hit(ToRectangle(bounds));
            listCardPointed = onCard && view.Window.SelectedCardIndex is >= 0 and var pointed && pointed < view.Window.TotalCards && !view.ShowsBack(pointed) ? candidateAt(pointed) : null;
            if (view.Window.SelectedCardIndex is >= 0 and var focus && focus < view.Window.TotalCards && (onCard || focus != view.ShownFocus))
            {
                view.ShownFocus = focus;
                ShowListedCardDetail(view.ShowsBack(focus) ? null : candidateAt(focus));
            }
            // 0043B487: the scroll bar is drawn over the background, under the cards.
            if (view.Scroll is { } scroll && AdvanceAndDrawListScroll(view, scroll, bounds, dragging)) onCard = true;
        }
        if (!dragging) BeginWindowDrag(view.Drag, true, texture.Width, texture.Height, onCard);
    }

    /// <summary>Keyboard and pointer focus, in window space. True when the pointer is on a card.</summary>
    static bool FocusSelectionUnderPointer(SelectionListView view, Func<int, Card> candidateAt, int backgroundHeight)
    {
        bool onCard = false;
        for (int slot = 0; slot < view.Window.VisibleCount; slot++)
        {
            var art = graphics.Texture(graphics.Artwork.MiniFor(candidateAt(view.Window.CardIndexAtSlot(slot)))!);
            if (Hit(ToRectangle(NativeSelectionManifest.SlotBounds(slot, backgroundHeight,
                    view.Background.SlotYOffset, art.Width, art.Height)))) onCard = true;
        }
        view.PointerOnCard = onCard;
        bool next = ArrowPressed(PointerDirection.Right);
        if (next || ArrowPressed(PointerDirection.Left))
        {
            if (next) view.Window.MoveNext(); else view.Window.MovePrevious();
            // 0043ABF0: the pointer goes along.
            int slot = view.Window.SelectedSlot;
            if (slot >= 0)
            {
                var art = graphics.Texture(graphics.Artwork.MiniFor(candidateAt(view.Window.CardIndexAtSlot(slot)))!);
                var bounds = NativeSelectionManifest.SlotBounds(slot, backgroundHeight, view.Background.SlotYOffset, art.Width, art.Height);
                GlidePointer(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2, view.Drag);
            }
        }
        else if (view.LastPointer != mouse && !pointerGlide.Active)
        {
            // Client mouse adapter, not a claim about native input.
            // Focus before drawing all cards, so there is only one frame.
            for (int slot = 0; slot < view.Window.VisibleCount; slot++)
            {
                int index = view.Window.CardIndexAtSlot(slot);
                var card = candidateAt(index);
                var art = graphics.Texture(graphics.Artwork.MiniFor(card)!);
                var cardBounds = NativeSelectionManifest.SlotBounds(slot, backgroundHeight,
                    view.Background.SlotYOffset, art.Width, art.Height);
                if (Hit(ToRectangle(cardBounds)))
                {
                    view.Window.FocusVisibleSlot(slot);
                    break;
                }
            }
        }
        view.LastPointer = mouse;
        return onCard;
    }

    /// <param name="pick">Which pick of a list of several this card is, from 1; 0 is none.</param>
    static bool DrawNativeSelectionCard(SelectionListView view, Card card, int slot,
        int pick, bool selectable = true)
    {
        var bg = graphics.Texture(view.Background.Resource);
        var texture = graphics.Texture(graphics.Artwork.MiniFor(card)!);
        var bounds = NativeSelectionManifest.SlotBounds(slot, bg.Height,
            view.Background.SlotYOffset, texture.Width, texture.Height);
        var rect = ToRectangle(bounds);
        using var space = new WindowSpace(view.Drag, draw: true);
        var middle = DuelCardLayout.FrameCenter(bounds);
        int index = view.Window.CardIndexAtSlot(slot);
        DrawListCardMarks(view, card, index, middle);
        if (view.ShowsBack(index)) DrawCardBack(bounds.X, bounds.Y, bounds.Width, bounds.Height);
        else if (!TryDrawCardFace(card, bounds.X, bounds.Y, bounds.Width, bounds.Height, 0, Color.White))
            Raylib.DrawTexture(texture, bounds.X, bounds.Y, Color.White);
        bool focused = view.Window.SelectedSlot == slot;
        Focusable(new(rect.X + view.Drag.OffsetX, rect.Y + view.Drag.OffsetY, rect.Width, rect.Height));
        // Reuse the already integrated original mini focus sprite. The disabled marker is ours.
        if (focused)
            DrawFieldSelectionFrame(new CardRenderGeometry(bounds, 0, false, null), true);
        if (pick > 0) DrawListPickNumber(pick, middle);
        else if (!selectable) Raylib.DrawRectangleLinesEx(rect, 1, Color.Gray);
        if (!selectable) return false;
        if (Hit(rect) && PointerPressed(MouseButton.Left))
        {
            view.Window.FocusVisibleSlot(slot);
            return true;
        }
        return focused && ConfirmPressed && !view.PointerOnCard;
    }

    /// <summary>004869A0 Updates and 0043BDE0, in window space. True when the bar took the press.</summary>
    static bool AdvanceAndDrawListScroll(SelectionListView view, NativeListScrollBar scroll, CardBounds background,
        bool dragging)
    {
        var (x0, y0) = NativeListScrollBar.Origin(scroll, background.X + background.Width / 2, background.Y,
            view.Manifest.ScrollAuxiliary);
        int along = (int)MathF.Floor(mouse.X) - x0, across = (int)MathF.Floor(mouse.Y) - y0;
        bool held = !dragging && !ConsoleCapturesInput && ButtonDown(MouseButton.Left);
        bool pressed = !dragging && PointerPressed(MouseButton.Left);
        scroll.SetPosition(view.Window.ScrollOffset);
        // A press waits for the next native Update instead of being lost between ticks.
        view.ScrollPressPending |= pressed;
        if (!ConsoleCapturesInput) scroll.TurnWheel(Raylib.GetMouseWheelMove());
        int updates = presentation.Style.PlayAnimations
            ? view.ScrollClock.Advance(TimeSpan.FromSeconds(Raylib.GetFrameTime()), presentation.Style) : 1;
        bool taken = view.ScrollPressPending && scroll.Region(along, across) != 0;
        for (int i = 0; i < updates; i++)
        {
            scroll.UpdateWheel();
            scroll.Update(along, across, held, view.ScrollPressPending);
            view.ScrollPressPending = false;
        }
        view.Window.ScrollTo(scroll.Position);

        var bar = scroll.Sprites[0];
        if (!NativeListScrollBar.IsBlank(bar.Resource))
        {
            var texture = graphics.CornerKeyedBitmapTexture(bar.Resource);
            Raylib.DrawTexture(texture, background.X + background.Width / 2 - texture.Width / 2, y0, Color.White);
        }
        if (scroll.Hangs)
        {
            var (x, y, angle) = scroll.HangingBox(effectCosine);
            var plate = graphics.Texture(scroll.Sprites[1].Resource);
            Raylib.DrawTexturePro(plate, new Rectangle(0, 0, plate.Width, plate.Height), new Rectangle(x0 + x, y0 + y, plate.Width, plate.Height),
                new Vector2(plate.Width / 2f, plate.Height / 2f), angle * (360f / 512), Color.White);
        }
        else DrawScrollSprite(scroll.Sprites[1], x0 + scroll.Button + scroll.BoxPosition(), y0);
        DrawScrollSprite(scroll.Sprites[scroll.ArrowSprite(-1)], x0, y0);
        DrawScrollSprite(scroll.Sprites[scroll.ArrowSprite(1)], x0 + scroll.Button + scroll.Bar, y0);
        return taken || scroll.Region(along, across) != 0;
    }

    static void DrawScrollSprite(NativeScrollSprite sprite, int x, int y)
    {
        if (NativeListScrollBar.IsBlank(sprite.Resource)) return;
        var texture = sprite.Resource.EndsWith(".bmp", StringComparison.OrdinalIgnoreCase)
            ? graphics.CornerKeyedBitmapTexture(sprite.Resource) : graphics.Texture(sprite.Resource);
        Raylib.DrawTexture(texture, x - sprite.OffsetX, y - sprite.OffsetY, Color.White);
    }
}
