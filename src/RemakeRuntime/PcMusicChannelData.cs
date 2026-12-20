using System.Text.Json.Serialization;

namespace DbzLotss.RemakeRuntime;

public sealed record PcMusicChannelData(string Music, string Cue, int Voice, int Command,
    int[] KeyOnSamples, int[] ClaimSamples, int[] KeyOffSamples, int[] ReleaseSamples)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool?[]? RetainActiveEffectFrames { get; init; }

    public const int MaximumOwnershipSamples = PcAudioBank.SampleRate * 2;

    public void Validate(PcAudioBank bank)
    {
        if ((Voice != 5 || Command != 15) && (Voice is not (6 or 7) || Command != 0) || string.IsNullOrWhiteSpace(Music) ||
            string.IsNullOrWhiteSpace(Cue) || Music == Cue || !bank.Contains(Music) || !bank.Contains(Cue) ||
            KeyOnSamples is null || ClaimSamples is null || KeyOffSamples is null || ReleaseSamples is null)
            throw new InvalidDataException("Invalid shared music channel metadata.");
        var music = bank.Clip(Music);
        var stem = bank.Clip(Cue);
        var frames = checked((int)(((long)music.Frames * 60 + PcAudioBank.SampleRate - 1) / PcAudioBank.SampleRate));
        if (stem.Frames != music.Frames || stem.LoopStart != music.LoopStart || stem.LoopEnd != music.LoopEnd ||
            ClaimSamples.Length != (Voice >= 6 ? 0 : frames) ||
            KeyOffSamples.Length != (Voice >= 6 ? 0 : frames) ||
            ReleaseSamples.Length != (Voice >= 6 ? 0 : frames) ||
            RetainActiveEffectFrames is { } retention && (Voice >= 6 || retention.Length != frames) ||
            KeyOnSamples.Length > music.Frames || !KeyOnSamples.SequenceEqual(KeyOnSamples.Distinct().Order()) ||
            KeyOnSamples.Any(sample => sample < 0 || sample >= music.Frames))
            throw new InvalidDataException("Music channel timing differs from its score.");
        for (var frame = 0; frame < ReleaseSamples.Length; frame++)
            if (ReleaseSamples[frame] < 0 || ReleaseSamples[frame] > MaximumOwnershipSamples ||
                ClaimSamples[frame] < 0 || ClaimSamples[frame] > ReleaseSamples[frame] ||
                KeyOffSamples[frame] < 0 || KeyOffSamples[frame] > ReleaseSamples[frame])
                throw new InvalidDataException("Invalid shared music channel ownership interval.");
    }
}
