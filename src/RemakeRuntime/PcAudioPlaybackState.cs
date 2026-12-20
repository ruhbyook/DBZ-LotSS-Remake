using System.Text.Json.Serialization;

namespace DbzLotss.RemakeRuntime;

public sealed record PcAudioVoiceState(string Cue, string Sha256, int Position,
    double Fraction, int? HoldAt, int? EndAt, string? Owner);

public sealed record PcAudioEchoState(string? Cue, double[] Left, double[] Right,
    double[] HistoryLeft, double[] HistoryRight, int Cursor, int HistoryCursor)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool FieldSound { get; init; }
}

public sealed record PcAudioControlledVoiceState(PcAudioVoiceState? Active, long ActiveStart,
    PcAudioVoiceState? Pending, long PendingStart, long ClaimSample, bool HasPending);

// Presentation-only PCM positions and delay buffers. Player preferences stay
// with the current installation when a save is loaded.
public sealed record PcAudioPlaybackState(PcAudioVoiceState? Music,
    PcAudioVoiceState[] Effects, long? NativePosition, double NativeFraction,
    PcAudioEchoState Echo, PcAudioEchoState RemovedMusicEcho,
    long LastDispatch, long? ClaimAt, long? KeyOffAt, long? ReleaseAt,
    bool MusicSuppressed, PcAudioControlledVoiceState[] ControlledVoices,
    int FriezaGainSample, int FriezaGainStep, bool FriezaGainActive)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PcMusic6PlaybackState? Music6 { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PcMusic6PlaybackState? Music7 { get; init; }
}

public sealed record PcMusic6PlaybackState(string Cue, string Sha256, bool Suppressed,
    PcAudioEchoState RemovedEcho);

public sealed partial class PcSave
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PcAudioPlaybackState? AudioPlayback { get; set; }
}
