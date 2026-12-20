namespace DbzLotss.RemakeRuntime;

public sealed partial class PcAudioMixer
{
    private struct ControlledEffectVoice
    {
        public Voice? Active;
        public long ActiveStart;
        public Voice? Pending;
        public long PendingStart;
        public long ClaimSample;
        public bool HasPending;
    }

    private readonly ControlledEffectVoice[] controlledEffectVoices = new ControlledEffectVoice[3];
    private IReadOnlyList<PcNativeEffectAudioPart> retriggerParts = [];
    private bool ControlsEffectRetriggers => musicChannel?.RetainActiveEffectFrames is not null;

    private void ClearControlledEffects()
        => Array.Clear(controlledEffectVoices);

    private void PrepareControlledEffects()
    {
        foreach (var voice in controlledEffectVoices)
        {
            voice.Active?.PrepareBuffer();
            voice.Pending?.PrepareBuffer();
        }
    }

    private void ScheduleControlledEffects(PcNativeEffectAudioDispatch dispatch, int sourceVoice,
        long at, int claimDelay)
    {
        if (!ControlsEffectRetriggers) return;
        var part = retriggerParts.FirstOrDefault(part => part.Voice == sourceVoice);
        if (part is null) return;
        ref var voice = ref controlledEffectVoices[sourceVoice - 5];
        voice.Pending = null;
        if (dispatch.EmitParts)
        {
            var clip = bank.Clip(part.Cue);
            voice.Pending = new(clip) { ReadySamples = Realtime ? clip.RequestPlaybackSamples() : null };
        }
        voice.PendingStart = checked(at + part.DelaySamples);
        voice.ClaimSample = checked(at + claimDelay);
        voice.HasPending = true;
    }

    private bool TryReadControlledEffects(long clock, ref int left, ref int right)
    {
        if (!ControlsEffectRetriggers) return true;
        foreach (ref var voice in controlledEffectVoices.AsSpan())
        {
            if (voice.HasPending && clock >= voice.ClaimSample)
            {
                voice.Active = voice.Pending;
                voice.ActiveStart = voice.PendingStart;
                voice.Pending = null;
                voice.HasPending = false;
            }
            if (voice.Active is not { } active || clock < voice.ActiveStart) continue;
            var age = clock - voice.ActiveStart;
            var clip = active.Clip;
            if (clip.LoopEnd is { } end && age >= end)
                age = clip.LoopStart!.Value + (age - end) % (end - clip.LoopStart.Value);
            if (age >= clip.Frames) continue;
            var samples = Realtime ? active.ReadySamples : clip.Samples;
            if (samples is null) return false;
            var index = checked((int)age * 2);
            left += samples[index];
            right += samples[index + 1];
        }
        return true;
    }
}
