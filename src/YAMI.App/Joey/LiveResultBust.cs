using YAMI.AI;
using YAMI.Core;
using YAMI.LookAndFeel;
using Raylib_cs;
using System.Text;

static partial class Game
{
    static readonly Dictionary<int, NativeResultBank> liveResultBanks = new();
    static readonly PresentationTickClock liveResultClock = new();
    static NativeResultBank? liveResultBank;
    static NativeResultPlayback? liveResultPlayback;
    /// <summary>Kaiba's or Yugi's last word; null when it is Joey's.</summary>
    static CharacterScene? liveResultScene;
    static int liveResultVariant;
    static bool liveResultVoiceStarted;

    static NativeResultBank ReadResultBustBank(Archive archive, int code)
    {
        string manifest = NativeJoeyBustAssets.ResultManifest(code);
        return NativeResultBank.Parse(code, Encoding.Latin1.GetString(archive.Read(manifest)),
            archive.Entries.Select(entry => entry.Name));
    }

    static void ConfigureLiveResultBust(Archive archive)
    {
        liveResultBanks.Clear();
        foreach (int code in new[] { 1, 2, 3 })
        {
            try
            {
                liveResultBanks.Add(code, ReadResultBustBank(archive, code));
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or KeyNotFoundException or OverflowException)
            {
                Console.Error.WriteLine($"[result-bust] Skipping unsupported DAT bank {code}: {ex.Message}");
            }
        }
    }

    static void BeginLiveResultBust(int code)
    {
        NativeResultBank? bank = null;
        var scene = CurrentOpponent?.Scenes[code];
        if (!presentation.Style.PlayAnimations || persona is CuedPersona { Plays: false } ||
            (OpponentCharacter.IsJoey ? !liveResultBanks.TryGetValue(code, out bank) : scene is null))
        {
            EndLiveResultBust();
            return;
        }

        var result = persona.Result(code, (uint)(scene?.VariantCount ?? bank!.VariantCount));
        try
        {
            if (scene is not null) foreach (string resource in scene.Resources(result.Variant)) _ = SceneTexture(resource);
            else ValidateResultBustTextures(bank!);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or KeyNotFoundException or OverflowException)
        {
            Console.Error.WriteLine($"[result-bust] Skipping unsupported presentation: {ex.Message}");
            EndLiveResultBust();
            return;
        }

        (liveResultBank, liveResultScene) = (bank, scene);
        liveResultVariant = result.Variant;
        liveResultPlayback = new(code, result.Variant, result.Sound);
        liveResultClock.Reset();
        screen = "result-bust";
    }

    static void ResetLiveResultBust()
    {
        if (liveResultPlayback is not null) duelAudio?.StopOpeningVoice();
        liveResultPlayback = null;
        (liveResultBank, liveResultScene) = (null, null);
        liveResultVoiceStarted = false;
        liveResultClock.Reset();
    }

    static void EndLiveResultBust()
    {
        ResetLiveResultBust();
        screen = "duel-menu"; // where the stars are
    }

    static void DrawLiveResultBust()
    {
        var playback = liveResultPlayback!;
        bool advance = liveResultClock.Advance(TimeSpan.FromSeconds(Raylib.GetFrameTime()), presentation.Style) > 0;
        if (advance)
        {
            bool audioComplete = !liveResultVoiceStarted || duelAudio?.OpeningVoiceComplete != false;
            if (playback.AdvanceNativeUpdate(audioComplete) is uint request && presentation.Style.PlayJoeyVoice)
                liveResultVoiceStarted = PlayOpponentVoice(request);
        }

        if (liveResultScene is { } scene) DrawCharacterScene(scene, playback.Counter, liveResultVariant, (uint)playback.Counter / 4);
        else DrawResultBustLayers(liveResultBank!.Sample(playback.Counter, liveResultVariant, effectCosine));
        if (!advance) return;
        playback.CompleteNativeDraw();
        if (!playback.Active) EndLiveResultBust();
    }

    static void ValidateResultBustTextures(NativeResultBank bank)
    {
        foreach (var resource in bank.Resources)
        {
            var texture = ResultBustTexture(resource.Path, resource.CornerKey);
            if (texture.Width != resource.Width || texture.Height != resource.Height)
                throw new InvalidDataException("Unexpected result texture dimensions: " + resource.Path);
        }
    }

    static void DrawResultBustLayers(IEnumerable<NativeResultLayer> layers)
    {
        foreach (var layer in layers)
            Raylib.DrawTexture(ResultBustTexture(layer.Path, layer.CornerKey),
                layer.Position.X, layer.Position.Y, Color.White);
    }

    static Texture2D ResultBustTexture(string path, bool cornerKey) =>
        cornerKey ? graphics.CornerKeyedBitmapTexture(path) : graphics.Texture(path);
}
