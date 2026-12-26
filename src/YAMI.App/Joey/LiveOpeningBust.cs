using YAMI.AI;
using YAMI.Core;
using YAMI.LookAndFeel;
using Raylib_cs;
using System.Text;

static partial class Game
{
    static NativeOpeningBank? liveOpeningBank;
    static NativeOpeningPlayback? liveOpeningPlayback;
    /// <summary>Kaiba's or Yugi's opening; null when it is Joey's.</summary>
    static CharacterScene? liveOpeningScene;
    static readonly PresentationTickClock liveOpeningClock = new();
    static bool liveOpeningTexturesReady, liveOpeningVoiceStarted;
    static bool duelFromMenu;

    static void ConfigureLiveOpeningBust(Archive archive)
    {
        try
        {
            liveOpeningBank=NativeOpeningBank.Parse(
                Encoding.Latin1.GetString(archive.Read(NativeOpeningBank.Manifest)),
                archive.Entries.Select(e=>e.Name));
        }
        catch(Exception ex) when(ex is IOException or InvalidDataException or KeyNotFoundException or OverflowException)
        {
            liveOpeningBank=null;
            Console.Error.WriteLine("[opening-bust] Skipping unsupported DAT bank: "+ex.Message);
        }
    }

    // Original opens before RPS. The CPU duel has no RPS screen; keep the existing
    // Duel Start/deal visual steps queued. No duel scheduler runs here.
    static void BeginLiveOpeningBust()
    {
        // Online, a far seat without a persona this build plays shows no bust (O07).
        liveOpeningScene=CurrentOpponent?.Scenes[0];
        if((OpponentCharacter.IsJoey ? liveOpeningBank is null : liveOpeningScene is null) || !presentation.Style.PlayAnimations || persona is CuedPersona { Plays: false })return;
        int variant=persona.OpeningVariant();
        liveOpeningPlayback=new(variant,OpponentCharacter.OpeningVoice);
        liveOpeningTexturesReady=false;
        liveOpeningVoiceStarted=false;
        liveOpeningClock.Reset();
        if(duelFromMenu)RequestSceneTransition(NativeSceneWipe.IrisType);
        screen="opening-bust";
    }

    static void ResetLiveOpeningBust()
    {
        if(liveOpeningPlayback is not null)duelAudio?.StopOpeningVoice();
        liveOpeningPlayback=null;
        liveOpeningTexturesReady=false;
        liveOpeningVoiceStarted=false;
        liveOpeningClock.Reset();
    }

    /// <summary>Ends the opponent's greeting, spoken to the end or cut by Escape: rock-paper-scissors comes next.</summary>
    static void SkipLiveOpeningBust()
    {
        ResetLiveOpeningBust();
        openingJustEnded=true;
        screen="duel";
    }

    static void DrawLiveOpeningBust()
    {
        if(liveOpeningPlayback is not { } playback || liveOpeningScene is null && liveOpeningBank is null)
        {
            ResetLiveOpeningBust();
            screen="duel";
            return;
        }
        void Draw()
        {
            if(liveOpeningScene is { } scene)DrawCharacterScene(scene,playback.Counter,playback.Variant,(uint)playback.Counter/4);
            else DrawOpeningBustLayers(liveOpeningBank!.Sample(playback.Counter,playback.Variant));
        }
        // --duel initializes before the GL context/audio device.
        try
        {
            if(!liveOpeningTexturesReady)
            {
                if(liveOpeningScene is { } scene)foreach(string resource in scene.Resources(playback.Variant))_=SceneTexture(resource);
                else ValidateOpeningBustTextures(liveOpeningBank!);
                liveOpeningTexturesReady=true;
            }
            // The new scene does not update during the transition from the menu.
            if(!SceneTransitionActive && liveOpeningClock.Advance(TimeSpan.FromSeconds(Raylib.GetFrameTime()),presentation.Style)>0)
            {
                bool audioComplete=!liveOpeningVoiceStarted || duelAudio?.OpeningVoiceComplete!=false;
                if(playback.AdvanceNativeUpdate(audioComplete) is uint request && presentation.Style.PlayJoeyVoice)
                    liveOpeningVoiceStarted=PlayOpponentVoice(request);
                // One Update/Draw per host frame, WAV at normal rate.
                Draw();
                playback.CompleteNativeDraw();
                if(!playback.Active) SkipLiveOpeningBust();
            }
            else Draw();
        }
        catch(Exception ex) when(ex is IOException or InvalidDataException or KeyNotFoundException or OverflowException)
        {
            Console.Error.WriteLine("[opening-bust] Skipping unsupported presentation: "+ex.Message);
            ResetLiveOpeningBust();
            screen="duel";
        }
    }
}
