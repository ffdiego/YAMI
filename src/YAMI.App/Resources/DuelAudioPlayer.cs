using YAMI.Core;
using YAMI.LookAndFeel;
using Raylib_cs;
using System.Runtime.InteropServices;

// Optional playback. Presentation reads the voice predicate through this player.
internal sealed class DuelAudioPlayer : IDisposable
{
    readonly Archive archive;
    readonly List<(DuelCharacter Character, Archive Archive)> others = [];
    readonly Dictionary<string,Sound> effects=new(StringComparer.OrdinalIgnoreCase);
    readonly HashSet<string> failed=new(StringComparer.OrdinalIgnoreCase);
    Music? music;
    GCHandle musicBytes;
    string? musicPath;
    bool disposed;
    Sound? openingVoice;
    bool openingVoicePaused;

    private DuelAudioPlayer(Archive archive) => this.archive=archive;

    /// <summary>E25: what a pack has for a sound of the original, or null.</summary>
    internal Func<string,PackFile?>? Replacement { get; set; }

    PackFile? Packed(string path) => DuelSoundAssets.CanBeReplaced(path) && Replacement?.Invoke(path) is { } file && !failed.Contains(file.Name) ? file : null;

    internal static DuelAudioPlayer? Open(string? explicitPath,string? dataPath,bool disabled)
    {
        if(disabled)return null;
        Archive? source=null;
        bool device=false;
        try
        {
            string? path=explicitPath??(dataPath is null?null:GameFiles.VoiceOf(dataPath));
            if(string.IsNullOrWhiteSpace(path))
            {
                Console.Error.WriteLine("[audio] Voice.dat not found alongside data.dat; use --voice-dat=PATH.");
                return null;
            }
            source=new Archive(path);
            Raylib.InitAudioDevice();
            device=true;
            if(!Raylib.IsAudioDeviceReady())throw new InvalidDataException("Audio device unavailable.");
            Console.WriteLine("[audio] Voice.dat enabled: "+Path.GetFullPath(path));
            return new(source);
        }
        catch(Exception ex) when(ex is IOException or InvalidDataException or UnauthorizedAccessException or
            ArgumentException or DllNotFoundException or EntryPointNotFoundException)
        {
            if(device&&Raylib.IsAudioDeviceReady())Raylib.CloseAudioDevice();
            source?.Dispose();
            Console.Error.WriteLine("[audio] Disabled: "+ex.Message);
            return null;
        }
    }

    /// <summary>Another game's Voice.dat, for its character.</summary>
    internal void Add(DuelCharacter character, string path)
    {
        try { others.Add((character, new Archive(path))); }
        catch(Exception ex) when(ex is IOException or InvalidDataException or UnauthorizedAccessException)
        { Console.Error.WriteLine("[audio] "+path+": "+ex.Message); }
    }

    byte[] Read(string path)
    {
        foreach(var (character,other) in others)
            if(character.VoiceFolder is { } folder&&path.StartsWith(folder,StringComparison.OrdinalIgnoreCase))return other.Read(path);
        return archive.Read(path);
    }

    /// <summary>The sound, a pack's or the original's, decoded once.</summary>
    Sound? Find(string path)
    {
        if(Packed(path) is { } packed)
        {
            if(effects.TryGetValue(packed.Name,out var replaced))return replaced;
            if(Load(packed.Name,packed) is { } loaded)return effects[packed.Name]=loaded;
        }
        if(effects.TryGetValue(path,out var sound))return sound;
        return path!=DuelSoundAssets.TributeImpact&&Load(path,null) is { } original?effects[path]=original:null;
    }

    Sound? Load(string path,PackFile? packed)
    {
        if(failed.Contains(path))return null;
        try
        {
            byte[] bytes=packed?.Read()??NativeWaveInfo.PrepareVoiceArchiveEntry(Read(path),out _);
            var wave=Raylib.LoadWaveFromMemory(packed?.Extension??".wav",bytes);
            if(!Raylib.IsWaveValid(wave))throw new InvalidDataException("Could not decode the sound.");
            try
            {
                if(wave.SampleRate==0||wave.SampleCount==0||
                    (double)wave.SampleCount/wave.SampleRate>120)
                    throw new InvalidDataException("Empty WAV or exceeds 120 second limit.");
                var sound=Raylib.LoadSoundFromWave(wave);
                if(!Raylib.IsSoundValid(sound))throw new InvalidDataException("Could not allocate sound.");
                return sound;
            }
            finally { Raylib.UnloadWave(wave); }
        }
        catch(Exception ex) when(ex is IOException or InvalidDataException or KeyNotFoundException or
            OverflowException or DllNotFoundException or EntryPointNotFoundException)
        {
            failed.Add(path);
            Console.Error.WriteLine("[audio] "+path+": "+ex.Message);
            return null;
        }
    }

    /// <summary>Decodes a sound into the cache ahead of its first Play. Safe to repeat.</summary>
    internal void Preload(string path)
    {
        if(!disposed)_=Find(path);
    }

