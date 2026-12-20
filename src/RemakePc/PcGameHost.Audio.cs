using System.Text.Json;
using DbzLotss.RemakeRuntime;
using Raylib_cs;

namespace DbzLotss.RemakePc;

internal sealed partial class PcGameHost
{
    private PcAudioMixer? sound;
    private PcBattleAudioPlayback? battleSound;
    private AudioStream soundStream;
    private bool soundDevice,soundLoaded,soundPaused;
    private string audioStatus="Sound assets are not included in this build.";
    private void OpenAudio()
    {
        var path=Path.Combine(Path.GetDirectoryName(Path.GetFullPath(audioPath))!,"audio.pcaudio");
        if(!File.Exists(path))return;
        try
        {
            var bank = preparedAudio ?? LoadAudioBank(content, path);
            sound = new(bank) { Realtime = true };
            battleSound = new(bank, sound);
            var prefsPath=AudioPreferencesPath();
            if(File.Exists(prefsPath))
            {
                var prefs=JsonSerializer.Deserialize<AudioPreferences>(File.ReadAllText(prefsPath));
                if(prefs is not null&&float.IsFinite(prefs.Volume)&&prefs.Volume is >=0 and <=1){sound.Volume=prefs.Volume;sound.Muted=prefs.Muted;}
            }
            Raylib.InitAudioDevice();soundDevice=Raylib.IsAudioDeviceReady();if(!soundDevice)throw new InvalidOperationException("No audio output device is available.");
            Raylib.SetAudioStreamBufferSizeDefault(1024);soundStream=Raylib.LoadAudioStream(PcAudioBank.SampleRate,16,2);soundLoaded=Raylib.IsAudioStreamValid(soundStream);
            if(!soundLoaded)throw new InvalidOperationException("Cannot start the PCM audio stream.");
            if (System.Threading.Interlocked.CompareExchange(ref audioCallbackHost, this, null) is not null)
                throw new InvalidOperationException("Another PCM stream already owns the audio callback.");
            unsafe { Raylib.SetAudioStreamCallback(soundStream, &AudioStreamCallback); }
            Raylib.PlayAudioStream(soundStream);audioStatus="PCM title, field, battle, training and ship music; scene audio is still in development.";
        }
        catch(Exception ex)when(ex is IOException or InvalidDataException or InvalidOperationException or JsonException or UnauthorizedAccessException)
        {CloseAudio();audioStatus="Audio unavailable: "+ex.Message;}
    }
    internal static PcAudioBank LoadAudioBank(PcContent content, string path)
        => LoadAudioBank(content, path, deferSamples: false);

    internal static PcAudioBank LoadAudioBank(PcContent content, string path, bool deferSamples)
    {
        var bank = ReadAudioBank(path, deferSamples);
        ValidateAudioBank(content, bank, deferSamples);
        return bank;
    }

    internal static void ValidateAudioBank(PcContent content, PcAudioBank bank, bool deferSamples)
    {
        PcNativeFiniteAudioData.ValidateBank(content.Data, bank, validateSamples: !deferSamples);
        PcNativeEffectAudioData.ValidateBank(content.Data, bank);
        bank.UseProjectAudio(content.ModStory);
    }

    internal static PcAudioBank ReadAudioBank(string path, bool deferSamples)
    {
        var bank = new PcAudioBank(path, deferSamples);
        PcAudioCues.ValidateGameBank(bank);
        if (deferSamples)
            foreach (var cue in PcAudioCues.RequiredMusic.Concat(new[] { "menu-open", "menu-open-2" }))
                _ = bank.Clip(cue).Samples;
        // Publication's verify-audio check also verifies every legacy scene
        // against its PCM. Normal startup authenticates the packaged samples
        // without expanding all unrelated animation variants again.
        return bank;
    }

