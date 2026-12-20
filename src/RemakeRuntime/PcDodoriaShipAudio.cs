namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSession
{
    // Scene04 mouth beam, independently observed at the original 2141 queue.
    public static IReadOnlyList<PcMotionCue> DodoriaShipBeamCues { get; }=Array.AsReadOnly(new[]{new PcMotionCue(0,128),new(66,46),new(126,174),new(134,49)});
    private PcNativeEffectAudioHistory? DodoriaBeamAudioHistory=>State.Story?.Dodoria?.BeamAudio;
    private void EnsureDodoriaBeamAudio()
    {
        if(State.Story?.Dodoria is not{} n)return;
        if(n.Phase!=PcNamekDodoriaPhase.Beam){n.BeamAudio=null;return;}
        if(Data.NativeEffectAudio is null)return;
        if(n.BeamAudio is null)
        {
            State.FieldFlightAudio=null;State.NativeEffectAudioHistory=null;State.AudioPlayback=null;
            n.BeamAudio=new();n.BeamAudio.Runs.Add(VillageAudioRun(0,Data.NamekDodoria.BeamFrames.Length,DodoriaShipBeamCues,true));
        }
        n.BeamAudio.Frame=n.Timer;
    }
    private void SyncDodoriaFieldAudioClock(bool returned=false,bool enqueue=false)
    {
        if(State.Story?.Dodoria is not{} n||State.FieldFlightAudio is not{Music:"music-0-0C"} owner)return;
        var frame=n.Phase switch
        {
            PcNamekDodoriaPhase.FieldFade=>n.Timer,
            PcNamekDodoriaPhase.Explosions=>33+n.Timer+(enqueue?1:0),
            PcNamekDodoriaPhase.Dialogue when returned&&State.Story.Scene!.Frames==389=>161,
            _=>-1
        };
        // Catch-up story ticks must retain eight-frame sound spacing even
        // when several pictures are processed in one host update.
        if(frame>=0)owner.History.Frame=frame;
    }
    private static void ValidateDodoriaBeamAudio(PcGameData data,PcNamekDodoriaState n)
    {
        if(n.BeamAudio is not{} h)return;
        if(n.Phase!=PcNamekDodoriaPhase.Beam||h.Frame!=n.Timer||h.Runs.Count!=1||h.Runs[0].StartFrame!=0||h.Runs[0].MovieFrames!=data.NamekDodoria.BeamFrames.Length||!h.Runs[0].Cues.SequenceEqual(DodoriaShipBeamCues))
            throw new InvalidDataException("Invalid Dodoria beam sound clock.");
        h.Validate(data.NativeEffectAudio,data.BattleEffectAudio,data.BattleEffectAudioByMusic);
    }
}