    /// <summary>Everything a duel plays as a one-shot: the effects, and the opponent's voices.</summary>
    internal static IEnumerable<string> DuelPreloadPaths(DuelCharacter character)
    {
        // Opening voices (the first thing a duel plays) come first, then the effects heard right after it.
        var voices=character.Voices.ToArray();
        return voices.Take(3).Concat(Enum.GetValues<DuelSoundCue>().Select(DuelSoundAssets.Effect)).Append(DuelSoundAssets.TributeImpact).Concat(voices.Skip(3));
    }

    internal void Play(DuelSoundCue cue) => PlayFile(DuelSoundAssets.Effect(cue));

    internal void PlayFile(string path)
    {
        if(!disposed&&Find(path) is { } sound)Raylib.PlaySound(sound);
    }

    // One owned voice playback for V31 busts. The cache owns the Sound;
    // reset/exit stops it without unloading or affecting music.
    internal bool PlayOpeningVoice(uint request) => PlayBustVoice(NativeOpeningPlayback.VoicePath(request));
    internal bool PlayResultVoice(uint request) => PlayBustVoice(NativeResultPlayback.VoicePath(request));

    internal bool PlayBustVoice(string path)
    {
        StopOpeningVoice();
        if(disposed||Find(path) is not { } sound)return false;
        openingVoice=sound;
        Raylib.PlaySound(sound);
        return true;
    }

    internal bool OpeningVoiceComplete => openingVoice is not { } sound ||
        (!openingVoicePaused && !Raylib.IsSoundPlaying(sound));

    internal void SetOpeningVoicePaused(bool paused)
    {
        if(openingVoice is not { } sound || paused==openingVoicePaused)return;
        if(paused)
        {
            if(!Raylib.IsSoundPlaying(sound))return;
            Raylib.PauseSound(sound);
        }
        else Raylib.ResumeSound(sound);
        openingVoicePaused=paused;
    }

    internal void StopOpeningVoice()
    {
        if(openingVoice is { } sound)Raylib.StopSound(sound);
        openingVoice=null;
        openingVoicePaused=false;
    }

    // Keep the bounded WAV input in memory and let raylib feed decoded
    // frames to the device in blocks.
    internal void UpdateMusic(string? path)
    {
        if(disposed)return;
        var packed=path is null?null:Packed(path);
        if(!string.Equals(packed?.Name??path,musicPath,StringComparison.OrdinalIgnoreCase))
        {
            StopMusic();
            musicPath=packed?.Name??path;
            // A pack's file that does not play is not asked for again: the next frame takes the original's.
            if(musicPath is not null) music=LoadMusic(musicPath,packed,DuelSoundAssets.Repeats(path!));
        }
        if(music is { } current) Raylib.UpdateMusicStream(current);
    }

    Music? LoadMusic(string path,PackFile? packed,bool repeats)
    {
        if(failed.Contains(path)) return null;
        GCHandle buffer=default;
        Music stream=default;
        bool valid=false;
        try
        {
            byte[] bytes=packed?.Read()??NativeWaveInfo.PrepareVoiceArchiveEntry(Read(path),out _);
            // raylib's decoder retains a pointer into the file for the life
            // of the stream, including across compacting collections.
            buffer=GCHandle.Alloc(bytes,GCHandleType.Pinned);
            stream=Raylib.LoadMusicStreamFromMemory(packed?.Extension??".wav",bytes);
            valid=Raylib.IsMusicValid(stream);
            if(!valid) throw new InvalidDataException("Could not decode the music.");
            stream.Looping=repeats;
            Raylib.SetMusicVolume(stream,0.35f);
            Raylib.PlayMusicStream(stream);
            Console.WriteLine($"[audio] Music stream: {path} ({Raylib.GetMusicTimeLength(stream):F1} s)");
            musicBytes=buffer;
            buffer=default;
            return stream;
        }
        catch(Exception ex) when(ex is IOException or InvalidDataException or KeyNotFoundException or
            OverflowException or DllNotFoundException or EntryPointNotFoundException)
        {
            failed.Add(path);
            Console.Error.WriteLine("[audio] "+path+": "+ex.Message);
            return null;
        }
        finally
        {
            if(buffer.IsAllocated)
            {
                try { if(valid) Raylib.UnloadMusicStream(stream); }
                finally { buffer.Free(); }
            }
        }
    }

    void StopMusic()
    {
        if(music is not { } current)return;
        music=null;
        try
        {
            Raylib.StopMusicStream(current);
            Raylib.UnloadMusicStream(current);
        }
        finally { musicBytes.Free(); }
    }

    public void Dispose()
    {
        if(disposed)return;
        disposed=true;
        StopOpeningVoice();
        StopMusic();
        foreach(var sound in effects.Values)
        {
            Raylib.StopSound(sound);Raylib.UnloadSound(sound);
        }
        effects.Clear();
        archive.Dispose();
        foreach(var (_,other) in others)other.Dispose();
        Raylib.CloseAudioDevice();
    }
}

static partial class Game
{
    static DuelAudioPlayer? duelAudio;
    static void PlayDuelSound(DuelSoundCue cue) => duelAudio?.Play(cue);
}
