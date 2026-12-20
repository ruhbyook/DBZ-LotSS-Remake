namespace DbzLotss.RemakeRuntime;

public sealed partial class PcAudioMixer
{
    private PcMusicChannelData? music7Channel;
    private PcAudioClip? music7Clip;
    private short[]? music7Samples;
    private readonly PcBattleEcho removedMusic7Echo = new();
    private bool music7Suppressed, music7Engaged;

    private void SetMusic7Channel(string? cue)
    {
        music7Channel = bank.MusicChannels.FirstOrDefault(channel => channel.Music == cue && channel.Voice == 7);
        music7Clip = music7Channel is null ? null : bank.Clip(music7Channel.Cue);
        music7Samples = null;
        music7Clip?.PrefetchSamples();
        removedMusic7Echo.SetMusic(cue);
        removedMusic7Echo.Clear();
        music7Suppressed = music7Engaged = false;
    }

    private void RemoveMusic7(int position, bool owned, bool controlled, int gain, ref int left, ref int right)
    {
        if (music7Channel is not { } channel || music7Clip is not { } clip) return;
        if (controlled) music7Engaged = true;
        if (!music7Engaged) return;
        if (owned) music7Suppressed = true;
        else if (Array.BinarySearch(channel.KeyOnSamples, position) >= 0) music7Suppressed = false;
        var samples = Realtime ? music7Samples : clip.Samples;
        int dryLeft = 0, dryRight = 0;
        if (music7Suppressed && samples is not null && position < clip.Frames &&
            (!Realtime || music?.ReadySamples is not null))
        {
            dryLeft = samples[position * 2]; dryRight = samples[position * 2 + 1];
        }
        int removedLeft = dryLeft, removedRight = dryRight;
        removedMusic7Echo.Process(dryLeft, dryRight, ref removedLeft, ref removedRight);
        left -= removedLeft * gain / 200; right -= removedRight * gain / 200;
    }

    private bool Music7ReturnedAt(int position, bool owned, bool controlled)
        => music7Channel is { } channel && (music7Engaged || controlled) && !owned &&
            (!music7Suppressed || Array.BinarySearch(channel.KeyOnSamples, position) >= 0);

    private PcMusic6PlaybackState? CaptureMusic7()
        => (!music7Engaged && nativeEffectPlayer?.ControlsMusic7 != true) || music7Clip is null ? null : new(music7Clip.Id, bank.Checksum(music7Clip.Id),
            music7Suppressed, removedMusic7Echo.Capture());

    private PcMusic6PlaybackState? ValidateMusic7(PcMusic6PlaybackState? state, string? cue)
    {
        if (state is null) return null;
        var channel = bank.MusicChannels.FirstOrDefault(channel => channel.Music == cue && channel.Voice == 7);
        if (channel is null || state.Cue != channel.Cue ||
            !bank.Checksum(state.Cue).Equals(state.Sha256, StringComparison.OrdinalIgnoreCase) ||
            PcBattleEcho.Validate(state.RemovedEcho).Cue != cue)
            throw new InvalidDataException("Saved shared music channel differs from its source.");
        _ = bank.Clip(state.Cue).Samples;
        return state;
    }

    private void RestoreMusic7(PcMusic6PlaybackState? state)
    {
        if (state is null) return;
        music7Engaged = true; music7Suppressed = state.Suppressed;
        removedMusic7Echo.Restore(state.RemovedEcho);
        music7Samples = bank.Clip(state.Cue).Samples;
    }
}
