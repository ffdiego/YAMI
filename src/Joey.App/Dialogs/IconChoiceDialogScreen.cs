using System.Numerics;
using Joey.Core;
using Joey.LookAndFeel;
using Raylib_cs;

static partial class Game
{
    /// <summary>One native icon-choice window (<see cref="INativeIconChoiceDialog"/>) of a human decision.</summary>
    sealed class IconChoiceDialogView(long decision, INativeIconChoiceDialog model)
    {
        public long Decision { get; } = decision;
        public INativeIconChoiceDialog Model { get; } = model;
        public NativeWindowDrag Drag { get; } = new();
        public PresentationTickClock Clock { get; } = new();
        public bool Submitted { get; set; }
        public bool Click { get; set; }
        public bool Left { get; set; }
        public bool Right { get; set; }
    }

    static IconChoiceDialogView? iconChoiceDialog;
    // The decision whose prompt (type-0, OK) the human closed: only then does the icon window open.
    static long acknowledgedIconChoicePrompt = -1;

    static PendingEffectDecision? HumanIconChoiceDecision =>
        queuedDuel?.PendingDecision is { Kind: EffectDecisionKind.ChooseAttributes or EffectDecisionKind.ChooseMonsterType } request &&
        request.Owner == ViewPlayer && OnlineInputOpen && (HotSeat || request.Owner == HumanSide) ? request : null;

    /// <summary>True when the faithful mode can show the native icon windows (DAT dialog resources present).</summary>
    static bool NativeIconChoiceWindowAvailable() => LoadDialogResources() && LoadDialogTable() is not null;

    static INativeIconChoiceDialog IconChoiceModel(PendingEffectDecision request) =>
        request.Kind == EffectDecisionKind.ChooseAttributes
            ? new NativeAttributeDialog(request.OptionCount, request.AttributeMask)
            : new NativeTypeDialog();

    /// <summary>
    /// The request handlers first set the window's dlg text (0xF2 Attributes, 0xF1 Types; 005A99C0/005A9870) with no
    /// window type, so the type-0 window shows it with OK; then 005BF9A0(5 or 4) opens the icon window.
    /// </summary>
    static void ShowIconChoicePrompt(PendingEffectDecision request)
    {
        if (acknowledgedIconChoicePrompt == request.Id) return;
        long id = request.Id;
        int textId = request.Kind == EffectDecisionKind.ChooseAttributes ? NativeAttributeDialog.TextId : NativeTypeDialog.TextId;
        ShowPromptDialog(("icon-choice-prompt", id), LoadDialogTable()![textId],
            () => queuedDuel?.PendingDecision?.Id == id, () => acknowledgedIconChoicePrompt = id);
    }

    /// <summary>Runs every duel frame so the blink and closing rise outlive the Core decision.</summary>
    static void AdvanceAndDrawIconChoiceDialog(TimeSpan elapsed)
    {
        var request = HumanIconChoiceDecision;
        if (iconChoiceDialog is null)
        {
            if (request is null || acknowledgedIconChoicePrompt != request.Id || !NativeIconChoiceWindowAvailable()) return;
            iconChoiceDialog = new IconChoiceDialogView(request.Id, IconChoiceModel(request));
        }
        var view = iconChoiceDialog;
        var model = view.Model;
        // Answered elsewhere (console, script, new duel): nothing native to close.
        if (!view.Submitted && request?.Id != view.Decision)
        {
            iconChoiceDialog = null;
            return;
        }

        var baseTexture = DialogTexture(dialogFrameEntries![0].Name);
        string text = LoadDialogTable()![model.DialogTextId];
        var (textWidth, textHeight) = MeasureDialogText(text, DialogTextWrapWidth(baseTexture.Width));
        int frameHeight = model.FrameHeight(textHeight + NativeDialogText.BlockPadding);
        var icons = graphics.CornerKeyedBitmapTexture(model.IconResource);
        int iconWidth = icons.Width / model.IconFrames;

        bool active = model.Settled && !model.Complete && !view.Submitted;
        bool onIcon;
        if (active)
        {
            var (firstX, firstY) = model.IconOrigin(0, NativeYesNoDialog.CenterX, NativeYesNoDialog.CenterY);
            PointAtFirst(view, firstX + 0x10, firstY + 0x10, view.Drag);
        }
        using (new WindowSpace(view.Drag, draw: false))
        {
            // The click handlers (00442A70, 004420D0) track the icon under the pointer on every mouse event.
            model.Hovered = IconUnderPointer(model, iconWidth, icons.Height);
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
                    // The arrows warp the pointer to the next icon (0047FC80 at its origin + 0x10) and play 0044EF40(0).
                    int next = model.Step(view.Right);
                    var (x, y) = model.IconOrigin(next, NativeYesNoDialog.CenterX, NativeYesNoDialog.CenterY);
                    GlidePointer(x + 0x10, y + 0x10, view.Drag);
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
                duel.Submit(new DecisionIntent(view.Decision, EffectDecisionAnswer.Accept, Option: model.Answer), out _))
                message = "Decision admitted.";
            ClearDuelSelection();
        }
        if (model.Closed)
        {
            iconChoiceDialog = null;
            return;
        }

        using (new WindowSpace(view.Drag, draw: true))
            DrawIconChoiceDialog(model, text, baseTexture, frameHeight, textWidth, icons, iconWidth);
    }

    static int IconUnderPointer(INativeIconChoiceDialog model, int iconWidth, int iconHeight)
    {
        int scale = NativeIconChoiceDialog.IconScale;
        for (int i = 0; i < model.Icons; i++)
        {
            var (x, y) = model.IconOrigin(i, NativeYesNoDialog.CenterX, NativeYesNoDialog.CenterY);
            if (Raylib.CheckCollisionPointRec(mouse, new Rectangle(x, y, iconWidth * scale, iconHeight * scale))) return i;
        }
        return -1;
    }

    static void DrawIconChoiceDialog(INativeIconChoiceDialog model, string text, Texture2D baseTexture, int frameHeight,
        int textWidth, Texture2D icons, int iconWidth)
    {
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
        int scale = NativeIconChoiceDialog.IconScale;
        for (int i = 0; i < model.Icons; i++)
        {
            var (x, y) = model.IconOrigin(i, NativeYesNoDialog.CenterX, NativeYesNoDialog.CenterY);
            int alpha = Math.Min(255, model.Alpha(i));
            Raylib.DrawTexturePro(icons, new Rectangle(i * iconWidth, 0, iconWidth, icons.Height),
                new Rectangle(x, y, iconWidth * scale, icons.Height * scale), Vector2.Zero, 0, new Color(255, 255, 255, alpha));
        }
        if (model.Hovered < 0) return;
        string name = LoadDialogTable()![model.NameTextId(model.Hovered)];
        var (r, g, b) = NativeDetailPanel.DecodeColorRef(NativeIconChoiceDialog.NameColorRef);
        var color = new Color((int)r, (int)g, (int)b, 255);
        int size = NativeIconChoiceDialog.NameFontSize;
        int nameY = NativeYesNoDialog.CenterY + model.NameDrop;
        if (duelTheme.DialogTextFont() is Font font)
        {
            float width = Raylib.MeasureTextEx(font, name, size, 0).X;
            Raylib.DrawTextEx(font, name, new Vector2(NativeYesNoDialog.CenterX - (int)width / 2, nameY), size, 0, color);
        }
        else Raylib.DrawText(name, NativeYesNoDialog.CenterX - Raylib.MeasureText(name, size) / 2, nameY, size, color);
    }
}
