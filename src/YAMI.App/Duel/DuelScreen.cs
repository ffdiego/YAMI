using YAMI.LookAndFeel;
using YAMI.Core;
using Raylib_cs;
using System.Numerics;

static partial class Game
{
    // Native field centers and hand spacing; balloon rendering and update frequency are demo policy.
    static readonly HandLift<Card> nearHandLift = new(), farHandLift = new();
    static int hoverHand { get => nearHandLift.Hovered; set => nearHandLift.Hovered = value; }
    static int hoverCpuHand { get => farHandLift.Hovered; set => farHandLift.Hovered = value; }
    static bool handActionsWereEnabled;
    static bool setHandAction, choosingTributes, choosingEquip;
    const string TributeQuestion1 = "Summoning this monster requires @31 Tribute@0. Do you wish to @2Summon@0?"; // dlg 0x01
    const string TributeQuestion2 = "Summoning this monster requires @32 Tributes@0. Do you wish to @2Summon@0?"; // dlg 0x02
    const string EquipPrompt = "Designate the monster that you wish to equip."; // dlg 0x65
    const string NamedTributePrompt = "Tribute @2{0}@0 from either the Field or your hand."; // dlg 0xD3
    // Right-click cycles through the legal actions of the hovered hand card (Special Summon / Summon / Set, Activate / Set).
    static int handActionCycle;
    // Presentation-only numeric smoothing for the two monster rows.
    // Lazily allocated; no Core state or attribute values are mutated.
    static readonly NativeFieldAttributeTimeline?[,] fieldAttributeTimelines =
        new NativeFieldAttributeTimeline?[2, NativeDuelLayout.MonsterSlots];
    static readonly HandReflow<Card>[] handLayouts = [new(), new()];
    static readonly PresentationTickClock hoverClock = new();
    static int HandLiftAt(int index) => nearHandLift.At(index);
    static int CpuHandDropAt(int index) => farHandLift.At(index);
    static Rectangle HandBounds(int slot) =>
        ToRectangle(handLayouts[ViewPlayer].Bounds(slot,
            VisibleHand(ViewPlayer).Count, HandLiftAt(slot)));

    static void SynchronizeHand(int player, IReadOnlyList<Card> visible, int updates = 0)
    {
        handLayouts[player].Synchronize(visible, player == ViewPlayer, updates, presentation.Style.PlayAnimations);
        (player == ViewPlayer ? nearHandLift : farHandLift).Synchronize(visible);
    }

    static bool CanActivateHandCard(int index) => CanActivateOwnCard(DuelZone.Hand, index);

    /// <summary>
    /// True when a click on the own card (hand, or Spell/Trap zone) would start its activation: the same Core
    /// predicates the click path uses, so the Activate cursor (005A08F0 option 8) never promises a dead click.
    /// </summary>
    static bool CanActivateOwnCard(DuelZone zone, int index)
    {
        Card? card = zone == DuelZone.Hand ? index < ViewHand.Count ? ViewHand[index] : null
            : index is >= 0 and < 5 ? duel.Spells[ViewPlayer, index] : null;
        if (card is null || queuedDuel is null) return card is not null && duel.CanBeginQueuedFusionSelection(zone, index);
        if (RitualSearchRules.IsRitualSpell(card)) return CanStartRitualBoardChoice(zone, index);
        // A face-up Equip Spell whose effect can be used again (Magical Labyrinth) activates first.
        if (zone == DuelZone.SpellTrap && !duel.SpellFaceDown[ViewPlayer, index] && Duel.SupportsQueuedFixedSpell(card) &&
            duel.CanQueueFixedSpellActivation(zone, index)) return true;
        if (IsQueuedEquip(card)) return QueuedEquipChoices(zone, index).Count != 0;
        if (Duel.SupportsQueuedFixedSpell(card)) return duel.CanQueueFixedSpellActivation(zone, index);
        return duel.CanBeginQueuedFusionSelection(zone, index);
    }

    static bool IsQueuedEquip(Card card) => Duel.IsQueuedEquipCard(card);

    static IReadOnlyList<QueuedEquipmentCandidate> QueuedEquipChoices(DuelZone zone, int index) =>
        queuedDuel is { IsBusy: false } && duel.ActivePlayer == ViewPlayer &&
        duel.TryCaptureCardTarget(ViewPlayer, zone, index, out var source)
            ? duel.QueuedEquipmentCandidates(source) : [];

    static (CardTarget Source, IReadOnlyList<QueuedEquipmentCandidate> Choices, int Turn)? queuedEquipChoice;

    static void StartQueuedEquipChoice(DuelZone zone, int index)
    {
        ClearDuelSelection();
        if (!duel.TryCaptureCardTarget(ViewPlayer, zone, index, out var source))
        {
            message = "Equipment source occurrence changed.";
            return;
        }
        var choices = QueuedEquipChoices(zone, index);
        if (choices.Count == 0)
        {
            message = "No compatible tracked face-up monster.";
            return;
        }
        // Probe 94 (Horn of the Unicorn): dlg 0x65 in the type-0 OK window, then the target is picked on the field
        // with no caption.
        void Begin()
        {
            queuedEquipChoice = (source, choices, duel.Turn);
            choosingEquip = true;
            hand = zone == DuelZone.Hand ? index : -1;
        }
        if (LoadDialogResources())
            ShowPromptDialog(("equip", source), EquipPrompt,
                () => duel.TryCaptureCardTarget(ViewPlayer, zone, index, out var current) && current == source, Begin);
        else Begin();
        message = "Choose a compatible face-up monster (Backspace cancels).";
    }

    static bool IsQueuedEquipTarget(int side, int slot) =>
        queuedEquipChoice is { } choice &&
        duel.TryCaptureCardTarget(side, DuelZone.Monster, slot, out var target) &&
        choice.Choices.Any(c => c.Slot == slot && c.Target == target);

    static void ReadQueuedEquipChoice()
    {
        if (queuedEquipChoice is not { } selection || !PointerPressed(MouseButton.Left)) return;
        foreach (var choice in selection.Choices)
        {
            if (!Hit(ZoneBounds(choice.Target.Side, choice.Slot, false))) continue;
            if (!IsQueuedEquipTarget(choice.Target.Side, choice.Slot))
                message = "Equipment target occurrence changed.";
            else
                duel.Submit(new EquipmentIntent(selection.Source, choice.Target), out message);
            ClearDuelSelection();
            return;
        }
    }

    // Every legal hand action of the card, in cycle order. A Special Summoned monster (banish summon, Toon) shows the
    // cursor_ssummon cloud instead of the Summon one; a card that could also be Set cycles on to Set.
    static List<NativeCursorAction> LegalHandActions(int index)
    {
        var actions = new List<NativeCursorAction>();
        if (index < 0 || index >= ViewHand.Count || duel.PendingEndDiscards > 0) return actions;
        if (ViewHand[index].IsMonster)
        {
            bool special = duel.SummonsAsSpecial(index) || CanStartBanishSummon(index);
            if (special && (duel.CanSummonFromHand(index) || CanStartBanishSummon(index))) actions.Add(NativeCursorAction.SpecialSummonAttack);
            else if (duel.CanSummonFromHand(index)) actions.Add(NativeCursorAction.Summon);
            if (duel.CanSetFromHand(index)) actions.Add(NativeCursorAction.Set);
            // A Monster Card activated as an Equip Spell (Cocoon of Evolution).
            if (IsQueuedEquip(ViewHand[index]) && CanActivateHandCard(index)) actions.Add(NativeCursorAction.Activate);
            // A monster whose effect is activated from the hand (Thunder Dragon).
            else if (queuedDuel is not null && duel.CanQueueHandMonsterEffect(index)) actions.Add(NativeCursorAction.Activate);
        }
        else
        {
            if (CanActivateHandCard(index)) actions.Add(NativeCursorAction.Activate);
            if (duel.CanSetFromHand(index)) actions.Add(NativeCursorAction.Set);
        }
        return actions;
    }

