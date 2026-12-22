using Joey.Core;
using Joey.LookAndFeel;
using Raylib_cs;

static partial class Game
{
    // V30: the spirit of the Destiny Board (004580F0, Draw 004584C0). Each Spirit Message placed makes the skull rise from the smoke
    // over its card with its letter of F-I-N-A-L (00409940); with the five in play the scene goes dark and every card sends its letter
    // to the middle of the screen (00409AB0), before the result.
    sealed record SpiritScene(NativeVijaTimeline[] Letters, bool Complete);

    static readonly Queue<SpiritScene> spiritScenes = new();
    static readonly PresentationTickClock spiritClock = new();
    static readonly List<NativeVijaFrame> spiritFrames = [];
    static bool spiritSounded;
    static NativeVijaTexture[]? spiritResources;
    static NativeVijaResource[] spiritManifest = [];
    static Image spiritColors, spiritMask, spiritLetter;
    static NativeYgaSprite spiritHaze = new(0, 0, []);
    static readonly Texture2D[] spiritLetters = new Texture2D[5];

    static bool SpiritSceneBusy => spiritScenes.Count > 0;

    static void ResetSpiritMessages()
    {
        spiritScenes.Clear();
        spiritFrames.Clear();
        spiritClock.Reset();
        spiritSounded = false;
        duel.DestinyBoardMessagePlaced += placed => QueueSpiritMessages(placed.Player, [placed.Card], complete: false);
        duel.DestinyBoardCompleted += completed => QueueSpiritMessages(completed.Player, completed.Pieces, complete: true);
    }

    static void QueueSpiritMessages(int player, IReadOnlyList<Card> pieces, bool complete)
    {
        if (!presentation.Style.PlayAnimations || graphics is null || !LoadSpiritResources()) return;
        var letters = new List<NativeVijaTimeline>();
        for (int zone = 0; zone < 5; zone++)
            if (duel.Spells[player, zone] is { } card && !duel.SpellFaceDown[player, zone] && pieces.Any(piece => piece.Id == card.Id) &&
                NativeVijaTimeline.VictoryResourceIds.ToList().IndexOf(card.Id) is >= 0 and var letter)
                letters.Add(new(new((ushort)letter, complete, 0), DuelCardLayout.FrameCenter(ToCardBounds(ZoneBounds(player, zone, true)))));
        if (letters.Count > 0) spiritScenes.Enqueue(new([.. letters], complete));
    }

    static void InitializeSpiritMessages(Archive archive)
    {
        try
        {
            spiritManifest = NativeVijaResources.Parse(System.Text.Encoding.Latin1.GetString(archive.Read(NativeVijaResources.Manifest)),
                archive.Entries.Select(entry => entry.Name));
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or KeyNotFoundException) { Console.Error.WriteLine("[spirit message] " + ex.Message); }
    }

    /// <summary>The five images of vija.txt: smoke, skull, letter haze, letter shapes and the colours behind them.</summary>
    static bool LoadSpiritResources()
    {
        if (spiritResources is not null) return spiritResources.Length > 0;
        spiritResources = [];
        try
        {
            if (spiritManifest.Length == 0) return false;
            spiritHaze = graphics.ReadSprite(spiritManifest[2].Path);
            spiritMask = graphics.ReadImage(spiritManifest[3].Path);
            spiritColors = graphics.ReadImage(spiritManifest[4].Path);
            NativeVijaTexture Size(Texture2D texture, int key) => new(texture.Width, texture.Height, spiritManifest[key].Parameter ?? 0);
            NativeVijaTexture Read(int width, int height, int key) => new(width, height, spiritManifest[key].Parameter ?? 0);
            spiritResources = [Size(SpiritTexture(0), 0), Size(SpiritTexture(1), 1), Read(spiritHaze.Width, spiritHaze.Height, 2),
                Read(spiritMask.Width, spiritMask.Height, 3), Read(spiritColors.Width, spiritColors.Height, 4)];
            var shape = spiritResources[3].Atlas;
            spiritLetter = Raylib.GenImageColor(shape.FrameWidth, shape.Height, Color.Blank);
            for (int i = 0; i < spiritLetters.Length; i++) spiritLetters[i] = Raylib.LoadTextureFromImage(spiritLetter);
            return true;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or KeyNotFoundException or IndexOutOfRangeException)
        {
            Console.Error.WriteLine("[spirit message] " + ex.Message);
            spiritResources = [];
            return false;
        }
    }

