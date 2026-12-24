using System.Numerics;
using Joey.AI;
using Joey.LookAndFeel;
using Raylib_cs;

// The scenes that stop the duel for one card of Kaiba's or Yugi's (CharacterCutIn). They hold it as a reaction does, whatever the option
// about the reactions says: they are scenes.
static partial class Game
{
    /// <returns>False when the pictures are missing: the voice alone remains.</returns>
    static bool StartCharacterCutIn(PersonaReaction request)
    {
        int kind = request.Reaction >= CharacterCutIn.Summon ? CharacterCutIn.Summon : CharacterCutIn.Activation;
        if (CurrentOpponent?.CutIns.GetValueOrDefault(kind) is not { } scene || !presentation.Style.PlayAnimations) return false;
        try { foreach (string resource in scene.Resources) _ = SceneTexture(resource); }
        catch (Exception ex) when (ex is IOException or InvalidDataException or KeyNotFoundException or OverflowException)
        {
            Console.Error.WriteLine("[cut-in] not drawn: " + ex.Message);
            return false;
        }
        StopSideReactions();
        int variant = request.Reaction - kind;
        liveReaction = new(request, null, new(request.Sound), 0, 0) { CutIn = (scene, scene.Steps(variant, request.Sound, VoiceFrameCount), variant) };
        liveReactionClock.Reset();
        cutInMusic = scene.Music;
        return true;
    }

    static bool AdvanceCharacterCutIn(LiveReaction live, CharacterCutIn scene, IReadOnlyList<CutInStep> steps)
    {
        if (++live.Updates >= steps.Count) { StopLiveActivationReaction(); return false; }
        if (steps[live.Updates].Sound is not (> 0 and var sound)) return true;
        if (sound == CharacterCutIn.StartSound) duelAudio?.PlayFile(NativeSummonCutIn.StartSound);
        else RequestReactionVoice(sound);
        return true;
    }

    /// <summary>Over the whole duel, in the middle of a wide screen.</summary>
    static void DrawCharacterCutIn()
    {
        if (liveReaction is not { CutIn: { } cutIn } live) return;
        var (scene, steps, variant) = cutIn;
        int now = Math.Clamp(live.Updates, 0, steps.Count - 1);
        var step = steps[now];
        // Going out, what stood on slot 2 at the last Draw.
        int counter = step.Counter >= 0 ? step.Counter : steps.Take(now).LastOrDefault(earlier => earlier.Counter >= 0, new(default, 0, -1, 0, 0)).Counter;
        if (step.Draw is DuelDimDraw.None or DuelDimDraw.Capture && step.Counter < 0) return;
        using var canvas = new CanvasShift((logicalWidth - 800) / 2 - canvasShift);
        if (step.Draw == DuelDimDraw.Band)
        {
            for (int y = 0; y < NativeDuelDim.Height; y++)
            {
                int intensity = Math.Min(255, NativeDuelDim.RowIntensity(y, step.Level));
                if (intensity <= 0) continue;
                BeginLogicalScissor(-canvasShift, y, logicalWidth, 1);
                if (scene.Darkens) CoverCanvas(new Color(0, 0, 0, intensity * NativeDuelDim.DarkIntensity >> 8));
                if (counter >= 0) foreach (var layer in scene.Behind(counter, variant)) DrawCutInLayer(scene, layer, intensity);
                Raylib.EndScissorMode();
            }
            return;
        }
        if (scene.Darkens) CoverCanvas(new Color(0, 0, 0, NativeDuelDim.DarkIntensity));
        if (step.Counter < 0)
        {
            if (counter >= 0) foreach (var layer in scene.Behind(counter, variant)) DrawCutInLayer(scene, layer, 255);
            return;
        }
        static (int, int) Measure(string resource) => SceneTexture(resource) is var texture ? (texture.Width, texture.Height) : default;
        foreach (var layer in scene.Layers(step.Counter, step.Tick, variant, effectCosine, Measure, (logicalWidth - 800) / 2)) DrawCutInLayer(scene, layer, 255);
    }

    static void DrawCutInLayer(CharacterCutIn scene, CutInLayer layer, int intensity)
    {
        var tint = new Color(255, 255, 255, layer.Alpha * intensity / 255);
        if (layer.Shine is { } along)
        {
            if (scene.Light is not { } light) return;
            Raylib.BeginBlendMode(BlendMode.Additive);
            Raylib.DrawTexture(graphics.ShapedLight(light.Light, light.Shape, along), layer.X, layer.Y, tint);
            Raylib.EndBlendMode();
            return;
        }
        if (layer.Reveal >= 0) { DrawSummonLayer(new(layer.Resource, layer.X, layer.Y, layer.Alpha, layer.Reveal), null); return; }
        var texture = SceneTexture(layer.Resource);
        if (layer.Resource == scene.Band)
        {
            Raylib.DrawTexturePro(texture, new(0, 0, texture.Width, texture.Height), new(-canvasShift, layer.Y, logicalWidth, texture.Height), Vector2.Zero, 0, tint);
            return;
        }
        if (layer.Rows is { } rows)
        {
            Raylib.DrawTextureRec(texture, new(0, rows.From, texture.Width, rows.Count), new(layer.X, layer.Y), tint);
            return;
        }
        if (layer.Window > 0) BeginLogicalScissor(0, layer.Window, 800, NativeDuelDim.Height - layer.Window);
        float size = layer.Size / 65536f, width = texture.Width * size, height = texture.Height * size;
        Raylib.DrawTexturePro(texture, new(0, 0, texture.Width, texture.Height),
            new(layer.X - (width - texture.Width) / 2, layer.Y - (height - texture.Height) / 2, width, height), Vector2.Zero, 0, tint);
        if (layer.Window > 0) Raylib.EndScissorMode();
    }
}
