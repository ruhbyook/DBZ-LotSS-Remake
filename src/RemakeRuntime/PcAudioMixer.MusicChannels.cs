namespace DbzLotss.RemakeRuntime;

public sealed partial class PcAudioMixer
{
    private PcMusicChannelData? musicChannel;
    private PcAudioClip? musicChannelClip;
    private short[]? musicChannelSamples;
    private readonly PcBattleEcho removedMusicEcho = new();
    private PcNativeEffectAudioDispatch[] musicDispatches = [];
    private int musicDispatchCursor;
    private long lastMusicDispatchSample = long.MinValue;
    private long? musicClaimAt, musicKeyOffAt, musicReleaseAt;
    private bool musicChannelSuppressed;

    private void SetMusicChannel(string? cue)
    {
        musicChannel = bank.MusicChannels.FirstOrDefault(channel => channel.Music == cue && channel.Voice == 5);
        SetMusic6Channel(cue);
        SetMusic7Channel(cue);
        musicChannelClip = musicChannel is null ? null : bank.Clip(musicChannel.Cue);
        musicChannelSamples = null;
        musicChannelClip?.PrefetchSamples();
        removedMusicEcho.SetMusic(cue);
        removedMusicEcho.Clear();
        musicChannelSuppressed = false;
        musicClaimAt = musicKeyOffAt = musicReleaseAt = null;
        lastMusicDispatchSample = long.MinValue;
        musicDispatchCursor = 0;
        ClearControlledEffects();
    }

    private void SetMusicDispatches(PcNativeEffectAudioPlan? plan, bool preserve)
    {
        musicDispatches = plan?.Dispatches.Where(dispatch => dispatch.Command is 15 or 128).ToArray() ?? [];
        musicDispatchCursor = 0;
        retriggerParts = plan?.RetriggerParts ?? [];
        if (!preserve)
        {
            lastMusicDispatchSample = long.MinValue;
            musicClaimAt = musicKeyOffAt = musicReleaseAt = null;
            ClearControlledEffects();
        }
        while (musicDispatchCursor < musicDispatches.Length &&
               PcNativeEffectAudioPlan.SampleAt(musicDispatches[musicDispatchCursor].Frame) <= lastMusicDispatchSample)
            musicDispatchCursor++;
    }

    private void ObserveMusicDispatches(long clock, int musicPosition)
    {
        if (musicChannel is not { } channel) return;
        while (musicDispatchCursor < musicDispatches.Length)
        {
            var dispatch = musicDispatches[musicDispatchCursor];
            var at = PcNativeEffectAudioPlan.SampleAt(dispatch.Frame);
            if (at > clock) break;
            musicDispatchCursor++;
            lastMusicDispatchSample = at;
            if (dispatch.Command == 128)
            {
                musicClaimAt = musicKeyOffAt = musicReleaseAt = null;
                ClearControlledEffects();
                continue;
            }
            var age = clock - at;
            if (age >= PcMusicChannelData.MaximumOwnershipSamples) continue;
            var start = Math.Max(0, musicPosition - (long)(age / EffectSpeed));
            var frame = (int)Math.Min(channel.ReleaseSamples.Length - 1,
                (start * 60 + PcAudioBank.SampleRate / 2) / PcAudioBank.SampleRate);
            ScheduleControlledEffects(dispatch, 7, at, Math.Max(0, channel.ClaimSamples[frame] - 16));
            ScheduleControlledEffects(dispatch, 6, at, Math.Max(0, channel.ClaimSamples[frame] - 8));
            if (musicReleaseAt is { } busyUntil && at < busyUntil &&
                channel.RetainActiveEffectFrames?[frame] is true) continue;
            if (channel.ReleaseSamples[frame] == 0) continue;
            ScheduleControlledEffects(dispatch, 5, at, channel.ClaimSamples[frame]);
            musicClaimAt = checked(at + channel.ClaimSamples[frame]);
            musicKeyOffAt = checked(at + channel.KeyOffSamples[frame]);
            musicReleaseAt = checked(at + channel.ReleaseSamples[frame]);
        }
    }

    private int MusicSamplePosition()
    {
        if (music is null) return 0;
        var position = music.Position;
        if (music.Clip.LoopEnd is { } end && position >= end)
            position = music.Clip.LoopStart!.Value + (position - end) % (end - music.Clip.LoopStart.Value);
        return position;
    }

    private void RemoveClaimedMusic(int position, int gain, ref int left, ref int right)
    {
        if (musicChannel is not { } channel || musicChannelClip is not { } clip) return;
        var clock = nativeEffectPlayer?.Position;
        if (clock is { } now) ObserveMusicDispatches(now, position);
        if (musicReleaseAt is { } release && (clock is null || clock >= release))
            musicClaimAt = musicKeyOffAt = musicReleaseAt = null;
        var noteStarts = Array.BinarySearch(channel.KeyOnSamples, position) >= 0;
        if (musicReleaseAt.HasValue && clock is { } activeClock)
        {
            if (activeClock >= musicKeyOffAt || noteStarts && activeClock >= musicClaimAt)
                musicChannelSuppressed = true;
        }
        else if (noteStarts) musicChannelSuppressed = false;

        var samples = Realtime ? musicChannelSamples : clip.Samples;
        var available = !Realtime || music?.ReadySamples is not null;
        int removedLeft = 0, removedRight = 0;
        if (available && musicChannelSuppressed && samples is not null && position < clip.Frames)
        {
            removedLeft = samples[position * 2];
            removedRight = samples[position * 2 + 1];
        }
        var dryLeft = removedLeft;
        var dryRight = removedRight;
        removedMusicEcho.Process(dryLeft, dryRight, ref removedLeft, ref removedRight);
        left -= removedLeft * gain / 200;
        right -= removedRight * gain / 200;
    }
}