    static NativeCursorAction? CurrentHandAction(int index)
    {
        var actions = LegalHandActions(index);
        return actions.Count == 0 ? null : actions[handActionCycle % actions.Count];
    }

    static bool CanToggleHandAction(int index) => LegalHandActions(index).Count >= 2;
    static bool Hit(Rectangle rect) => Raylib.CheckCollisionPointRec(mouse, rect);

    // card.txt holds both large hand and small board selection frames.
    // Centre the frame over the *drawn card*, not the larger input zone.
    static void DrawCardSelectionFrame(Rectangle card, bool nearSide, bool large, int degrees)
    {
        string name = large
            ? NativeCardSelectionFrame.LargeSprite(nearSide)
            : NativeCardSelectionFrame.SmallSprite(nearSide);
        var texture = graphics.Texture(name);
        // Use the texture's NATURAL dimensions for DrawTexturePro.
        // A 90-degree rotation turns the 58x80 raster into an 80x58
        // footprint. Passing 80x58 as the destination would transpose it
        // twice and leave the highlight vertical on defense cards.
        var footprint = NativeCardSelectionFrame.ProjectedBounds(
            ToCardBounds(card), texture.Width, texture.Height, degrees);
        Raylib.DrawTexturePro(texture,
            new Rectangle(0, 0, texture.Width, texture.Height),
            new Rectangle(footprint.X + footprint.Width / 2f,
                          footprint.Y + footprint.Height / 2f,
                          texture.Width, texture.Height),
            new Vector2(texture.Width / 2f, texture.Height / 2f),
            degrees, Color.White);
    }

    static void DrawHandSelectionFrame(Rectangle bounds, bool nearSide) =>
        DrawCardSelectionFrame(bounds, nearSide, large: true, degrees: nearSide ? 0 : 180);

    static void DrawFieldSelectionFrame(CardRenderGeometry geometry, bool nearSide) =>
        DrawCardSelectionFrame(ToRectangle(geometry.Bounds), nearSide,
            large: false, degrees: geometry.Degrees);

    static void UpdateCpuHandHover(int updates)
    {
        hoverCpuHand = -1;
        if (HotSeat) return;
        int opponent = 1 - ViewPlayer;
        var cards = VisibleHand(opponent);
        farHandLift.Synchronize(cards);
        int next = -1;
        for (int index = 0; index < cards.Count; index++)
        {
            if (IncomingTransferInFlight(opponent, index, cards[index])) continue;
            var current = ToRectangle(handLayouts[opponent].Bounds(
                index, cards.Count, CpuHandDropAt(index)));
            var rest = ToRectangle(handLayouts[opponent].Bounds(index, cards.Count));
            float top = MathF.Min(current.Y, rest.Y);
            float bottom = MathF.Max(current.Y + current.Height, rest.Y + rest.Height);
            if (Hit(new Rectangle(current.X, top, current.Width, bottom - top)))
                next = index;
        }
        hoverCpuHand = ShownHandCard(opponent, cards) is >= 0 and var shown ? shown : next;
        farHandLift.Move(updates, presentation.Style);
    }

    /// <summary>What was being chosen is dropped. The pointer is still where it was: the card under it stays up.</summary>
    static void ClearDuelSelection()
    {
        hand = attacker = -1;
        queuedEquipChoice = null;
        banishSummonChoice = null;
        ritualBoardChoice = null;
        handActionsWereEnabled = false;
        setHandAction = choosingTributes = choosingEquip = false;
        handActionCycle = 0;
        tributeZones.Clear(); handTributes.Clear(); lentTribute = null;
    }
    static void UseHandAction(int index)
    {
        if (index < 0 || index >= ViewHand.Count) return;
        hand = index; attacker = -1;
        var card = ViewHand[index];
        if (duel.PendingEndDiscards > 0)
        {
            bool discarded = duel.Submit(new EndTurnDiscardIntent(index), out message);
            if (discarded) ClearDuelSelection();
            return;
        }
        var action = CurrentHandAction(index);
        if (action is null) return;
        if (card.IsMonster && action == NativeCursorAction.Activate && queuedDuel is not null && IsQueuedEquip(card))
            StartQueuedEquipChoice(DuelZone.Hand, index);
        else if (card.IsMonster && action == NativeCursorAction.Activate)
        {
            if (duel.Submit(new HandMonsterEffectIntent(index), out message)) ClearDuelSelection();
        }
        else if (card.IsMonster)
        {
            if (action == NativeCursorAction.SpecialSummonAttack && TryStartBanishSummon(index)) return;
            if (!(action == NativeCursorAction.Set ? duel.CanSetFromHand(index) : duel.CanSummonFromHand(index))) return;
            int needed = duel.SummonTributesFor(index);
            if (needed > 0 && Duel.NamedTributesFromHand(card))
            {
                StartNamedTributeChoice(index);
                return;
            }
            if (needed > 0)
            {
                AskTributeQuestion(index, card, needed);
                message = $"Choose {needed} own monster(s) to tribute. Placement is automatic.";
                return;
            }
            CommitHumanSummon(index);
        }
        else if (action == NativeCursorAction.Set)
        {
            if (duel.Submit(new SpellTrapSetIntent(index), out message)) ClearDuelSelection();
        }
        else if (action == NativeCursorAction.Activate && queuedDuel is not null && RitualSearchRules.IsRitualSpell(card))
            TryStartRitualBoardChoice(DuelZone.Hand, index);
        else if (action == NativeCursorAction.Activate && queuedDuel is not null && IsQueuedEquip(card))
            StartQueuedEquipChoice(DuelZone.Hand, index);
        else if (action == NativeCursorAction.Activate)
        {
            if (queuedDuel is not null && IsQueuedFixedSpell(card))
            {
                if (TryQueuedFixedSpell(DuelZone.Hand, index, out message)) ClearDuelSelection();
                return;
            }
            if (duel.Submit(new BeginFusionSelectionIntent(DuelZone.Hand, index), out message))
                ClearDuelSelection();
        }
    }

    static void AskTributeQuestion(int index, Card card, int needed)
    {
        // Probe 94 (Summoned Skull): the yes/no window asks first (dlg 0x01/0x02 from the table 005EFA30 by
        // tribute count, 005BF9A0(1, 0) at 0059E7F7); "yes" goes straight to the field pick, with no
        // caption or further prompt (dlg 0x03-0x05 are not shown there).
        bool set = setHandAction;
        tributeZones.Clear(); handTributes.Clear(); lentTribute = null;
        choosingTributes = false;
        if (LoadDialogResources())
            ShowYesNoDialog(("tribute", index, card), needed == 1 ? TributeQuestion1 : TributeQuestion2,
                () => index < ViewHand.Count && ReferenceEquals(ViewHand[index], card),
                yes =>
                {
                    if (!yes) return;
                    hand = index; setHandAction = set;
                    tributeZones.Clear(); handTributes.Clear(); lentTribute = null; choosingTributes = true;
                });
        else
            choosingTributes = true;
    }

