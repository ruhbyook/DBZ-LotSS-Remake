namespace DbzLotss.RemakeRuntime;

public sealed class PcHumanTrainingAudio
{
    public long FromClock { get; set; }
    public int ClockParity { get; set; }
    public int LastCommand { get; set; }
    public List<int> Pending { get; set; }=[];
    public List<PcHumanTrainingAudioEvent> Events { get; set; }=[];
    public static string PhraseCue(int phase,int parity,int? confirmation=null)=>$"training-phrase-{phase}-{parity}"+(confirmation is{} frame?$"-confirm-{frame}":"");
    public static int Prefix(PcHumanTrainingData data,int phase)=>phase>0&&data.Phases[phase-1].TransitionImpacts.Length!=0?data.Phases[phase-1].Transition.Length:0;
    public static void ValidateBank(PcGameData data,PcAudioBank bank)
    {
        if(data.HumanTraining is not{NativeImpactSounds:true} training)return;
        for(var phase=0;phase<4;phase++)for(var parity=0;parity<2;parity++)
        {
            var id=PhraseCue(phase,parity);if(!bank.Contains(id))throw new InvalidDataException("This PC build needs its matching training PCM phrases.");
            var first=training.Phases[phase].TextDelay+training.Phases[phase].Text[0].Length+Prefix(training,phase);
            var limit=((long)bank.Clip(id).Frames*60+PcAudioBank.SampleRate-1)/PcAudioBank.SampleRate;
            for(var frame=first;frame<limit;frame++)if(!bank.Contains(PhraseCue(phase,parity,frame)))throw new InvalidDataException("Incomplete interactive training PCM phrases.");
        }
    }
    public static string Cue(int command)=>command switch{2=>"menu-open-2",28=>"training-impact-1C",29=>"training-impact-1D",_=>throw new ArgumentOutOfRangeException(nameof(command))};
}
public sealed record PcHumanTrainingAudioEvent(long Clock,int Command);

public sealed partial class PcSession
{
    private static void RepairHumanTrainingAudio(PcGameData data,PcSave state)
    {
        if(data.HumanTraining is not{NativeImpactSounds:true}||state.Story is not{Stage:PcStoryStage.RaditzAftermath,Scene:{Kind:PcEarlySceneKind.HumanTraining,HumanTraining:{} n}}||n.Audio is not null)return;
        // Earlier visual-only saves had no impact voices to restore. Retain
        // their existing acknowledgement tail and start future native requests.
        n.Audio=new(){FromClock=n.Clock,ClockParity=(int)((state.Ticks-n.Clock)&1)};
        if(n.LastConfirmationClock is{} at)n.Audio.Events.Add(new(at,2));
    }
    private void RequestHumanTrainingSound(PcHumanTrainingPlayback n,int command)
    {
        if(n.Audio is{} audio&&audio.Pending.Count<8)audio.Pending.Add(command);
    }
    private void TickHumanTrainingAudio(PcHumanTrainingPlayback n)
    {
        if(n.Audio is not{} audio)return;
        var phase=Data.HumanTraining!.Phases[n.Phase];
        var cues=n.Transition is{} transition?phase.TransitionImpacts.Where(c=>c.Frame==transition):phase.Impacts.Where(c=>c.Frame==n.Age);
        foreach(var cue in cues)RequestHumanTrainingSound(n,cue.ClockDependent?28+(int)((n.Clock+audio.ClockParity)&1):cue.Command);
        var command=audio.Pending.Count==0?0:audio.Pending[0];
        // A repeated request needs the intervening release edge. This small
        // game-event queue neither runs nor retains a sound driver/processor.
        if(command==audio.LastCommand){if(command!=0)audio.LastCommand=0;return;}
        audio.LastCommand=command;
        if(audio.Pending.Count!=0)audio.Pending.RemoveAt(0);
        if(command!=0)audio.Events.Add(new(n.Clock,command));
    }
    private static void ValidateHumanTrainingAudio(PcGameData data,PcHumanTrainingPlayback n)
    {
        if(data.HumanTraining!.NativeImpactSounds!=(n.Audio is not null))throw new InvalidDataException("Missing or unexpected native training audio owner.");
        if(n.Audio is not{} a)return;
        if(a.FromClock<0||a.FromClock>n.Clock||a.ClockParity is <0 or >1||a.LastCommand is not(0 or 2 or 28 or 29)||a.Pending.Count>8||a.Pending.Any(c=>c is not(2 or 28 or 29))||a.Events.Count>28||a.Events.Any(e=>e is null||e.Clock<0||e.Clock>n.Clock||e.Command is not(2 or 28 or 29))||!a.Events.Select(e=>e.Clock).SequenceEqual(a.Events.Select(e=>e.Clock).Distinct().Order())||a.Events.Count(e=>e.Command==2)>n.Confirmations)throw new InvalidDataException("Invalid saved native training audio.");
    }
}
