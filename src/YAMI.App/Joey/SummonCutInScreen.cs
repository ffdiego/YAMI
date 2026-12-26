using YAMI.Core;
using YAMI.LookAndFeel;
using Raylib_cs;

static partial class Game
{
    /// <summary>V54: the signature summon (NativeSummonCutIn) in the card-effect FIFO, one native update per step.
    /// <c>Shown</c> is the counter whose layers the dim brings out on the way out (the last Draw).</summary>
    sealed record SummonCutIn(NativeSummonCutIn Scene, IReadOnlyList<NativeSummonStep> Steps) : CardEffect
    {
        public int Shown = -1;
    }

    static NativeSummonCutIn? redEyesCutIn, secondCutIn;
    // Stream 0x2000000B from the constructor until 0044BA00 requests the duel music again.
    static string? cutInMusic;

    static void ConfigureSummonCutIn(Archive archive)
    {
        NativeSummonCutIn? Load(bool second, string manifest)
        {
            try { return NativeSummonCutIn.Parse(second, System.Text.Encoding.Latin1.GetString(archive.Read(manifest))); }
            catch (Exception ex) when (ex is IOException or InvalidDataException or KeyNotFoundException or FormatException)
            {
                Console.Error.WriteLine($"[summon] {manifest} not drawn: {ex.Message}");
                return null;
            }
        }
        redEyesCutIn = Load(false, NativeSummonCutIn.RedEyesManifest);
        secondCutIn = Load(true, NativeSummonCutIn.SecondManifest);
    }

    /// <summary>00403310 -> 00414A20 for 0x51 / 0x2E8 on the Joey side: queued in place of a reaction.</summary>
    static bool QueueSummonCutIn(string? manifest)
    {
        var scene = manifest == NativeSummonCutIn.SecondManifest ? secondCutIn
            : manifest == NativeSummonCutIn.RedEyesManifest ? redEyesCutIn : null;
        if (scene is null || !presentation.Style.PlayAnimations) return false;
        var steps = NativeSummonCutIn.Steps(VoiceFrameCount(scene.Voice));
        QueueCardEffect(new SummonCutIn(scene, steps), steps.Count);
        return true;
    }

    /// <summary>The sounds of the steps an advance consumes: the music at the constructor, gofuken.wav on the first
    /// cut-in Update, the voice at 0x60, the duel music again at the end.</summary>
    static void AdvanceSummonCutInSounds(SummonCutIn cutIn, int from, int consumed)
    {
        if (consumed > 0 && from == 0) { cutInMusic = DuelSoundAssets.StreamFile(NativeSummonCutIn.MusicStream); StopSideReactions(); }
        for (int i = from; i < from + consumed && i < cutIn.Steps.Count; i++)
        {
            int counter = cutIn.Steps[i].Counter;
            if (counter == 4) duelAudio?.PlayFile(NativeSummonCutIn.StartSound);
            if (counter == NativeSummonCutIn.VoiceCounter) RequestReactionVoice(cutIn.Scene.Voice);
            if (counter >= NativeSummonCutIn.EndCounter) cutInMusic = null;
        }
    }

    /// <summary>Over the whole duel frame, like the Duel Start dim: the band of slot 2 coming in (the background over
    /// the field), the cut-in while dark, and the band of its last Draw going out.</summary>
    static void DrawSummonCutIn()
    {
        if (!CanPlayCardEffects || cardEffects.Current is not { Kind: SummonCutIn cutIn }) return;
        var step = cutIn.Steps[Math.Clamp(cardEffects.ElapsedUpdates, 0, cutIn.Steps.Count - 1)];
        if (step.Counter >= 0) cutIn.Shown = step.Counter;
        if (step.Draw == DuelDimDraw.Capture || step.Draw == DuelDimDraw.None && step.Counter < 0) return;
        var layers = new List<NativeSummonLayer> { cutIn.Scene.Background };
        if (cutIn.Shown >= 0)
            layers.AddRange(cutIn.Scene.Layers(cutIn.Shown, effectCosine, SummonLayerSize));
        Func<int, int>? rows = step.Draw == DuelDimDraw.Band ? y => NativeDuelDim.RowIntensity(y, step.Level) : null;
        foreach (var layer in layers) DrawSummonLayer(layer, rows);
    }

    static (int W, int H) SummonLayerSize(string resource)
    {
        var texture = SummonLayerTexture(resource);
        return (texture.Width, texture.Height);
    }

    static Texture2D SummonLayerTexture(string resource) =>
        resource.EndsWith(".bmp", StringComparison.OrdinalIgnoreCase)
            ? graphics.CornerKeyedBitmapTexture(resource) : graphics.Texture(resource);

    /// <summary>One layer; with <paramref name="rows"/> (the dim band), row by row at that intensity; with a reveal
    /// (00424E80), column by column.</summary>
    static void DrawSummonLayer(NativeSummonLayer layer, Func<int, int>? rows)
    {
        var texture = SummonLayerTexture(layer.Resource);
        Color Tint(int alpha) => new((byte)255, (byte)255, (byte)255, (byte)Math.Clamp(alpha, 0, 255));
        if (rows is not null)
        {
            for (int y = Math.Max(0, layer.Y); y < Math.Min(600, layer.Y + texture.Height); y++)
            {
                int intensity = rows(y);
                if (intensity <= 0) continue;
                int width = layer.Reveal < 0 ? texture.Width
                    : Enumerable.Range(0, texture.Width).LastOrDefault(x => NativeSummonCutIn.RevealAlpha(x, texture.Width, layer.Reveal) == 255, -1) + 1;
                if (width <= 0) continue;
                Raylib.DrawTextureRec(texture, new Rectangle(0, y - layer.Y, width, 1), new(layer.X, y),
                    Tint(layer.Alpha * Math.Min(intensity, 256) >> 8));
            }
            return;
        }
        if (layer.Reveal < 0)
        {
            Raylib.DrawTexture(texture, layer.X, layer.Y, Tint(layer.Alpha));
            return;
        }
        int solid = 0;
        while (solid < texture.Width && NativeSummonCutIn.RevealAlpha(solid, texture.Width, layer.Reveal) == 255) solid++;
        if (solid > 0)
            Raylib.DrawTextureRec(texture, new Rectangle(0, 0, solid, texture.Height), new(layer.X, layer.Y), Color.White);
        for (int x = solid; x < texture.Width; x++)
        {
            int alpha = NativeSummonCutIn.RevealAlpha(x, texture.Width, layer.Reveal);
            if (alpha <= 0) break;
            Raylib.DrawTextureRec(texture, new Rectangle(x, 0, 1, texture.Height), new(layer.X + x, layer.Y), Tint(alpha));
        }
    }
}
