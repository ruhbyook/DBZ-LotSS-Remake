namespace DbzLotss.RemakeRuntime;

public sealed partial class PcAudioMixer
{
    public PcAudioPlaybackState CapturePlayback() => CapturePlayback(_ => null);

    internal PcAudioPlaybackState CapturePlayback(Func<object, string?> identifyOwner)
    {
        PcAudioVoiceState? Capture(Voice? voice) => voice is null ? null : new(
            voice.Clip.Id, bank.Checksum(voice.Clip.Id), voice.Position, voice.Fraction,
            voice.HoldAt, voice.EndAt, voice.Owner is null ? null : identifyOwner(voice.Owner));
        return new(Capture(music), effects.Select(voice => Capture(voice)!).ToArray(),
            nativeEffectPlayer?.Position, nativeEffectFraction,
            battleEcho.Capture(), removedMusicEcho.Capture(), lastMusicDispatchSample,
            musicClaimAt, musicKeyOffAt, musicReleaseAt, musicChannelSuppressed,
            controlledEffectVoices.Select(voice => new PcAudioControlledVoiceState(
                Capture(voice.Active), voice.ActiveStart, Capture(voice.Pending),
                voice.PendingStart, voice.ClaimSample, voice.HasPending)).ToArray(),
            friezaGainSample, friezaGainStep, friezaGainActive)
            { Music6 = CaptureMusic6(), Music7 = CaptureMusic7() };
    }

    public void RestorePlayback(PcAudioPlaybackState state) => RestorePlayback(state, _ => null);

    internal void RestorePlayback(PcAudioPlaybackState state, Func<string, object?> resolveOwner)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (state.Effects is null || state.Effects.Length > 8 ||
            state.ControlledVoices is not { Length: 3 } ||
            !double.IsFinite(state.NativeFraction) || state.NativeFraction is < 0 or >= 1 ||
            state.NativePosition is < 0 or > long.MaxValue - PcAudioBank.SampleRate ||
            state.NativePosition.HasValue && nativeEffectPlayer is null ||
            state.FriezaGainSample is < 0 or > 89665 || state.FriezaGainStep is < 0 or > 32 ||
            state.LastDispatch < 0 && state.LastDispatch != long.MinValue ||
            state.ClaimAt is < 0 || state.KeyOffAt is < 0 || state.ReleaseAt is < 0 ||
            (state.ClaimAt.HasValue != state.KeyOffAt.HasValue) ||
            (state.ClaimAt.HasValue != state.ReleaseAt.HasValue) ||
            state.ClaimAt > state.KeyOffAt || state.KeyOffAt > state.ReleaseAt)
            throw new InvalidDataException("Invalid saved PCM playback state.");