    /// <summary>
    /// 0059DF40 states 0x28/0x29 (Valkyrion the Magna Warrior, no yes/no question): before each named Tribute, in its
    /// listed order, dlg 0xD3 names it in the type-0 OK window (005BF800); a click on a copy in the hand or on the own
    /// field (00570230 must be that monster) picks it, and the next one is asked. The native pays each pick at once; here
    /// the picks are submitted together once all are chosen, so a hand pick stays in the hand until then.
    /// </summary>
    static void StartNamedTributeChoice(int index)
    {
        hand = index; setHandAction = false;
        tributeZones.Clear(); handTributes.Clear(); lentTribute = null;
        choosingTributes = true;
        AskNextNamedTribute();
    }

    static ushort? CurrentNamedTribute() =>
        hand >= 0 && hand < ViewHand.Count && duel.NamedTributeIds(ViewHand[hand]) is { } names && PickedTributes < names.Count
            ? names[PickedTributes] : null;

    static bool NamedTributeMode => choosingTributes && hand >= 0 && hand < ViewHand.Count && Duel.NamedTributesFromHand(ViewHand[hand]);

    static void AskNextNamedTribute()
    {
        if (CurrentNamedTribute() is not { } id) return;
        var card = ViewHand[hand];
        int index = hand, step = PickedTributes;
        string name = cards.FirstOrDefault(c => c.Id == id) is { } wanted ? CardName(wanted) : $"{id}";
        message = $"Tribute {name} from either the Field or your hand.";
        if (LoadDialogResources())
            ShowPromptDialog(("named-tribute", card, step), NamedTributePrompt.Replace("{0}", name),
                () => index < ViewHand.Count && ReferenceEquals(ViewHand[index], card) && PickedTributes == step, () => { });
    }

    /// <summary>A named Tribute was picked: ask the next one, or submit once all are chosen.</summary>
    static void NamedTributePicked()
    {
        int needed = duel.SummonTributesFor(hand);
        if (PickedTributes == needed) CommitHumanSummon(hand);
        else AskNextNamedTribute();
    }

    /// <summary>
    /// 0059DF40 cases 3/5: a right click (00A54E54 &amp; 0x102) clears every mark (00486D20) and returns to state 1,
    /// so the yes/no question is asked again.
    /// </summary>
    static void RestartTributeChoice()
    {
        if (hand < 0 || hand >= ViewHand.Count || NamedTributeMode) return;
        int needed = duel.SummonTributesFor(hand);
        if (needed > 0) AskTributeQuestion(hand, ViewHand[hand], needed);
    }

    static bool CommitHumanSummon(int index)
    {
        // A hand Special Summon (Toons) asks the position first: native kind 2 → 005AC870 → window 0xF7.
        if (duel.SummonsAsSpecial(index) && LoadDialogResources())
        {
            var card = ViewHand[index];
            int[] chosen = tributeZones.ToArray(), fromHand = handTributes.ToArray();
            int? lent = lentTribute;
            ShowPositionDialog(("hand-special", card), card, defenseFaceDown: false,
                () => index < ViewHand.Count && ReferenceEquals(ViewHand[index], card),
                defense =>
                {
                    int target = duel.FirstFreeMonsterZone(chosen);
                    if (duel.Submit(new NormalPlacementIntent(index, target, defense, chosen, lent, fromHand), out message)) ClearDuelSelection();
                });
            ClearDuelSelection();
            return true;
        }
        int zone = duel.FirstFreeMonsterZone(tributeZones);
        if (!duel.Submit(new NormalPlacementIntent(index, zone, setHandAction, tributeZones, lentTribute, handTributes.ToArray()), out message)) return false;
        CommitTributeHolds();
        ClearDuelSelection();
        return true;
    }
    static bool HandActionEnabled(int index) =>
        duel.PendingEndDiscards > 0 || CurrentHandAction(index) is not null;
    // Inspection and lifting are independent of Core action availability.
    // The player may hover both hands during draws, effects and CPU turns.
    static bool UpdateHandInteraction(int updates, bool allowActions)
    {
        var visible = VisibleHand(ViewPlayer);
        int count = visible.Count;
        nearHandLift.Synchronize(visible);
        int next = -1;
        for (int slot = 0; slot < count; slot++)
        {
            if (IncomingTransferInFlight(ViewPlayer, slot, visible[slot])) continue;
            var rect = HandBounds(slot);
            // Hover is on the card, not on a static bubble (the original
            // action bubble follows the cursor). Union lifted/rest bounds
            // prevents flicker as the card animates upward.
            var resting = ToRectangle(handLayouts[ViewPlayer].Bounds(
                slot, count, 0));
            float minY = MathF.Min(rect.Y, resting.Y);
            float maxY = MathF.Max(rect.Y + rect.Height, resting.Y + resting.Height);
            if (Hit(new Rectangle(rect.X, minY, rect.Width, maxY - minY)))
                next = slot;
        }
        bool overHand = next >= 0;
        // A named Tribute from the hand (Valkyrion): a click on a copy of the asked monster picks it.
        if (allowActions && NamedTributeMode && yesNoDialog is null && next >= 0 && next != hand &&
            !handTributes.Contains(next) && PointerPressed(MouseButton.Left) &&
            CurrentNamedTribute() is { } asked && visible[next].Id == asked)
        {
            handTributes.Add(next);
            NamedTributePicked();
        }
        if (choosingTributes || choosingEquip ||
            banishSummonChoice is not null) next = -1;
        if (ShownHandCard(ViewPlayer, visible) is >= 0 and var shown) next = shown;
        if (next != hoverHand || (allowActions && !handActionsWereEnabled))
        {
            hoverHand = next;
            if (allowActions && !choosingTributes && !choosingEquip)
            {
                // Monsters default to Summon, spells to Activate when legal;
                // a Trap can only Set, even before right-click.
                handActionCycle = 0;
                setHandAction = next >= 0 && CurrentHandAction(next) == NativeCursorAction.Set;
            }
        }
        handActionsWereEnabled = allowActions;
        nearHandLift.Move(updates, presentation.Style);
        if (hoverHand < 0 || !allowActions) return overHand;
        hand = hoverHand; attacker = -1;
        if (PointerPressed(MouseButton.Right) &&
            duel.PendingEndDiscards == 0 && CanToggleHandAction(hoverHand))
            { handActionCycle++; setHandAction = CurrentHandAction(hoverHand) == NativeCursorAction.Set; }
        if (PointerPressed(MouseButton.Left))
        {
            if (HandActionEnabled(hoverHand)) UseHandAction(hoverHand);
            else RequestHelp(DuelZone.Hand, hoverHand);
        }
        return true;
    }
    static void DrawCardBack(int x, int y, int width, int height, int degrees = 0, Color? tint = null)
    {
        bool sideways = degrees % 180 != 0;
        // The original ships a separate mini/card_ura.bmp. Preserve any
        // explicit custom duel theme, but use the native 50x72 back on
        // field/deck-size cards instead of reducing the 200x290 back.
        Texture2D? cardBack = NativeCardRaster.IsNativeMiniDestination(width, height) &&
            duelTheme.UsesNativeCardBack
                ? graphics.Texture(DatGraphics.MiniCardBack)
                : duelTheme.CardBack;
        if (cardBack is Texture2D texture)
        {
            Raylib.DrawTexturePro(texture,
                new Rectangle(0, 0, texture.Width, texture.Height),
                new Rectangle(x + width / 2f, y + height / 2f, sideways ? height : width, sideways ? width : height),
                new Vector2(sideways ? height / 2f : width / 2f, sideways ? width / 2f : height / 2f),
                degrees, tint ?? Color.White);
            return;
        }
        // Never invent a card back in the faithful duel. The explicit
        // custom theme path above remains supported.
        _ = DuelArtworkPolicy.RequireBack(null, NativeCardRaster.IsNativeMiniDestination(width,height));
    }
    static void DrawDuelCard(Card card, CardRenderGeometry geometry, Color? tint = null)
    {
        var (x, y, width, height) = geometry.Bounds;
        if (geometry.FaceDown) DrawCardBack(x, y, width, height, degrees: geometry.Degrees, tint: tint);
        else DrawArtwork(card, x, y, width, height, degrees: geometry.Degrees, tint: tint);
    }

