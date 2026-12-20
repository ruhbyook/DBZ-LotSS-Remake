namespace DbzLotss.RemakeRuntime;

public sealed partial class PcAudioMixer
{
    private PcMusicChannelData? music6Channel;
    private PcAudioClip? music6Clip;
    private short[]? music6Samples;
    private readonly PcBattleEcho removedMusic6Echo = new();
    private bool music6Suppressed, music6Engaged;

    private void SetMusic6Channel(string? cue)
    {
        music6Channel = bank.MusicChannels.FirstOrDefault(channel => channel.Music == cue && channel.Voice == 6);
        music6Clip = music6Channel is null ? null : bank.Clip(music6Channel.Cue);
        music6Samples = null;
        music6Clip?.PrefetchSamples();
        removedMusic6Echo.SetMusic(cue);
        removedMusic6Echo.Clear();
        music6Suppressed = music6Engaged = false;
    }

    private void RemoveMusic6(int position, bool owned, bool controlled, int gain, ref int left, ref int right)
    {
        if (music6Channel is not { } channel || music6Clip is not { } clip) return;
        if (controlled) music6Engaged = true;
        if (!music6Engaged) return;
        if (owned) music6Suppressed = true;
        else if (Array.BinarySearch(channel.KeyOnSamples, position) >= 0) music6Suppressed = false;
        var samples = Realtime ? music6Samples : clip.Samples;
        int dryLeft = 0, dryRight = 0;
        if (music6Suppressed && samples is not null && position < clip.Frames &&
            (!Realtime || music?.ReadySamples is not null))
        {
            dryLeft = samples[position * 2]; dryRight = samples[position * 2 + 1];
        }
        int removedLeft = dryLeft, removedRight = dryRight;
        removedMusic6Echo.Process(dryLeft, dryRight, ref removedLeft, ref removedRight);
        left -= removedLeft * gain / 200; right -= removedRight * gain / 200;
    }

    private bool Music6ReturnedAt(int position, bool owned, bool controlled)
        => music6Channel is { } channel && (music6Engaged || controlled) && !owned &&
            (!music6Suppressed || Array.BinarySearch(channel.KeyOnSamples, position) >= 0);

    private PcMusic6PlaybackState? CaptureMusic6()
        => (!music6Engaged && nativeEffectPlayer?.ControlsMusic6 != true) || music6Clip is null ? null : new(music6Clip.Id, bank.Checksum(music6Clip.Id),
            music6Suppressed, removedMusic6Echo.Capture());

    private PcMusic6PlaybackState? ValidateMusic6(PcMusic6PlaybackState? state, string? cue)
    {
        if (state is null) return null;
        var channel = bank.MusicChannels.FirstOrDefault(channel => channel.Music == cue && channel.Voice == 6);
        if (channel is null || state.Cue != channel.Cue ||
            !bank.Checksum(state.Cue).Equals(state.Sha256, StringComparison.OrdinalIgnoreCase) ||
            PcBattleEcho.Validate(state.RemovedEcho).Cue != cue)
            throw new InvalidDataException("Saved shared music channel differs from its source.");
        _ = bank.Clip(state.Cue).Samples;
        return state;
    }

    private void RestoreMusic6(PcMusic6PlaybackState? state)
    {
        if (state is null) return;
        music6Engaged = true; music6Suppressed = state.Suppressed;
        removedMusic6Echo.Restore(state.RemovedEcho);
        music6Samples = bank.Clip(state.Cue).Samples;
    }
}
