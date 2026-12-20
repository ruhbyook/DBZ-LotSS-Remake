namespace DbzLotss.RemakeRuntime;

// Reads converted stereo PCM only. The containing mixer applies its existing
// volume/mute/speed/pause policy, and can seek directly after a saved restore.
public sealed class PcNativeEffectAudioPlayer
{
    private readonly (PcNativeEffectAudioSegment Segment, PcAudioClip Clip, short[]? ReadySamples)[] parts;
    public long Position { get; private set; }
    public long? EndSample { get; }
    internal bool ControlsMusic6 { get; }
    internal bool OwnsMusic6
    {
        get
        {
            foreach (var part in parts)
                if (Position >= part.Segment.StartSample &&
                    (part.Segment.Music6OwnershipEnd is { } end ? Position < end :
                        part.Segment.Part.Music6OwnershipUntilStop)) return true;
            return false;
        }
    }

    internal bool ControlsMusic7 { get; }
    internal bool OwnsMusic7
    {
        get
        {
            foreach (var part in parts)
                if (Position >= part.Segment.StartSample &&
                    (part.Segment.Music7OwnershipEnd is { } end ? Position < end :
                        part.Segment.Part.Music7OwnershipUntilStop)) return true;
            return false;
        }
    }

    public PcNativeEffectAudioPlayer(PcAudioBank bank, PcNativeEffectAudioPlan plan, long position = 0)
        : this(bank, plan, position, includeMusicRouting: false) { }

    internal PcNativeEffectAudioPlayer(PcAudioBank bank, PcNativeEffectAudioPlan plan, long position,
        bool includeMusicRouting)
    {
        ArgumentNullException.ThrowIfNull(bank);
        ArgumentNullException.ThrowIfNull(plan);
        parts = plan.Segments.Select(segment =>
        {
            var clip = bank.Clip(segment.Part.Cue);
            if (clip.Frames != segment.Part.PcmFrames || clip.LoopStart != segment.Part.LoopStart ||
                clip.LoopEnd != segment.Part.LoopEnd ||
                !bank.Checksum(clip.Id).Equals(segment.Part.PcmSha256, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Component samples and converted metadata differ.");
            return (segment, clip, (short[]?)null);
        }).ToArray();
        ControlsMusic6 = plan.Segments.Any(segment => segment.Music6OwnershipEnd.HasValue ||
            segment.Part.Music6OwnershipUntilStop);
        ControlsMusic7 = plan.Segments.Any(segment => segment.Music7OwnershipEnd.HasValue ||
            segment.Part.Music7OwnershipUntilStop);
        EndSample = includeMusicRouting ? plan.RoutingEndSample : plan.EndSample;
        Seek(position);
    }

    public void Seek(long position)
    {
        if (position < 0) throw new ArgumentOutOfRangeException(nameof(position));
        Position = position;
    }

    internal void PrepareBuffer(long advance, bool prefetchOnly = false)
    {
        // Start the next second of loads ahead of the samples that consume them.
        // Future work is bounded to this window even on a seek into a long plan.
        var lookahead = advance + PcAudioBank.SampleRate;
        for (var index = 0; index < parts.Length; index++)
        {
            ref var part = ref parts[index];
            var segment = part.Segment;
            if (part.ReadySamples is not null || segment.EndSample is { } end && Position >= end) continue;
            var untilStart = segment.StartSample > Position ? segment.StartSample - Position : 0;
            if (untilStart > lookahead) break;
            if (prefetchOnly || untilStart > advance) part.Clip.PrefetchSamples();
            else part.ReadySamples = part.Clip.RequestPlaybackSamples();
        }
    }

    internal void PrepareRestore(long position)
    {
        for (var index = 0; index < parts.Length; index++)
        {
            ref var part = ref parts[index];
            if (part.Segment.EndSample is { } end && position >= end) continue;
            if (part.Segment.StartSample > position && part.Segment.StartSample - position > PcAudioBank.SampleRate) break;
            part.ReadySamples = part.Clip.Samples;
        }
    }

    public void Read(out int left, out int right)
        => TryRead(realtime: false, out left, out right);

    internal bool TryRead(bool realtime, out int left, out int right, bool controlledRetriggers = false,
        bool music6Returned = false, bool music7Returned = false)
    {
        left = right = 0;
        foreach (var (segment, clip, readySamples) in parts)
        {
            if (controlledRetriggers && segment.Command == 15 && segment.Voice is >= 5 and <= 7) continue;
            if (Position < segment.StartSample || segment.EndSample is { } end && Position >= end) continue;
            if (music6Returned && segment.Music6OwnershipEnd is { } ownedEnd && Position >= ownedEnd) continue;
            if (music7Returned && segment.Music7OwnershipEnd is { } ownedEnd7 && Position >= ownedEnd7) continue;
            var age = Position - segment.StartSample;
            if (clip.LoopEnd is { } loopEnd && age >= loopEnd)
                age = clip.LoopStart!.Value + (age - loopEnd) % (loopEnd - clip.LoopStart.Value);
            if (age >= clip.Frames) continue;
            var at = checked((int)age * 2);
            var samples = realtime ? readySamples : clip.Samples;
            if (samples is null) return false;
            left += samples[at];
            right += samples[at + 1];
        }
        return true;
    }

    public void Advance(int samples)
    {
        if (samples < 0) throw new ArgumentOutOfRangeException(nameof(samples));
        Position = checked(Position + samples);
    }
}