    // 004194D0 draws DEF, its slash, then ATK using original DAT bitmaps.
    // Position intensity is 0xA0/0x100; RGB565 glyph colors are prepared
    // at texture load, not blended with the board using alpha tint.
    // The anchor is the existing 00418A80 field-card geometry, whose final
    // native pixel parity still requires paired frame comparison.
    /// <summary>
    /// 00419B70: the Type at one upper corner of a face-up card and the Attribute at the other (lower ones, mirrored, for the opponent's): on a
    /// monster treated as another, and on the Spell or Trap that chose one (DNA Surgery, The Regulation of Tribe, Scroll of Bewitchment).
    /// </summary>
    static void DrawIdentityIcons(Card card, CardPoint center, bool near, (int Type, int Attribute) shown)
    {
        var changed = NativeCardStatusOverlay.IdentityChanges(card.ClassCode, shown.Type, card.IsMonster ? (int)(card.Properties >> 29 & 7) : 0, shown.Attribute);
        var geometry = NativeCardStatusGeometry.FromNative(center, DuelCardLayout.MiniHeight, 0, near ? 0 : 1);
        void Icon(bool attribute, int code, string resource, int columns)
        {
            var texture = graphics.CornerKeyedBitmapTexture(resource);
            var pass = NativeStatusDrawLayout.IdentityIcon(attribute, code, center, DuelCardLayout.MiniWidth, geometry, new(texture.Width, texture.Height, columns));
            Raylib.DrawTextureRec(texture, ToRectangle(pass.Source), new System.Numerics.Vector2(pass.Destination.X, pass.Destination.Y), Color.White);
        }
        if (changed.ShowType) Icon(false, shown.Type, NativeCardStatusOverlay.TypeIcons, NativeCardStatusOverlay.TypeColumns);
        if (changed.ShowAttribute) Icon(true, shown.Attribute, NativeCardStatusOverlay.AttributeIcons, NativeCardStatusOverlay.AttributeColumns);
    }

    static void DrawFieldAttributes(int player, int zone, Card monster, CardPoint center, int presentationUpdates)
    {
        var normal = graphics.Texture(NativeFieldAttributeFonts.Normal);
        int width = NativeLifeHud.GlyphWidth(normal.Width, NativeFieldAttributeFonts.NormalColumns);
        var timeline = fieldAttributeTimelines[player, zone] ??= new NativeFieldAttributeTimeline();
        var displayed = timeline.Sample(monster,
            monster.Attack, monster.Defense,
            duel.AttackValue(player, zone), duel.DefenseValue(player, zone),
            presentationUpdates, presentation.Style.PlayAnimations);
        var frame = NativeFieldAttributeFrame.Compose(center, width, normal.Height,
            displayed.Attack, displayed.Defense,
            monster.Attack, monster.Defense, duel.DefensePosition[player, zone]);

        DrawFieldNumber(frame.Defense);
        var separator = graphics.FieldAttributeTexture(NativeFieldAttributeFonts.Normal, frame.SeparatorOpacity);
        Raylib.DrawTexturePro(separator,
            new Rectangle(NativeFieldAttributeFonts.SeparatorIndex * width, 0, width, normal.Height),
            new Rectangle(frame.SeparatorX, frame.SeparatorY, width, normal.Height),
            Vector2.Zero, 0, Color.White);
        DrawFieldNumber(frame.Attack);
    }

    static void DrawFieldNumber(NativeFieldNumberPass pass)
    {
        var font = graphics.FieldAttributeTexture(pass.Sprite, pass.Opacity);
        int glyphWidth = NativeLifeHud.GlyphWidth(font.Width, pass.Columns);
        int[] digits = NativeLifeHud.DecimalGlyphs(pass.Value);
        int x = pass.LeftX(glyphWidth);
        foreach (int digit in digits)
        {
            Raylib.DrawTexturePro(font,
                new Rectangle(digit * glyphWidth, 0, glyphWidth, font.Height),
                new Rectangle(x, pass.TopY, glyphWidth, font.Height),
                Vector2.Zero, 0, Color.White);
            x += glyphWidth;
        }
    }