    private PcModSound? lastProjectSound;
    private object? lastSoundOwner;
    private void UpdateAudio()
    {
        try
        {
            if (sound is null || !soundLoaded) return;
            if (System.Threading.Volatile.Read(ref audioCallbackError) is { } failure)
                throw new IOException("PCM callback failed.", failure);
            var stop = slots is not null || paused || !Raylib.IsWindowFocused();
            var muted = SynchronizeAudioPlayback(stop, Raylib.IsKeyDown(KeyboardKey.Tab) ? tabSpeed : 1);
            // Native stream operations may wait for the audio callback. Keep
            // them outside the managed mixer lock to preserve lock ordering.
            Raylib.SetAudioStreamVolume(soundStream, muted ? 0 : 1);
            if (stop != soundPaused)
            {
                if (stop) Raylib.PauseAudioStream(soundStream);
                else Raylib.ResumeAudioStream(soundStream);
                soundPaused = stop;
            }
        }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            CloseAudio();
            audioStatus = "Audio unavailable: " + error.Message;
        }
    }
    // Shared by the real callback host and headless checks. The title owns
    // audio until New Game/Continue; its dormant campaign must not enqueue SFX.
    private bool SynchronizeAudioPlayback(bool stop, float effectSpeed)
    {
        lock (soundGate)
        {
            if(sound is null)return false;
            var cue=title ? null : session.ProjectSound();
            var music=title ? titleSequencePresentation is not null || content.Data.Title?.Sequence is not null ? titleSequencePresentation?.MusicCue : "battle" : BattleBoundaryMusicCue;
            sound.SetMusic(cue?.Music=="Silence" ? null : cue?.Music ?? music);
            object? owner=cue==null ? null : session.ModFilmActive ? session.State.Dialogue :
                session.State.Phase==PcPhase.Battle ? session.State.Battle : session;
            if (cue?.Effect is {} effect && (lastProjectSound!=cue || !ReferenceEquals(lastSoundOwner,owner)))
                sound.PlayEffect(effect);
            lastProjectSound=cue;
            lastSoundOwner=owner;
            if(!title)
            {
                while(session.NextFilmSound(out var clip))sound.PlayEffect(clip!);
                battleSound?.Synchronize(session);
                if (session.TakeDialogueChime())
                {
                    sound.StopEffect("menu-open");
                    sound.PlayEffect("menu-open");
                }
            }
            sound.EffectSpeed=title?1:effectSpeed;
            sound.Paused=stop;
            return sound.Muted;
        }
    }
    private void AudioBattleMenu(byte command)
    {
        lock (soundGate)
        {
            if (session.QueueBattleMenuSound(command)) battleSound?.Synchronize(session);
            else sound?.PlayEffect("menu-open-2");
        }
    }
    private void AudioMenuOpen()
    {
        lock (soundGate) sound?.PlayEffect(PcAudioCues.MenuEffect(session.State.Phase));
    }
    private void ResetAudio()
    {
        if (soundLoaded) Raylib.StopAudioStream(soundStream);
        lock (soundGate) ResetAudioPlayback();
        if (soundLoaded) { Raylib.PlayAudioStream(soundStream); soundPaused = false; }
    }
    private void ResetAudioPlayback()
    {
        sound?.Stop(); battleSound?.Reset();
    }
    private static string AudioPreferencesPath()=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DBZ-LotSS-Remake","pc-audio-settings.json");
    private sealed record AudioPreferences(float Volume,bool Muted);
    private void AudioControls()
    {
        if (sound is null) return;
        var changed = false;
        AudioPreferences preferences;
        lock (soundGate)
        {
            if(Key(KeyboardKey.M)){sound.Muted=!sound.Muted;changed=true;}
            if(Key(KeyboardKey.Comma)){sound.Volume=Math.Max(0,sound.Volume-.05f);changed=true;}
            if(Key(KeyboardKey.Period)){sound.Volume=Math.Min(1,sound.Volume+.05f);changed=true;}
            preferences = new(sound.Volume, sound.Muted);
        }
        if (changed)
        {
            try { var path=AudioPreferencesPath();Directory.CreateDirectory(Path.GetDirectoryName(path)!);File.WriteAllText(path,JsonSerializer.Serialize(preferences)); }
            catch(Exception ex)when(ex is IOException or UnauthorizedAccessException){audioStatus="Sound changed; preferences could not be saved.";}
        }
    }
    private void CloseAudio()
    {
        if (soundLoaded)
        {
            Raylib.StopAudioStream(soundStream);
            unsafe { Raylib.SetAudioStreamCallback(soundStream, null); }
            System.Threading.Interlocked.CompareExchange(ref audioCallbackHost, null, this);
            Raylib.UnloadAudioStream(soundStream);
            soundLoaded = false;
        }
        if(soundDevice){Raylib.CloseAudioDevice();soundDevice=false;}
        lock (soundGate)
        {
            sound = null; battleSound = null;
            System.Threading.Volatile.Write(ref audioCallbackError, null);
        }
    }
}
