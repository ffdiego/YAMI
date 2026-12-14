using System.Numerics;
using Joey.Core;
using Joey.LookAndFeel;
using Raylib_cs;

static partial class Game
{
    /// <summary>The native type-5 window (<see cref="NativeAttributeDialog"/>) of one human Attribute choice.</summary>
    sealed class AttributeDialogView(long decision, int count, int mask)
    {
        public long Decision { get; } = decision;
        public NativeAttributeDialog Model { get; } = new(count, mask);
        public NativeWindowDrag Drag { get; } = new();
        public PresentationTickClock Clock { get; } = new();
        public bool Submitted { get; set; }
        public bool Click { get; set; }
        public bool Left { get; set; }
        public bool Right { get; set; }
    }

    static AttributeDialogView? attributeDialog;
    // The decision whose dlg 0xF2 prompt (type-0, OK) the human closed: only then does the type-5 window open.
    static long acknowledgedAttributePrompt = -1;

    static PendingEffectDecision? HumanAttributeDecision =>
        queuedDuel?.PendingDecision is { Kind: EffectDecisionKind.ChooseAttributes } request && request.Owner == ViewPlayer &&
        OnlineInputOpen && (HotSeat || request.Owner == HumanSide) ? request : null;

    /// <summary>True when the faithful mode can show the native Attribute window (DAT dialog resources present).</summary>
    static bool NativeAttributeWindowAvailable() => LoadDialogResources() && LoadDialogTable() is not null;

    /// <summary>
    /// The handler of a human Attribute choice first sets dlg 0xF2 with no window type, so the type-0 window shows it
    /// with OK; then 005BF9A0(5, count, mask) opens the type-5 window. Returns true while that prompt is owed.
    /// </summary>
    static bool AttributePromptPending(PendingEffectDecision request)
    {
        if (acknowledgedAttributePrompt == request.Id) return false;
        long id = request.Id;
        ShowPromptDialog(("attribute-prompt", id), LoadDialogTable()![NativeAttributeDialog.DialogTextId],
            () => queuedDuel?.PendingDecision?.Id == id, () => acknowledgedAttributePrompt = id);
        return true;
    }

    /// <summary>Runs every duel frame so the closing rise outlives the Core decision.</summary>
    static void AdvanceAndDrawAttributeDialog(TimeSpan elapsed)
    {
        var request = HumanAttributeDecision;
        if (attributeDialog is null)
        {
            if (request is null || acknowledgedAttributePrompt != request.Id || !NativeAttributeWindowAvailable()) return;
            attributeDialog = new AttributeDialogView(request.Id, request.OptionCount, request.AttributeMask);
        }
        var view = attributeDialog;
        var model = view.Model;
        // Answered elsewhere (console, script, new duel): nothing native to close.
        if (!view.Submitted && request?.Id != view.Decision)
        {
            attributeDialog = null;
            return;
        }

        var baseTexture = DialogTexture(dialogFrameEntries![0].Name);
        string text = LoadDialogTable()![NativeAttributeDialog.DialogTextId];
        var (textWidth, textHeight) = MeasureDialogText(text, DialogTextWrapWidth(baseTexture.Width));
        int frameHeight = NativeAttributeDialog.FrameHeight(textHeight + NativeDialogText.BlockPadding);
        var icons = graphics.CornerKeyedBitmapTexture(NativeDetailPanel.AttributeIcons);
        int iconWidth = icons.Width / NativeDetailPanel.AttributeIconFrames;

        bool active = model.Settled && !model.Complete && !view.Submitted;
        bool onIcon;
        using (new WindowSpace(view.Drag, draw: false))
        {
            // 00442A70 tracks the icon under the pointer on every mouse event.
            model.Hovered = IconUnderPointer(iconWidth, icons.Height);
            onIcon = model.Hovered >= 0;
        }
        if (!ContinueWindowDrag(view.Drag, active, baseTexture.Width, frameHeight))
        {
            // Input is latched until a native Update reads it.
            if (active && !debugOverlay.CapturesPointerPress && onIcon) view.Click |= PointerPressed(MouseButton.Left);
            view.Left |= active && Raylib.IsKeyPressed(KeyboardKey.Left);
            view.Right |= active && Raylib.IsKeyPressed(KeyboardKey.Right);
            BeginWindowDrag(view.Drag, active, baseTexture.Width, frameHeight, onIcon);
        }

        int updates = presentation.Style.PlayAnimations ? view.Clock.Advance(elapsed, presentation.Style) : 64;
        for (int i = 0; i < updates && !model.Closed; i++)
        {
            if (model.Settled && !model.Complete && (view.Click || view.Left || view.Right))
            {
                if (view.Click && model.Pick(model.Hovered)) PlayDuelSound(DuelSoundCue.Decide);
                else if (view.Left || view.Right)
                {
                    // 00442C00: the arrows warp the pointer to the centre of the next icon (0047FC80) and play 0044EF40(0).
                    int next = model.Step(view.Right);
                    var (x, y) = NativeAttributeDialog.IconOrigin(next, NativeYesNoDialog.CenterX, NativeYesNoDialog.CenterY);
                    WarpLogicalMouse(x + iconWidth + view.Drag.OffsetX, y + icons.Height + view.Drag.OffsetY);
                    model.Hovered = next;
                    PlayDuelSound(DuelSoundCue.Cursor);
                }
                view.Click = view.Left = view.Right = false;
            }
            model.Update();
        }
        if (model.Complete && !view.Submitted)
        {
            view.Submitted = true;
            if (queuedDuel?.PendingDecision?.Id == view.Decision &&
                duel.Submit(new DecisionIntent(view.Decision, EffectDecisionAnswer.Accept, Option: model.Chosen), out _))
                message = "Decision admitted.";
            ClearDuelSelection();
        }
        if (model.Closed)
        {
            attributeDialog = null;
            return;
        }

        using (new WindowSpace(view.Drag, draw: true))
            DrawAttributeDialog(view, text, baseTexture, frameHeight, textWidth, icons, iconWidth);
    }