    static void DrawDuelField(bool blockInput, int attributeUpdates)
    {
        DrawZoneCollapse(attributeUpdates);
        bool CanHighlightSpell(int player, int zone) =>
            queuedEquipChoice is not null || ritualBoardChoice is not null ? false :
            duel.PendingCardChoice is { PicksSpellTrap: true } spellChoice ? HumanChoice && IsSpellTrapOption(spellChoice, player, zone) : true;
        for (int player = 0; player < 2; player++)
        {
            bool own = player == ViewPlayer;
            // Dedicated field zone, independent of the five ordinary spell slots.
            var fieldRect = FieldZoneBounds(player);
            if (duelDebug) Raylib.DrawRectangleLinesEx(fieldRect, 1, own ? Gold : Color.Gray);
            if (duel.FieldSpells[player] is Card fieldCard)
            {
                if (!ActivationInFlight(fieldRect) && !InFlight(player, 0, true, field: true))
                {
                    var geometry = DuelCardLayout.OnBoard(
                        DuelCardZone.Field, own, 0, false, duel.FieldSpellFaceDown[player]);
                    using var shaken = new Shaken(DuelCardLayout.Center(DuelCardZone.Field, own, 0), geometry.Degrees);
                    DrawDuelCard(fieldCard, geometry);
                    if (Hit(fieldRect) && CanHighlightSpell(player, SpellTrapTargetRules.FieldZone) && !IsJoeySpeaking())
                        DrawFieldSelectionFrame(geometry, own);
                }
                if (own && duel.FieldSpellFaceDown[player] && !blockInput && queuedEquipChoice is null &&
                    PointerPressed(MouseButton.Left) && Hit(fieldRect))
                {
                    duel.Submit(new FieldSpellActivationIntent(DuelZone.FieldSpell, 0), out message);
                }
                else if (!blockInput && queuedEquipChoice is null && Hit(fieldRect) && duel.CanUseFusionGate(player))
                {
                    // The original offers this through the Activate cursor (GlobalCursorScreen), with no caption.
                    if (PointerPressed(MouseButton.Left) && duel.Submit(new FusionGateIntent(player), out message))
                        ClearDuelSelection();
                }
            }
            if (own && !blockInput && choosingTributes && yesNoDialog is null && PointerPressed(MouseButton.Right))
                RestartTributeChoice();
            for (int zone = 0; zone < 5; zone++)
            {
                var monsterRect = ZoneBounds(player, zone, false);
                var spellRect = ZoneBounds(player, zone, true);
                var monster = duel.Monsters[player, zone];
                if (duelDebug)
                {
                    Raylib.DrawRectangleLinesEx(monsterRect, 1, own ? Gold : Color.Gray);
                    Raylib.DrawRectangleLinesEx(spellRect, 1, own ? Gold : Color.Gray);
                }
                if (monster != null && !InFlight(player, zone, false) && !MonsterHidden(player, zone) &&
                    !ZoneArrivalInFlight(player, zone, monster))
                {
                    var geometry = DuelCardLayout.OnBoard(DuelCardZone.Monster, own, zone,
                        duel.DefensePosition[player, zone], duel.MonsterFaceDown[player, zone]);
                    using var shaken = new Shaken(DuelCardLayout.Center(DuelCardZone.Monster, own, zone), geometry.Degrees);
                    if (!TryDrawFieldPoseTransition(player, zone, monster)) DrawDuelCard(monster, geometry);
                    if (ritualBoardChoice is { } ritual
                        ? own && (IsRitualPick(DuelZone.Monster, zone) ||
                            Hit(monsterRect) && ritual.At(DuelZone.Monster, zone) is not null)
                        : Hit(monsterRect) && !IsJoeySpeaking() &&
                            (queuedEquipChoice is null || IsQueuedEquipTarget(player, zone)))
                        DrawFieldSelectionFrame(geometry, own);
                    // The Core may have flipped an enemy defender logically
                    // before the sword reaches it. Reuse the same presentation
                    // gate as F12: do not expose that enemy's new attributes
                    // beneath the captured face-down card or in diagnostics.
                    var attributeDisposition = NativeFieldAttributeVisibility.ClassifyClient(
                        occupied: true, ownMonster: own, faceDown: duel.MonsterFaceDown[player, zone],
                        settled: true, hiddenDefenderBeforeImpact:
                            IsHiddenAttackTargetBeforeImpact(player, zone));
                    if (attributeDisposition == NativeFieldAttributeDisposition.Advance &&
                        geometry.AttributesCenter is { } center)
                        DrawFieldAttributes(player, zone, monster, center, attributeUpdates);
                    else if (attributeDisposition == NativeFieldAttributeDisposition.ResetToBase)
                        fieldAttributeTimelines[player, zone]?.Reset();
                    if (!duel.MonsterFaceDown[player, zone] && attributeDisposition == NativeFieldAttributeDisposition.Advance)
                        DrawIdentityIcons(monster, DuelCardLayout.Center(DuelCardZone.Monster, own, zone), own, duel.TreatedIdentity(player, zone));
                }
                else if (NativeFieldAttributeVisibility.ClassifyClient(
                    occupied: monster is not null, ownMonster: own, faceDown: false,
                    settled: false, hiddenDefenderBeforeImpact: false)
                    == NativeFieldAttributeDisposition.ResetToBase)
                    fieldAttributeTimelines[player, zone]?.Reset();

                // The original marks no eligible card nor the chosen attacker (maintainer, 09/12/2026); picked
                // tributes carry the sacrifice mark held at counter 128 (DrawPickMarks).
                // 004142C0, battle state active: on every monster of the attacking side that may still attack
                // (0056B730), atk_icon at intensity 0xA0, scale 0x10000, turned 0x100 (half a turn) on the far side.
                // Drawn for both sides, whatever the input; only the attacker in flight (states 3..5) is skipped.
                // The attacker being aimed (target selection) shows only the aiming sword (maintainer, 15/12/2026).
                if (player == duel.ActivePlayer && monster is not null && duel.ShowsAttackReady(zone) &&
                    !InFlight(player, zone, false) && !(own && attacker == zone) &&
                    attackCue?.Origin != NativeAttackFrame.SwordAnchor(zone, own))
                    DrawEffectStamp(DatGraphics.AttackSword, NativeAttackFrame.SwordAnchor(zone, own),
                        own ? 0 : 0x100, 0x10000, 0xa0);
                if (duel.Spells[player, zone] is Card spell && !InFlight(player, zone, true) && !ActivationInFlight(spellRect))
                {
                    var geometry = DuelCardLayout.OnBoard(
                        DuelCardZone.Spell, own, zone, false, duel.SpellFaceDown[player, zone]);
                    using var shaken = new Shaken(DuelCardLayout.Center(DuelCardZone.Spell, own, zone), geometry.Degrees);
                    if (!TryDrawSetCardReveal(player, zone, spell))
                    {
                        DrawDuelCard(spell, geometry);
                        if (!duel.SpellFaceDown[player, zone]) DrawIdentityIcons(spell, DuelCardLayout.Center(DuelCardZone.Spell, own, zone), own, duel.ChosenIdentity(spell));
                    }
                    if (Hit(spellRect) && CanHighlightSpell(player, zone) && !IsJoeySpeaking())
                        DrawFieldSelectionFrame(geometry, own);
                }
                // Right-click switches an own monster between its effect and a position change.
                if (!blockInput && own && !choosingTributes && duel.Phase == DuelPhase.Main && Hit(monsterRect) &&
                    PointerPressed(MouseButton.Right) && duel.CanQueueMonsterEffect(zone) && duel.CanChangePosition(zone))
                    monsterPositionRequest = monsterPositionRequest == zone ? -1 : zone;
                if (blockInput || queuedEquipChoice is not null ||
                    !PointerPressed(MouseButton.Left)) continue;
                if (Hit(monsterRect))
                {
                    if (duel.PendingCardChoice is { } cardChoice)
                    {
                        if (duel.Submit(new CardChoiceAtIntent(cardChoice.Id, player, zone), out message)) ClearDuelSelection();
                    }
                    else if (choosingTributes && own && monster != null)
                    {
                        // 0059DF40 case 5: a click on an already picked tribute is ignored (no toggle).
                        if (tributeZones.Contains(zone)) continue;
                        if (NamedTributeMode)
                        {
                            if (CurrentNamedTribute() != monster.Id || !duel.CanTributeForSummon(player, zone)) continue;
                            tributeZones.Add(zone);
                            NamedTributePicked();
                            continue;
                        }
                        tributeZones.Add(zone);
                        int needed = duel.SummonTributesFor(hand);
                        if (PickedTributes != needed || !CommitHumanSummon(hand))
                            message = $"Choose {needed - PickedTributes} more tribute(s).";
                    }
                    else if (choosingTributes && !own && monster != null && lentTribute is null && duel.LentTributeSlot(ViewPlayer) == zone)
                    {
                        // Soul Exchange (0058E160 link mode 3): the lent opponent's monster is one of the Tributes.
                        lentTribute = zone;
                        int needed = duel.SummonTributesFor(hand);
                        if (PickedTributes != needed || !CommitHumanSummon(hand))
                            message = $"Choose {needed - PickedTributes} more tribute(s).";
                    }
                    else if (choosingEquip)
                    {
                        // A queued equipment choice is handled above using tracked occurrences.
                        message = "Choose a supported queued equipment target.";
                    }
                    else if (duel.Phase == DuelPhase.Battle)
                    {
                        if (own && duel.CanAttack(zone))
                        {
                            attacker = zone;
                            hand = -1;
                            message = "Choose an enemy target.";
                            if (!Enumerable.Range(0, 5).Any(z => duel.Monsters[1 - player, z] is not null))
                                CommitHumanAttack(-1);
                            else if (duel.CanAttackDirectly(zone))
                                AskDirectAttack(zone);
                        }
                        else if (!own && monster is not null) CommitHumanAttack(zone);
                        else if (own && monster is not null) RequestHelp(DuelZone.Monster, zone);
                    }
                    else if (own && monster != null && UsesMonsterEffect(zone))
                    {
                        duel.Submit(new MonsterEffectIntent(zone), out message);
                        monsterPositionRequest = -1;
                    }
                    else if (own && monster != null)
                    {
                        if (!duel.Submit(new ChangePositionIntent(zone), out message)) RequestHelp(DuelZone.Monster, zone);
                        monsterPositionRequest = -1;
                    }
                }
                else if (own && duel.PendingCardChoice is null && Hit(spellRect) && duel.Spells[player, zone] is Card setSpell)
                {
                    if (queuedDuel is not null && RitualSearchRules.IsRitualSpell(setSpell))
                        TryStartRitualBoardChoice(DuelZone.SpellTrap, zone);
                    // A face-up Equip Spell whose effect can be used again (Magical Labyrinth) activates first.
                    else if (queuedDuel is not null && !duel.SpellFaceDown[player, zone] && IsQueuedFixedSpell(setSpell) &&
                             TryQueuedFixedSpell(DuelZone.SpellTrap, zone, out message)) { }
                    else if (queuedDuel is not null && IsQueuedEquip(setSpell))
                        StartQueuedEquipChoice(DuelZone.SpellTrap, zone);
                    else if (queuedDuel is not null && IsQueuedFixedSpell(setSpell))
                        TryQueuedFixedSpell(DuelZone.SpellTrap, zone, out message);
                    else
                        duel.Submit(new BeginFusionSelectionIntent(DuelZone.SpellTrap, zone), out message);
                    if (ClickStartedNothing()) RequestHelp(DuelZone.SpellTrap, zone);
                }
            }
        }
    }