        Voice? Restore(PcAudioVoiceState? saved)
        {
            if (saved is null) return null;
            if (string.IsNullOrEmpty(saved.Cue) || !bank.Contains(saved.Cue) ||
                !bank.Checksum(saved.Cue).Equals(saved.Sha256, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Saved PCM playback uses different sound assets.");
            var clip = bank.Clip(saved.Cue);
            // A speed step can finish just beyond a finite clip. Preserve that
            // position until the existing retirement rule runs on the next mix.
            if (saved.Position < 0 || saved.Position > (long)clip.Frames + 16 ||
                !double.IsFinite(saved.Fraction) || saved.Fraction is < 0 or >= 1 ||
                saved.HoldAt is < 0 || saved.EndAt is < 0 ||
                saved.EndAt > clip.Frames || saved.Owner?.Length > 80)
                throw new InvalidDataException("Invalid saved PCM voice.");
            var restoredOwner = saved.Owner is null ? null : resolveOwner(saved.Owner)
                ?? throw new InvalidDataException("Saved PCM voice has no current presentation owner.");
            return new(clip) { Position = saved.Position, Fraction = saved.Fraction,
                HoldAt = saved.HoldAt, EndAt = saved.EndAt, Owner = restoredOwner };
        }

        // Validate and materialize the whole successor before altering playback.
        var nextMusic = Restore(state.Music);
        var nextEffects = state.Effects.Select(saved => Restore(saved)
            ?? throw new InvalidDataException("Missing saved PCM effect.")).ToArray();
        var nextControlled = state.ControlledVoices.Select(saved =>
        {
            if (saved is null || saved.ActiveStart < 0 || saved.PendingStart < 0 || saved.ClaimSample < 0)
                throw new InvalidDataException("Invalid saved controlled PCM voice.");
            return new ControlledEffectVoice { Active = Restore(saved.Active), ActiveStart = saved.ActiveStart,
                Pending = Restore(saved.Pending), PendingStart = saved.PendingStart,
                ClaimSample = saved.ClaimSample, HasPending = saved.HasPending };
        }).ToArray();
        var nextEcho = PcBattleEcho.Validate(state.Echo);
        var nextRemovedEcho = PcBattleEcho.Validate(state.RemovedMusicEcho);
        var nextMusic6 = ValidateMusic6(state.Music6, nextMusic?.Clip.Id);
        if (nextMusic6 is null && state.NativePosition.HasValue && nativeEffectPlayer?.ControlsMusic6 == true &&
            bank.MusicChannels.Any(channel => channel.Music == nextMusic?.Clip.Id && channel.Voice == 6))
            throw new InvalidDataException("Missing saved shared music-channel state.");
        var nextMusic7 = ValidateMusic7(state.Music7, nextMusic?.Clip.Id);
        if (nextMusic7 is null && state.NativePosition.HasValue && nativeEffectPlayer?.ControlsMusic7 == true &&
            bank.MusicChannels.Any(channel => channel.Music == nextMusic?.Clip.Id && channel.Voice == 7))
            throw new InvalidDataException("Missing saved shared music-channel state.");
        if (nextEcho.Cue != nextMusic?.Clip.Id || nextRemovedEcho.Cue != nextMusic?.Clip.Id)
            throw new InvalidDataException("Saved echo and score differ.");

        // Prepare immediate voices before committing. A failed sample read
        // leaves the live mixer's voices, positions and delay buffers intact.
        foreach (var voice in nextEffects) _ = voice.Clip.Samples;
        if (nextMusic is not null) _ = nextMusic.Clip.Samples;
        if (nextMusic is not null && bank.MusicChannels.FirstOrDefault(channel => channel.Music == nextMusic.Clip.Id) is { } channel)
            _ = bank.Clip(channel.Cue).Samples;
        foreach (var voice in nextControlled)
        {
            if (voice.Active is not null) _ = voice.Active.Clip.Samples;
            if (voice.Pending is not null) _ = voice.Pending.Clip.Samples;
        }

        if (state.NativePosition is { } preparedPosition) nativeEffectPlayer!.PrepareRestore(preparedPosition);

        SetMusic(nextMusic?.Clip.Id, restart: true);
        music = nextMusic;
        effects.Clear(); effects.AddRange(nextEffects);
        if (state.NativePosition is { } position) nativeEffectPlayer!.Seek(position);
        else nativeEffectPlayer = null;
        nativeEffectFraction = state.NativeFraction;
        battleEcho.Restore(nextEcho);
        removedMusicEcho.Restore(nextRemovedEcho);
        RestoreMusic6(nextMusic6);
        RestoreMusic7(nextMusic7);
        lastMusicDispatchSample = state.LastDispatch;
        musicDispatchCursor = 0;
        while (musicDispatchCursor < musicDispatches.Length &&
            PcNativeEffectAudioPlan.SampleAt(musicDispatches[musicDispatchCursor].Frame) <= lastMusicDispatchSample)
            musicDispatchCursor++;
        musicClaimAt = state.ClaimAt; musicKeyOffAt = state.KeyOffAt; musicReleaseAt = state.ReleaseAt;
        musicChannelSuppressed = state.MusicSuppressed;
        nextControlled.CopyTo(controlledEffectVoices, 0);
        friezaGainSample = state.FriezaGainSample; friezaGainStep = state.FriezaGainStep;
        friezaGainActive = state.FriezaGainActive;
    }
}
