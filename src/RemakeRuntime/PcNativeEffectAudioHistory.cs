using System.Text.Json.Serialization;

namespace DbzLotss.RemakeRuntime;

public sealed record PcNativeEffectAudioRun(long StartFrame, int MovieFrames,
    PcMotionCue[] Cues, PcNativeEffectAudioCommand[] Definitions, bool EmitParts);

// A bounded-by-live-audio history. Finished episodes disappear after their final
// PCM sample. Definitions are copied into the save so additive bank expansion
// cannot change an already selected sound schedule.
public sealed class PcNativeEffectAudioHistory
{
    public long Frame { get; set; }
    public List<PcNativeEffectAudioRun> Runs { get; set; } = [];

    public PcNativeEffectAudioPlan Plan(int bank = 2)
    {
        var definitions = new Dictionary<int, PcNativeEffectAudioCommand>();
        var requests = new List<PcNativeEffectAudioRequest>();
        var catalogues = new Dictionary<int, PcNativeEffectAudioData>();
        for (var owner = 0; owner < Runs.Count; owner++)
        {
            var run = Runs[owner];
            // A score change can coexist with an older still-playing effect.
            // Each run retains its own converted instruments; the shared port
            // queue and voice interruptions still span all runs.
            foreach (var definition in run.Definitions) definitions.TryAdd(definition.Command, definition);
            catalogues.Add(owner, new() { Bank = bank, Commands = run.Definitions });
            requests.AddRange(run.Cues.Select(cue => new PcNativeEffectAudioRequest(
                checked(run.StartFrame + cue.Frame), cue.Command, owner) { EmitParts = run.EmitParts }));
        }
        return PcNativeEffectAudioPlan.Build(new() { Bank = bank, Commands = definitions.Values.ToArray() },
            requests.OrderBy(request => request.Frame).ToArray(), catalogues);
    }

    public void Validate(PcNativeEffectAudioData? data, PcNativeEffectAudioData? battleData = null,
        IReadOnlyDictionary<string, PcNativeEffectAudioData>? scoreProfiles = null)
    {
        if (Frame < 0 || Frame > long.MaxValue / PcAudioBank.SampleRate - int.MaxValue || Runs is null || Runs.Count == 0 || data is null)
            throw new InvalidDataException("Invalid saved component history.");
        data.Validate();
        battleData?.Validate();
        if (scoreProfiles is not null)
            PcNativeEffectAudioData.ValidateProfiles(new() { NativeEffectAudio = data,
                BattleEffectAudioByMusic = scoreProfiles.ToDictionary(pair => pair.Key, pair => pair.Value) });
        long previous = 0;
        foreach (var run in Runs)
        {
            if (run is null || run.StartFrame < previous || run.StartFrame > Frame || run.MovieFrames < 1 ||
                run.Cues is null || run.Definitions is null || run.Cues.Any(cue => cue is null ||
                    cue.Frame < 0 || cue.Frame >= run.MovieFrames || cue.Command is < 0 or > 255) ||
                !run.Cues.Select(cue => cue.Frame).SequenceEqual(run.Cues.Select(cue => cue.Frame).Order()))
                throw new InvalidDataException("Invalid saved component schedule.");
            previous = run.StartFrame;
            var selected = new PcNativeEffectAudioData { Bank = data.Bank, Commands = run.Definitions };
            selected.Validate();
            foreach (var definition in run.Definitions)
            {
                var current = data.Commands.SingleOrDefault(command => command.Command == definition.Command);
                var battle = battleData?.Commands.SingleOrDefault(command => command.Command == definition.Command);
                if ((current is null || !PcNativeEffectAudioData.Equal(current, definition)) &&
                    (battle is null || !PcNativeEffectAudioData.Equal(battle, definition)) &&
                    !(scoreProfiles?.Values.Any(profile => profile.Commands.Any(command =>
                        PcNativeEffectAudioData.Equal(command, definition))) ?? false))
                    throw new InvalidDataException("Saved component definition was not retained.");
            }
            if (run.EmitParts && run.Cues.Any(cue => cue.Command != 0 &&
                !run.Definitions.Any(definition => definition.Command == cue.Command)))
                throw new InvalidDataException("A saved audible component schedule has missing commands.");
        }
        _ = Plan(data.Bank);
    }
}

public sealed partial class PcSave
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PcNativeEffectAudioHistory? NativeEffectAudioHistory { get; set; }
}