    // An own face-up monster offers its effect (the Activate cursor) when it can be
    // activated, unless a right-click asked for the position change instead.
    static int monsterPositionRequest = -1;

    static bool UsesMonsterEffect(int zone) =>
        duel.CanQueueMonsterEffect(zone) && !(monsterPositionRequest == zone && duel.CanChangePosition(zone));

    static bool IsSpellTrapOption(PendingCardChoice choice, int player, int zone) =>
        choice.Options.Any(option => option.SpellTrap is { } card && card.Side == player &&
            (card.IsFieldSpell ? zone == SpellTrapTargetRules.FieldZone : card.Slot == zone));

    // A card class's ChooseSpellTrap step: click a highlighted Spell/Trap (or the Field Spell).
    static void ReadSpellTrapChoice(PendingCardChoice choice)
    {
        if (!PointerPressed(MouseButton.Left)) return;
        foreach (var card in choice.Options.Where(option => option.SpellTrap is not null).Select(option => option.SpellTrap!))
        {
            var area = card.IsFieldSpell ? FieldZoneBounds(card.Side) : ZoneBounds(card.Side, card.Slot, true);
            if (!Hit(area)) continue;
            if (duel.Submit(new SpellTrapChoiceIntent(choice.Id, card.Side, card.Slot), out message)) ClearDuelSelection();
            return;
        }
    }

    static void DrawDuelHand()
    {
        var visible = VisibleHand(ViewPlayer);
        SynchronizeHand(ViewPlayer, visible);
        var shown = HandShuffleOrder(ViewPlayer, visible);
        int focused = (choosingTributes || choosingEquip) && hand >= 0 ? hand : hoverHand;
        var drawOrder = Enumerable.Range(0, visible.Count).OrderBy(index => index == focused ? 1 : 0);
        foreach (int index in drawOrder)
        {
            if (IncomingTransferInFlight(ViewPlayer, index, visible[index]) || IsQueuedPreviewCard(ViewPlayer, index)) continue;
            var rect = HandShuffleDisplaced(ViewPlayer,
                DrawnHandBounds(ViewPlayer, index, visible.Count));
            DrawArtwork(shown[index], (int)rect.X, (int)rect.Y, (int)rect.Width, (int)rect.Height);
            bool selected = ritualBoardChoice is { } ritual
                ? IsRitualPick(DuelZone.Hand, index) || index == focused && ritual.At(DuelZone.Hand, index) is not null
                : index == focused;
            if (selected) DrawHandSelectionFrame(rect, nearSide: true);
        }
        // The cursor image itself switches to Summon/Set/Activate when a legal hand action is hovered. The
        // end-of-turn discard has no cursor of its own: the native type-8 window (DiscardCountDialogScreen)
        // shows the discards left.
    }
    static bool IsJoeySpeaking() =>
        liveActivationReaction is not null ||
        presentation.Busy && presentation.ActiveCue == DuelPresentationCue.JoeySpeech;

    // The update half of one duel frame (clocks, poses, effects, phases, hands, the queue). Shared with the headless
    // replay-timing run so that it advances exactly what the window does; returns the hover updates of the frame.
    static int AdvanceDuelFrame(TimeSpan frameElapsed)
    {
        presentation.Advance(frameElapsed);
        int hoverUpdates = hoverClock.Advance(frameElapsed, presentation.Style);
        AdvanceBreakTails(frameElapsed);
        AdvanceFieldPoses(frameElapsed);
        AdvanceHandShuffle(frameElapsed);
        AdvanceFieldPointer(frameElapsed);
        AdvanceDeckTopTurn(frameElapsed);
        AdvanceSetCardReveal(frameElapsed);
        AdvanceZoneCollapsePointer(frameElapsed);
        AdvanceChainIndicators(frameElapsed);
        AdvanceLiveExclusions(frameElapsed);
        bool effectsCouldAdvance = CanPlayCardEffects;
        liveReactionScene = unchecked(liveReactionScene + (uint)hoverUpdates);
        if (!AdvanceLiveActivationReaction(frameElapsed)) AdvanceSpellActivation(frameElapsed);
        AdvanceSpiritMessages(frameElapsed);
        if (effectsCouldAdvance) AdvanceCardEffects(frameElapsed);
        AdvanceDeferredFlipGlow();
        AdvancePendingDamageReaction();
        AdvanceDuelPhases(frameElapsed);
        for (int player = 0; player < 2; player++)
            SynchronizeHand(player, VisibleHand(player), hoverUpdates);
        AdvanceCpuDuel(frameElapsed);
        // The scheduler pacing was calibrated with one passage per 60 FPS frame at Classic's 30 updates/s, i.e. two
        // passages per update. Keep two per update at any profile rate (Fast: two per step); with one, every
        // two-passage handoff cost a whole extra update under Fast (A11, 14/12/2026).
        int passages = online is null && presentation.Style.PlayAnimations
            ? Math.Max(1, (int)Math.Round(2 * presentation.Style.UpdatesPerSecond / PresentationStepClock.StepsPerSecond(presentation.Style))) : 1;
        for (int passage = 0; passage < passages; passage++) AdvanceQueuedDuel();
        AdvanceConsoleLab();
        return hoverUpdates;
    }

