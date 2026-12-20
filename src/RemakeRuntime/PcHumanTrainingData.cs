namespace DbzLotss.RemakeRuntime;

public sealed class PcHumanTrainingData
{
    public bool NativeImpactSounds { get; set; }
    public PcHumanTrainingPhaseData[] Phases { get; set; }=[];
}
public sealed class PcHumanTrainingPhaseData
{
    public int Message { get; set; }
    public int TextDelay { get; set; }
    public string[] Motion { get; set; }=[];
    public string[] LeadHud { get; set; }=[];
    public PcHumanTrainingTextFrame[][] Text { get; set; }=[];
    public bool[][] HudRefresh { get; set; }=new bool[5][];
    public string[][] ReadyText { get; set; }=new string[5][];
    public int[] ArrowPixels { get; set; }=[];
    public string[] ReadyHud { get; set; }=new string[5];
    public string[] Idle { get; set; }=[];
    public string[] Close { get; set; }=[];
    public string[] Transition { get; set; }=[];
    public PcHumanTrainingImpactCue[] TransitionImpacts { get; set; }=[];
    public PcHumanTrainingImpactCue[] Impacts { get; set; }=[];
    public PcMotionCue[] Sounds { get; set; }=[];
    public PcMotionCue[][] SoundsBySpeed { get; set; }=new PcMotionCue[5][];
    public string? AudioCue { get; set; }
}
public sealed record PcHumanTrainingImpactCue(int Frame,int Command,bool ClockDependent);
public sealed record PcHumanTrainingTextFrame(string Image,int Progress);
public sealed class PcHumanTrainingPlayback
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcHumanTrainingAudio? Audio { get; set; }
    public int Phase { get; set; }
    public int Motion { get; set; }
    public int Text { get; set; }
    public int TextSpeed { get; set; }
    public int ReadyFrame { get; set; }
    public bool HudClosed { get; set; }
    public bool TextSettled { get; set; }
    public bool Fast { get; set; }
    public int? Closing { get; set; }
    public int? Transition { get; set; }
    public long? LastConfirmationClock { get; set; }
    public int Confirmations { get; set; }
    public long Age { get; set; }
    public bool ArrowSet { get; set; }
    public bool ArrowPendingSet { get; set; }
    public bool Arrow { get; set; }
    public bool ArrowPending { get; set; }
    public long Clock { get; set; }
}