    // The click box is the icon drawn at twice its size (00442A70; its lower edge is read as the drawn height).
    static int IconUnderPointer(int iconWidth, int iconHeight)
    {
        for (int i = 0; i < NativeAttributeDialog.Icons; i++)
        {
            var (x, y) = NativeAttributeDialog.IconOrigin(i, NativeYesNoDialog.CenterX, NativeYesNoDialog.CenterY);
            if (Raylib.CheckCollisionPointRec(mouse, new Rectangle(x, y,
                    iconWidth * NativeAttributeDialog.IconScale, iconHeight * NativeAttributeDialog.IconScale)))
                return i;
        }
        return -1;
    }

    static void DrawAttributeDialog(AttributeDialogView view, string text, Texture2D baseTexture, int frameHeight,
        int textWidth, Texture2D icons, int iconWidth)
    {
        var model = view.Model;
        int centerY = NativeYesNoDialog.CenterY + NativeYesNoDialog.VerticalOffset(model.Counter, effectCosine);
        var bottomTexture = DialogTexture(dialogFrameEntries![1].Name);
        var rect = NativeYesNoDialog.BaseRect(centerY, frameHeight, baseTexture.Width, dialogFrameEntries[0].Value);
        Raylib.DrawTextureRec(baseTexture, new Rectangle(0, 0, rect.Width, Math.Min(rect.Height, baseTexture.Height)),
            new Vector2(rect.X, rect.Y), Color.White);
        var (bx, by) = NativeYesNoDialog.BottomOrigin(centerY, frameHeight, baseTexture.Width, dialogFrameEntries[1].Value);
        Raylib.DrawTexture(bottomTexture, bx, by, Color.White);
        if (!model.Settled) return;

        var (tx, ty) = NativeYesNoDialog.TextOrigin(frameHeight, textWidth);
        DrawDialogText(text, tx, ty, DialogTextWrapWidth(baseTexture.Width), model.RevealedUnits);
        int scale = NativeAttributeDialog.IconScale;
        for (int i = 0; i < NativeAttributeDialog.Icons; i++)
        {
            var (x, y) = NativeAttributeDialog.IconOrigin(i, NativeYesNoDialog.CenterX, NativeYesNoDialog.CenterY);
            int alpha = Math.Min(255, model.Alpha(i));
            Raylib.DrawTexturePro(icons, new Rectangle(i * iconWidth, 0, iconWidth, icons.Height),
                new Rectangle(x, y, iconWidth * scale, icons.Height * scale), Vector2.Zero, 0, new Color(255, 255, 255, alpha));
        }
        if (model.Hovered < 0) return;
        string name = LoadDialogTable()![NativeAttributeDialog.NameTextId(model.Hovered)];
        var (r, g, b) = NativeDetailPanel.DecodeColorRef(NativeAttributeDialog.NameColorRef);
        var color = new Color((int)r, (int)g, (int)b, 255);
        int size = NativeAttributeDialog.NameFontSize;
        int nameY = NativeYesNoDialog.CenterY + NativeAttributeDialog.NameDrop;
        if (duelTheme.DialogTextFont() is Font font)
        {
            float width = Raylib.MeasureTextEx(font, name, size, 0).X;
            Raylib.DrawTextEx(font, name, new Vector2(NativeYesNoDialog.CenterX - (int)width / 2, nameY), size, 0, color);
        }
        else Raylib.DrawText(name, NativeYesNoDialog.CenterX - Raylib.MeasureText(name, size) / 2, nameY, size, color);
    }
}
