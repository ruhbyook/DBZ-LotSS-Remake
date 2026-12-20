namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSession
{
    private static PcNativeFiniteAudioPlayback? NativeFiniteAudio(PcGameData data,
        PcNativeSelectedSkillMovie movie)
    {
        var entry = data.NativeFiniteAudio?.Find(movie.Frames, movie.Cues);
        return entry is null ? null : PcNativeFiniteAudioData.Select(entry);
    }

    private static void ValidateNativeFiniteAudio(PcGameData data,
        PcNativeSelectedSkillMovie movie, PcNativeSelectedSkillPlayback saved)
    {
        if (saved.Audio is not { } playback) return;
        if (saved.ReleaseClip is not null || data.NativeFiniteAudio is not { } catalogue)
            throw new InvalidDataException("Ambiguous saved native audio owner.");
        var entry = catalogue.Resolve(playback);
        if (!entry.Cues.SequenceEqual(movie.Cues) ||
            entry.Cue != movie.CueKey && !entry.CueOnlyReuse)
            throw new InvalidDataException("Saved native finite audio request stream differs.");
    }

    private void BeginNativeFiniteAudioRelease(PcBattlePresentation presentation)
    {
        if (presentation.NativeSkill?.Audio is not { } audio ||
            !PcNativeFiniteAudioData.HasAudibleRelease(audio, presentation.Frames)) return;
        (State.NativeFiniteAudioReleases ??= []).Add(new()
        {
            Audio = audio, MovieFrames = presentation.Frames, Frame = presentation.Frames
        });
    }

    private void TickNativeFiniteAudioReleases()
    {
        if (State.NativeFiniteAudioReleases is not { } releases) return;
        foreach (var release in releases) release.Frame++;
        releases.RemoveAll(release => release.Frame >= PcNativeFiniteAudioData.EndFrame(release.Audio));
        if (releases.Count == 0) State.NativeFiniteAudioReleases = null;
    }

    private static void ValidateNativeFiniteAudioReleases(PcGameData data, PcSave state)
    {
        if (state.NativeFiniteAudioReleases is not { } releases) return;
        if (releases.Count == 0 || data.NativeFiniteAudio is not { } catalogue)
            throw new InvalidDataException("Orphaned native finite audio release.");
        foreach (var release in releases)
        {
            if (release?.Audio is not { } audio || release.MovieFrames is < 1 or > NativeSelectedPreparationFrames)
                throw new InvalidDataException("Invalid native finite audio release.");
            var entry = catalogue.Resolve(audio);
            if (entry.Cues.Any(cue => cue.Frame >= release.MovieFrames) ||
                !PcNativeFiniteAudioData.HasAudibleRelease(audio, release.MovieFrames) ||
                release.Frame < release.MovieFrames || release.Frame >= PcNativeFiniteAudioData.EndFrame(audio))
                throw new InvalidDataException("Saved native finite audio release clock differs.");
        }
    }
}

public sealed partial class PcBattleAudioPlayback
{
    private readonly HashSet<PcNativeFiniteAudioRelease> nativeFiniteReleases = [];

    private void SynchronizeNativeFiniteAudioReleases(PcSession game)
    {
        var releases = game.State.NativeFiniteAudioReleases;
        foreach (var previous in nativeFiniteReleases.Where(previous => releases?.Contains(previous) != true).ToArray())
        {
            mixer.StopOwnedEffect(previous);
            nativeFiniteReleases.Remove(previous);
        }
        if (releases is null) return;
        foreach (var release in releases)
        {
            if (!nativeFiniteReleases.Add(release)) continue;
            if (PcNativeFiniteAudioData.Availability(bank, release.Audio) != "Available") continue;
            var promoted = owner is PcBattlePresentation prior && prior.Frame == prior.Frames &&
                prior.NativeSkill?.Audio == release.Audio &&
                mixer.TransferEffectOwner(prior, release);
            if (!promoted)
                mixer.PlayOwnedEffect(release.Audio.Cue,
                    checked((int)((long)release.Frame * PcAudioBank.SampleRate / 60)), release);
        }
    }
}