    static Texture2D SpiritTexture(int key) => key == 1 ? graphics.CornerKeyedBitmapTexture(spiritManifest[1].Path) : graphics.Texture(spiritManifest[key].Path);

    static void AdvanceSpiritMessages(TimeSpan elapsed)
    {
        // The card arrives first.
        if (spiritScenes.Count == 0 || flight is not null || CardEffectsBusy) return;
        var scene = spiritScenes.Peek();
        int updates = spiritClock.Advance(elapsed, presentation.Style);
        if (!presentation.Style.PlayAnimations) { spiritScenes.Clear(); spiritFrames.Clear(); return; }
        for (; updates > 0; updates--)
        {
            if (scene.Complete && !duelResultDim.Dark) { duelResultDim.Update(); continue; }
            if (!spiritSounded)
            {
                PlayDuelSound(scene.Complete ? DuelSoundCue.SpiritMessagesComplete : DuelSoundCue.SpiritMessage);
                spiritSounded = true;
            }
            spiritFrames.Clear();
            foreach (var letter in scene.Letters)
                if (letter.Draw(effectCosine, key => spiritResources![key]) is { } frame) spiritFrames.Add(frame);
            if (scene.Letters.Any(letter => letter.DrawFlag)) continue;
            spiritScenes.Dequeue();
            spiritFrames.Clear();
            spiritSounded = false;
            break;
        }
    }

    static void DrawSpiritMessages()
    {
        if (spiritScenes.Count == 0) return;
        if (spiritScenes.Peek().Complete) DrawDuelDim(duelResultDim.Dark ? 0x100 : duelResultDim.DrawLevel);
        for (int i = 0; i < spiritFrames.Count; i++)
        {
            var frame = spiritFrames[i];
            DrawSpiritPass(frame.Base);
            if (frame.Scratch is { } scratch && frame.Letters.Length > 0)
            {
                ComposeSpiritLetter(scratch, spiritLetters[i]);
                foreach (var row in frame.Letters)
                    if (row.Destination.Width > 0 && row.Intensity > 0)
                        Raylib.DrawTexturePro(spiritLetters[i], ToRectangle(row.Source), ToRectangle(row.Destination), default, 0,
                            new Color(255, 255, 255, Math.Clamp(row.Intensity, 0, 255)));
            }
            if (frame.Overlay is { } skull) DrawSpiritPass(skull);
        }
    }

    static void DrawSpiritPass(NativeVijaPass pass)
    {
        if (pass.Destination.Width <= 0 || pass.Intensity <= 0) return;
        Raylib.DrawTexturePro(SpiritTexture(pass.Key), ToRectangle(pass.Source), ToRectangle(pass.Destination), default, 0,
            new Color(255, 255, 255, Math.Clamp(pass.Intensity, 0, 255)));
    }

    /// <summary>00458844..004589C8: the scrolling colours, the haze over them, and the letter's shape, whose blue channel says how much
    /// of the letter each pixel shows.</summary>
    static unsafe void ComposeSpiritLetter(NativeVijaScratch scratch, Texture2D into)
    {
        var target = new Span<Color>(spiritLetter.Data, scratch.Width * scratch.Height);
        for (int y = 0; y < scratch.Height; y++)
            for (int x = 0; x < scratch.Width; x++)
            {
                var color = Raylib.GetImageColor(spiritColors, ((x - scratch.FirstBackgroundX) % spiritColors.Width + spiritColors.Width) % spiritColors.Width, y);
                var haze = spiritHaze.Rgba.AsSpan(((scratch.ColorSource.Y + y) * spiritHaze.Width + scratch.ColorSource.X + x) * 4, 4);
                var shape = Raylib.GetImageColor(spiritMask, scratch.MaskSource.X + x, scratch.MaskSource.Y + y);
                int alpha = haze[3];
                byte Mix(byte under, byte over) => (byte)((under * (255 - alpha) + over * alpha) / 255);
                target[y * scratch.Width + x] = new Color(Mix(color.R, haze[0]), Mix(color.G, haze[1]), Mix(color.B, haze[2]), shape.B);
            }
        Raylib.UpdateTexture(into, spiritLetter.Data);
    }
}
