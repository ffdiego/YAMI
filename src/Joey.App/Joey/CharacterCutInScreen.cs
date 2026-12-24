using System.Numerics;
using Joey.AI;
using Joey.LookAndFeel;
using Raylib_cs;

// Kaiba's and Yugi's scenes for one card (CharacterCutIn). With the reactions beside the duel, his face is seen and heard in the panel and
// nothing waits; otherwise the whole scene stops the duel, as in their games.
static partial class Game
{
    /// <returns>Null when the pictures are missing: the voice alone remains.</returns>
    static LiveReaction? CharacterCutInFor(PersonaReaction request)
    {
        int kind = request.Reaction >= CharacterCutIn.Summon ? CharacterCutIn.Summon : CharacterCutIn.Activation;
        if (CurrentOpponent?.CutIns.GetValueOrDefault(kind) is not { } scene || !presentation.Style.PlayAnimations) return null;
        try { foreach (string resource in scene.Resources) _ = SceneTexture(resource); }
        catch (Exception ex) when (ex is IOException or InvalidDataException or KeyNotFoundException or OverflowException)
        {
            Console.Error.WriteLine("[cut-in] not drawn: " + ex.Message);
            return null;
        }
        int variant = request.Reaction - kind;
        var steps = scene.Steps(variant, request.Sound, VoiceFrameCount);
        return new(request, null, new(request.Sound), 0, 0)
        {
            CutIn = (scene, steps, variant),
            // Beside the duel it begins when he is in place, just before he speaks.
            Updates = ReactionsBeside ? steps.TakeWhile(step => step.Counter < scene.InPlace).Count() - 1 : 0,
        };
    }

    static void StartCharacterCutIn(LiveReaction reaction)
    {
        StopSideReactions();
        liveReaction = reaction;
        liveReactionClock.Reset();
        cutInMusic = reaction.CutIn!.Value.Scene.Music;
    }

    /// <summary>His face in the scene, for the panel: without the words, and over a sky where the scene has the table.</summary>
    static void DrawCutInFace((CharacterCutIn Scene, IReadOnlyList<CutInStep> Steps, int Variant) cutIn, int update, (int X, int Y, int Width, int Height) face)
    {
        var step = cutIn.Steps[Math.Clamp(update, 0, cutIn.Steps.Count - 1)];
        if (step.Counter < 0) step = cutIn.Steps.Last(earlier => earlier.Counter >= 0);
        Raylib.DrawRectangleGradientV(face.X, face.Y, face.Width, face.Height, new Color(28, 44, 120, 255), new Color(150, 190, 250, 255));
        static (int, int) Measure(string resource) => SceneTexture(resource) is var texture ? (texture.Width, texture.Height) : default;
        foreach (var layer in cutIn.Scene.Layers(step.Counter, step.Tick, cutIn.Variant, effectCosine, Measure))
            if (layer.Window == 0) DrawCutInLayer(cutIn.Scene, layer, 255);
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
