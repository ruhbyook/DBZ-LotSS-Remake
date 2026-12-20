using System.Text.Json;
using System.Text.Json.Serialization;

namespace DbzLotss.RemakeRuntime;

// Converted wind components and their source request queue. No sound program
// or emulated audio machine is used by the player.
public sealed class PcFieldFlightAudioState
{
    public string Music { get; set; } = "";
    public PcNativeEffectAudioHistory History { get; set; } = new();
}

public sealed partial class PcSave
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PcFieldFlightAudioState? FieldFlightAudio { get; set; }
}

public sealed partial class PcSession
{
    internal PcNativeEffectAudioHistory? ActiveNativeAudioHistory =>
        State.FieldFlightAudio is { } owner && owner.Music == PcAudioCues.ForSession(this)
            ? owner.History : DodoriaBeamAudioHistory ?? VillageAudioHistory ?? State.NativeEffectAudioHistory;
    internal bool FieldAudioActive => State.FieldFlightAudio is { } owner &&
        owner.Music == PcAudioCues.ForSession(this);

    private void RequestFieldFlightAudio(params int[] commands)
    {
        var music = PcAudioCues.ForSession(this);
        if (music is null || Data.FieldFlightAudioByMusic?.GetValueOrDefault(music) is not { } data) return;
        if (commands.Any(command => !data.Commands.Any(definition => definition.Command == command))) return;
        // Program0 replaces any previous program2 sound owner. A successful
        // takeoff/landing requests reset80 before its transition starts.
        State.NativeEffectAudioHistory = null;
        if (State.FieldFlightAudio is not { } owner || owner.Music != music || commands.Contains(128))
            State.FieldFlightAudio = new() { Music = music };
        SyncDodoriaFieldAudioClock(enqueue:true);
        var history = State.FieldFlightAudio.History;
        var selected = commands.Distinct().Select(command => data.Commands.Single(row => row.Command == command)).ToArray();
        var definitions = JsonSerializer.Deserialize<PcNativeEffectAudioCommand[]>(JsonSerializer.SerializeToUtf8Bytes(selected))!;
        history.Runs.Add(new(history.Frame, 1, commands.Select(command => new PcMotionCue(0, command)).ToArray(), definitions, true));
    }

    private void TickFieldFlightAudio()
    {
        if (State.FieldFlightAudio is not { } owner) return;
        if (PcAudioCues.ForSession(this) != owner.Music) { State.FieldFlightAudio = null; return; }
        owner.History.Frame = checked(owner.History.Frame + 1);
        if (EffectAudioPlan(owner.History).RoutingEndSample is { } end &&
            PcNativeEffectAudioPlan.SampleAt(owner.History.Frame) >= end + PcAudioBank.SampleRate / 2)
            State.FieldFlightAudio = null;
    }

    private static void ValidateFieldFlightAudio(PcGameData data, PcSave state)
    {
        if (state.FieldFlightAudio is not { } owner) return;
        if (string.IsNullOrEmpty(owner.Music) || owner.History is null ||
            data.FieldFlightAudioByMusic?.GetValueOrDefault(owner.Music) is not { } profile ||
            state.NativeEffectAudioHistory is not null)
            throw new InvalidDataException("Invalid saved field sound owner.");
        owner.History.Validate(profile);
    }
}
