using System.Text.Json;

namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSession
{
    private PcNativeEffectAudioHistory? nativeEffectHistoryOwner;
    private int nativeEffectHistoryRuns;
    private PcNativeEffectAudioPlan? nativeEffectHistoryPlan;

    private PcNativeEffectAudioPlan EffectAudioPlan(PcNativeEffectAudioHistory history)
    {
        if (!ReferenceEquals(history, nativeEffectHistoryOwner) || history.Runs.Count != nativeEffectHistoryRuns)
        {
            nativeEffectHistoryOwner = history;
            nativeEffectHistoryRuns = history.Runs.Count;
            nativeEffectHistoryPlan = history.Plan(ReferenceEquals(State.FieldFlightAudio?.History, history) ? 0 : 2);
        }
        return nativeEffectHistoryPlan!;
    }

    internal PcNativeEffectAudioPlan? NativeEffectAudioPlan()
        => ActiveNativeAudioHistory is { } history ? EffectAudioPlan(history) : null;

    private int? BeginNativeEffectAudio(PcNativeSelectedSkillMovie movie)
    {
        if (Data.NativeEffectAudio is not { } data || movie.Cues.Count == 0 ||
            movie.Cues.Any(cue => cue.Command != 0 && !data.Commands.Any(command => command.Command == cue.Command)))
            return null;
        return RegisterNativeEffectAudio(movie.Frames, movie.Cues, emitParts: true);
    }

    private int RegisterNativeEffectAudio(int movieFrames, IReadOnlyList<PcMotionCue> cues, bool emitParts)
    {
        State.FieldFlightAudio = null;
        var history = State.NativeEffectAudioHistory ??= new();
        // The original score initializes a different instrument table for
        // these effects. Select its converted PCM only for new battle runs.
        // A live saved definition keeps its samples until that history ends.
        var music = PcAudioCues.ForSession(this);
        var data = music is not null && Data.BattleEffectAudioByMusic?.GetValueOrDefault(music) is { } profile
            ? profile : music == "music-2-01" ? Data.BattleEffectAudio ?? Data.NativeEffectAudio!
            : Data.NativeEffectAudio!;
        var commands = cues.Select(cue => cue.Command).Distinct().ToHashSet();
        // Own arrays independently of content and the private frame player.
        // Snapshot this request's current score context. Earlier runs retain
        // their own definitions instead of lending old instruments to new calls.
        var selected = data.Commands.Where(command => commands.Contains(command.Command)).ToArray();
        var definitions = JsonSerializer.Deserialize<PcNativeEffectAudioCommand[]>(JsonSerializer.SerializeToUtf8Bytes(selected))!;
        var index = history.Runs.Count;
        history.Runs.Add(new(history.Frame, movieFrames, cues.ToArray(), definitions, emitParts));
        return index;
    }

    private void ObserveNativeEffectAudioControls(PcBattlePresentation presentation)
    {
        if (Data.NativeEffectAudio is null || presentation.NativeSkill?.ComponentAudioRun is not null ||
            presentation.SuperSaiyanScene is not null) return;
        IReadOnlyList<PcMotionCue>? cues = null;
        if (presentation.NativeSkill is not null) cues = ActiveNativeSelectedSkill()?.Cues;
        else if (Data.BattleArtwork?.Skills is { } skills && presentation.SkillClip is { } skill)
            cues = skills.Clips[skill].Motion.Cues;
        else if (Data.BattleArtwork?.Motion is { } motion && presentation.MotionClip is { } physical)
            cues = motion.Clips[physical].Cues;
        else if (presentation.SuperSaiyanTrack is { } super && Data.SuperSaiyan is { } scenes)
            cues = Data.BattleArtwork!.Skills!.Clips[scenes.Tracks[super].Clip].Motion.Cues;
        if (cues is { Count: > 0 } && (State.NativeEffectAudioHistory is not null || cues.Any(cue => cue.Command == 15)))
            RegisterNativeEffectAudio(presentation.Frames, cues, emitParts: false);
    }

    private void TickNativeEffectAudio()
    {
        if (State.NativeEffectAudioHistory is not { } history) return;
        history.Frame = checked(history.Frame + 1);
        if (State.Battle?.Presentation?.NativeSkill?.ComponentAudioRun is not null) return;
        if (EffectAudioPlan(history).RoutingEndSample is { } end && PcNativeEffectAudioPlan.SampleAt(history.Frame) >= end)
            State.NativeEffectAudioHistory = null;
    }

    private static void ValidateNativeEffectAudio(PcGameData data, PcSave state)
    {
        ValidateFieldFlightAudio(data, state);
        var history = state.NativeEffectAudioHistory;
        history?.Validate(data.NativeEffectAudio, data.BattleEffectAudio, data.BattleEffectAudioByMusic);
        if (state.Battle?.Presentation?.NativeSkill is not { ComponentAudioRun: { } index } saved) return;
        if (saved.Audio is not null || saved.ReleaseClip is not null || history is null ||
            (uint)index >= history.Runs.Count || !history.Runs[index].EmitParts ||
            history.Runs[index].MovieFrames != saved.Frames ||
            PcBattleAudioPlayback.Key(saved.Frames, history.Runs[index].Cues) != saved.CueKey)
            throw new InvalidDataException("Saved component playback lost its historical schedule.");
    }

    private static void ValidateNativeEffectAudioAssociation(PcSave state, PcNativeSelectedSkillMovie movie,
        PcNativeSelectedSkillPlayback saved)
    {
        if (saved.ComponentAudioRun is not { } index) return;
        var history = state.NativeEffectAudioHistory ?? throw new InvalidDataException("Missing saved component history.");
        if ((uint)index >= history.Runs.Count || !history.Runs[index].Cues.SequenceEqual(movie.Cues))
            throw new InvalidDataException("Saved component requests differ from the native movie.");
    }
}