    static void DrawDuel()
    {
        cardsShownLarge.Clear();
        TimeSpan frameElapsed = AdvanceDuelSteps(out int hoverUpdates);
        RecordJoeyDuel();
        AdvanceTableBlows();
        var pendingOwner = CpuDuelController.PendingOwner(duel);
        var fusion = duel.PendingFusionSummon;
        bool selectingCard = queuedDuel?.PendingDecision is not null || duel.PendingCardSelection is not null || fusion is not null;
        bool showingMotion = MotionBusy || PhaseBusy || queuedDuel?.IsBusy == true;
        bool turnInput = labSession is null && !ConsoleCapturesInput && !visualReviewPaused && !showingMotion && !cpuBlocked && CanPlayTurn && pendingOwner is null;
        bool actionInput = turnInput && CanPlayMainOrBattle;
        bool choiceInput = !ConsoleCapturesInput && !visualReviewPaused && !showingMotion && !cpuBlocked && HumanChoice;
        DrawDuelSurround();
        if (duelTheme.Board is Texture2D board)
            Raylib.DrawTexturePro(board, new Rectangle(0, 0, board.Width, board.Height),
                ToRectangle(DuelSurfaceLayout.Board), Vector2.Zero, 0, Color.White);
        bool joeySpeaking = IsJoeySpeaking();
        if (!joeySpeaking) UpdateCpuHandHover(hoverUpdates);
        else hoverCpuHand = -1;
        if (!HotSeat) DrawCpuHand();
        DrawPhasePanel(turnInput && queuedEquipChoice is null &&
            banishSummonChoice is null && ritualBoardChoice is null);

        // Backspace drops any choice in progress; the right button, one that has no other use for it (005A1580: 00A54E54 & 0x102).
        bool choosing = queuedEquipChoice is not null || banishSummonChoice is not null || attacker >= 0;
        bool dropSelection = actionInput && yesNoDialog is null && (Raylib.IsKeyPressed(KeyboardKey.Backspace) && (choosing || choosingTributes || ritualBoardChoice is not null) ||
            PointerPressed(MouseButton.Right) && choosing);
        if (queuedEquipChoice is { } equipChoice &&
                (equipChoice.Turn != duel.Turn || duel.Phase != DuelPhase.Main ||
                 queuedDuel?.IsBusy != false || pendingOwner is not null) ||
            banishSummonChoice is { } banishChoice &&
                (banishChoice.Turn != duel.Turn || duel.GameOver || duel.Phase != DuelPhase.Main ||
                 queuedDuel?.IsBusy != false || pendingOwner is not null) ||
            ritualBoardChoice is { } ritualChoice &&
                (ritualChoice.Turn != duel.Turn || duel.GameOver || duel.Phase != DuelPhase.Main ||
                 queuedDuel?.IsBusy != false || pendingOwner is not null) ||
            dropSelection) ClearDuelSelection();
        ReadTableArrows();
        // Refresh eligibility after any turn-changing input in this frame.
        actionInput &= !PhaseBusy && queuedDuel?.IsBusy != true &&
            CanPlayMainOrBattle && CpuDuelController.PendingOwner(duel) is null;
        // A pile click opens the Graveyard list only from the plain input loop;
        // while it is open, the field and hand take no input.
        bool pileClicked = false;
        bool canBrowseGraveyard = !ConsoleCapturesInput && !visualReviewPaused &&
            !cpuBlocked && !duel.GameOver && pendingOwner is null && queuedDuel?.PendingDecision is null;
        // The console laboratory has no turn input, but browsing never changes the duel.
        if (!GraveyardBrowseOpen && canBrowseGraveyard && (actionInput || labSession is not null && !showingMotion) &&
            !joeySpeaking && queuedDuel?.IsBusy != true &&
            queuedEquipChoice is null && banishSummonChoice is null &&
            ritualBoardChoice is null && !choosingTributes && !choosingEquip && duel.PendingEndDiscards == 0 &&
            !(pileClicked = actionInput && yesNoDialog is null && ReadPileEffect()))
            TryOpenGraveyardBrowse();
        if (!pileClicked) ReadSurrender();
        if (!dropSelection) ReadPhaseQuestion();
        if (listWindowFrames > 0) listWindowFrames--;
        if (GraveyardBrowseOpen) actionInput = choiceInput = false;
        // The direct-attack prompt (0xDF) is modal: the field takes no clicks meanwhile.
        if (yesNoDialog is not null || positionDialog is not null || coinCallDialog is not null) actionInput = false;
        if (positionDialog is not null) choiceInput = false;
        bool selectingQueuedEquip = queuedEquipChoice is not null;
        var shownBanishChoice = banishSummonChoice;
        var shownRitualChoice = ritualBoardChoice;
        if (selectingQueuedEquip && actionInput && !joeySpeaking) ReadQueuedEquipChoice();
        bool handHovered = !joeySpeaking && UpdateHandInteraction(hoverUpdates,
            actionInput && !selectingQueuedEquip &&
            shownBanishChoice is null && shownRitualChoice is null);
        if (shownRitualChoice is not null && actionInput && !joeySpeaking)
            ReadRitualBoardChoice(shownRitualChoice);
        if (shownBanishChoice is { OnField: true } && actionInput && !joeySpeaking)
            ReadBanishSummonFieldChoice(shownBanishChoice);
        bool handInput = actionInput && handHovered;
        actionInput &= queuedDuel?.IsBusy != true;
        choiceInput &= queuedDuel?.IsBusy != true;
        // A card's own field-target text (00592BB0) comes first in the OK window; the field waits for it.
        if (choiceInput && duel.PendingCardChoice is { } promptedChoice &&
            TargetPromptPending(("card-choice", promptedChoice.Id), promptedChoice.Source,
                () => ReferenceEquals(duel.PendingCardChoice, promptedChoice), text: LoadDialogResources() ? FieldPickText(promptedChoice) : promptedChoice.Prompt))
            choiceInput = false;
        bool flipInput = choiceInput && duel.PendingCardChoice is not null;
        if (choiceInput && duel.PendingCardChoice is { PicksSpellTrap: true } spellTrapChoice) ReadSpellTrapChoice(spellTrapChoice);
        if (choiceInput && duel.PendingCardChoice is { MayDecline: true } optionalChoice &&
            (LoadDialogResources() ? PointerPressed(MouseButton.Right) : Button("Done", 132, 584, 76, 16, choiceInput)))
        {
            if (duel.Submit(new DeclineCardChoiceIntent(optionalChoice.Id), out message)) ClearDuelSelection();
        }
        DrawDuelField(handInput || (!actionInput && !flipInput) || selectingCard ||
            selectingQueuedEquip || queuedEquipChoice is not null || banishSummonChoice is not null ||
            shownRitualChoice is not null || ritualBoardChoice is not null,
            hoverUpdates);
        DrawFieldPointer();
        // A travelling card or the CPU's turn must not freeze the sidebar.
        // Only an actual Joey speech cue may suppress inspection.
        if (!joeySpeaking && !GraveyardBrowseOpen && !listUnderPointer) UpdateDuelDetail();
        listUnderPointer = false; // set again by a list drawn later in the frame
        AdvanceLifePresentation(frameElapsed);
        DrawDuelDetail();
        DrawSidePiles();
        if (!HotSeat) DrawCpuHandHover();
        DrawDuelHand();
        DrawPickMarks(frameElapsed);
        DrawCardEffects();
        DrawFlight();
        // Draw this AFTER queued destruction cards so no face-up card
        // appears beneath the sword before the impact sample.
        DrawHiddenAttackTargetBeforeImpact();
        DrawLiveExclusions();
        DrawLiveAffect(hoverUpdates,!joeySpeaking && !ConsoleCapturesInput && !selectingCard && !GraveyardBrowseOpen &&
            !MotionBusy && !PhaseBusy && !handHovered && hoverCpuHand<0 && pendingOwner is null &&
            queuedEquipChoice is null &&
            banishSummonChoice is null && ritualBoardChoice is null);
        if (actionInput && duel.CanAttack(attacker) && attackCue is null)
            DrawAttackAim();
        DrawAttackCue();
        DrawSpellActivation();
        DrawAutomaticNotice();
        DrawSpiritMessages();
        DrawLights();
        DrawLifeFloatingDigits();
        DrawFloatingInspection(!joeySpeaking && !CardMotionBusy);
        listCardPointed = null; // set again by a list drawn later in the frame
        DrawPhaseNotice();
        DrawLiveHelp(hoverUpdates, actionInput && !joeySpeaking && hoverCpuHand < 0 &&
            !selectingCard && !MotionBusy && !PhaseBusy && queuedDuel?.IsBusy == false, handHovered);
        // Provisional caption, only without the DAT's windows.
        if (duel.PendingCardChoice is { Prompt: null } pendingChoice && !HasNativeTargetPrompt(pendingChoice.Source) && !LoadDialogResources())
            Label($"{CardName(pendingChoice.Source)}: select {(pendingChoice.PicksSpellTrap ? pendingChoice.PicksMonster ? "a card" : "a Spell/Trap" : "a monster")}" +
                  (pendingChoice.MayDecline ? " or Done" : ""), 10, 587, 11, Gold);
        if (actionInput && ritualBoardChoice is { } ritual && !LoadDialogResources())
            Label($"Ritual: {ritual.Selection.RemainingLevel} levels left. Right-click: {(ritual.Defense ? "DEF" : "ATK")}. Backspace cancels.",
                10, 587, 11, Gold);
        if (message != previousDuelMessage)
        {
            DuelPresentationCue cue = message.Contains("FLIP", StringComparison.OrdinalIgnoreCase)
                ? DuelPresentationCue.FlipEffect
                : message.Contains("battle", StringComparison.OrdinalIgnoreCase)
                    ? DuelPresentationCue.Battle
                    : DuelPresentationCue.CardMove;
            presentation.Show(cue);
            previousDuelMessage = message;
        }
        if (choiceInput && yesNoDialog is null && duel.PendingCardChoice is { MayDecline: true } && LoadDialogResources()) DrawFinishHint();
        DrawGraveyardBrowse(canBrowseGraveyard);
        DrawLiveActivationReaction();
        DrawDuelResultNotice(frameElapsed);
        DrawOpponentMoveNotice(hoverUpdates);
        DrawDemonstration(hoverUpdates);
        DrawOnlineNotice();
        DrawSummonCutIn();
        DrawCharacterCutIn();
        DrawDuelOpening();
        DrawJankenWipe();
        if (WatchingReplay) DrawReplayStatus();
        if (duelDebug) DrawDuelDebug(selectingCard);
        if (!ConsoleCapturesInput && !visualReviewPaused && !cpuBlocked && !MotionBusy && (!PhaseBusy || PhaseWaitsOnQueue) &&
            queuedDuel?.PendingDecision is { Owner: var decisionOwner } && decisionOwner == ViewPlayer &&
            watching is null && demoPlayer is null && (online is null || decisionOwner == HumanSide && OnlineInputOpen))
            DrawEffectDecisionOverlay();
        else if (actionInput && !joeySpeaking && shownBanishChoice is not null &&
                 ReferenceEquals(shownBanishChoice, banishSummonChoice))
            DrawBanishSummonSelection(shownBanishChoice);
        else if (choiceInput && fusion is not null)
            DrawFusionSelection(fusion);
        else if (choiceInput && HumanChoice && pendingOwner is not null)
        {
            DrawCardSelectionOverlay();
            DrawEffectDecisionOverlay();
        }
        AdvanceAndDrawYesNoDialog(frameElapsed);
        AdvanceAndDrawCoinCallDialog(frameElapsed);
        AdvanceAndDrawPositionDialog(frameElapsed);
        AdvanceAndDrawDiscardCountDialog(frameElapsed);
        AdvanceAndDrawRitualDialog(frameElapsed);
        AdvanceAndDrawIconChoiceDialog(frameElapsed);
        DrawConsoleLab();
    }
    static void DrawDuelDebug(bool selectingCard)
    {
        // Buttons are rendered here but the input owner was resolved
        // before any duel click. Only the diagnostic handler acts on it.
        static void DrawControl(string caption, CardBounds r, bool enabled = true) =>
            Button(caption,r.X,r.Y,r.Width,r.Height,enabled);

        DrawControl("Ocultar debug", DebugOverlayState.HideBounds);
        DrawControl("< Menu", DebugOverlayState.MenuBounds);
        DrawControl("Reset", DebugOverlayState.ResetBounds);
        if (debugOverlay.PressedControl == DebugOverlayControl.Menu)
            LeaveDuel("menu");
        if (debugOverlay.PressedControl == DebugOverlayControl.Reset)
        {
            if (labSession is not null) StartConsoleLab(labOriginalLines);
            else if (online is not null) message = "An online duel cannot be reset.";
            else if (cpuOpponent is null) StartDebugDuel(); else StartCpuDuel();
        }
        if (HotSeat)
        {
            DrawControl(optionalEffectPrompts == EffectPromptMode.Ask
                ? "Prompts: ON" : "Prompts: OFF", DebugOverlayState.PromptsBounds, !selectingCard);
            if (!selectingCard && debugOverlay.PressedControl == DebugOverlayControl.Prompts)
                optionalEffectPrompts = optionalEffectPrompts == EffectPromptMode.Ask
                    ? EffectPromptMode.Off : EffectPromptMode.Ask;
        }
        var panel = DebugOverlayState.MessageBounds;
        Raylib.DrawRectangle(panel.X,panel.Y,panel.Width,panel.Height,Panel);
        Label(TextLines(message,490,12)[0],panel.X+6,panel.Y+7,12);
    }

}
