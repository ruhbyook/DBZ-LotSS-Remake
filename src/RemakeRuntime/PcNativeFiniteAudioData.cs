using System.Text.Json.Serialization;

namespace DbzLotss.RemakeRuntime;

public sealed record PcNativeFiniteAudioEntry(string Cue, int SourceFrames,
    PcMotionCue[] Cues, int PcmFrames, int NonzeroEnd, string PcmSha256, bool CueOnlyReuse);

public sealed record PcNativeFiniteAudioPlayback(string Cue, int PcmFrames,
    int NonzeroEnd, string PcmSha256);

// Metadata for existing offline-rendered phrases. All samples remain in the
// unchanged PCM bank. Movie length does not change an identical request stream.
public sealed class PcNativeFiniteAudioData
{
    public const string CurrentFormat = "lotss-native-finite-audio-1";
    public string Format { get; set; } = CurrentFormat;
    public PcNativeFiniteAudioEntry[] Entries { get; set; } = [];

    public void Validate()
    {
        if (Format != CurrentFormat || Entries is null || Entries.Length > 65536 ||
            Entries.Select(entry => entry?.Cue).Distinct(StringComparer.Ordinal).Count() != Entries.Length)
            throw new InvalidDataException("Invalid native finite audio catalogue.");
        foreach (var entry in Entries)
        {
            if (entry is null || entry.SourceFrames is < 1 or > 36000 ||
                entry.Cues is not { Length: > 0 } || entry.Cues.Length > 65536 ||
                entry.Cues.Any(cue => cue is null || cue.Frame < 0 || cue.Frame >= entry.SourceFrames ||
                    cue.Command is < 0 or > 255) ||
                !entry.Cues.Select(cue => cue.Frame).SequenceEqual(entry.Cues.Select(cue => cue.Frame).Order()) ||
                entry.PcmFrames is < 1 or > PcAudioBank.SampleRate * 600 ||
                entry.PcmFrames < (long)entry.SourceFrames * PcAudioBank.SampleRate / 60 ||
                entry.NonzeroEnd < 0 || entry.NonzeroEnd > entry.PcmFrames ||
                entry.PcmSha256 is not { Length: 64 } || !entry.PcmSha256.All(Uri.IsHexDigit) ||
                entry.Cue != PcBattleAudioPlayback.Key(entry.SourceFrames, entry.Cues))
                throw new InvalidDataException("Invalid native finite phrase metadata.");
        }
    }

    public PcNativeFiniteAudioEntry? Find(int frames, IReadOnlyList<PcMotionCue> cues)
    {
        if (cues.Count == 0) return null;
        var exact = PcBattleAudioPlayback.Key(frames, cues);
        return Entries.FirstOrDefault(entry => entry.Cue == exact) ??
            Entries.Where(entry => entry.CueOnlyReuse && entry.Cues.SequenceEqual(cues))
                .OrderByDescending(entry => entry.PcmFrames).ThenBy(entry => entry.Cue, StringComparer.Ordinal)
                .FirstOrDefault();
    }

    public PcNativeFiniteAudioEntry Resolve(PcNativeFiniteAudioPlayback playback)
    {
        var entry = Entries.SingleOrDefault(entry => entry.Cue == playback.Cue);
        if (entry is null || Select(entry) != playback)
            throw new InvalidDataException("Saved native finite audio metadata changed.");
        return entry;
    }

    public static PcNativeFiniteAudioPlayback Select(PcNativeFiniteAudioEntry entry)
        => new(entry.Cue, entry.PcmFrames, entry.NonzeroEnd, entry.PcmSha256.ToUpperInvariant());

    public static int EndFrame(PcNativeFiniteAudioPlayback audio)
        => checked((int)(((long)audio.PcmFrames * 60 + PcAudioBank.SampleRate - 1) / PcAudioBank.SampleRate));

    public static bool HasAudibleRelease(PcNativeFiniteAudioPlayback audio, int movieFrames)
        => audio.NonzeroEnd > (long)movieFrames * PcAudioBank.SampleRate / 60;

    public static string Availability(PcAudioBank bank, PcNativeFiniteAudioPlayback audio)
    {
        if (!bank.Contains(audio.Cue)) return "UnavailableCue";
        var clip = bank.Clip(audio.Cue);
        if (clip.LoopStart is not null || clip.LoopEnd is not null || clip.Frames != audio.PcmFrames ||
            !bank.Checksum(audio.Cue).Equals(audio.PcmSha256, StringComparison.OrdinalIgnoreCase))
            return "UnavailableFiniteClock";
        return "Available";
    }

    public static void ValidateBank(PcGameData data, PcAudioBank bank)
        => ValidateBank(data, bank, validateSamples: true);

    public static void ValidateBank(PcGameData data, PcAudioBank bank, bool validateSamples)
    {
        if (data.NativeFiniteAudio is not { } catalogue) return;
        foreach (var entry in catalogue.Entries)
        {
            if (Availability(bank, Select(entry)) != "Available")
                throw new InvalidDataException("Native finite audio catalogue and PCM bank differ.");
            // Deferred startup registers this invariant without expanding PCM.
            // The first Samples access checks it before publishing the buffer.
            bank.ValidateReleaseBoundary(entry.Cue, entry.NonzeroEnd, validateSamples);
        }
    }
}

public sealed class PcNativeFiniteAudioRelease
{
    public PcNativeFiniteAudioPlayback Audio { get; set; } = null!;
    public int MovieFrames { get; set; }
    public int Frame { get; set; }
}

public sealed partial class PcSave
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<PcNativeFiniteAudioRelease>? NativeFiniteAudioReleases { get; set; }
}
