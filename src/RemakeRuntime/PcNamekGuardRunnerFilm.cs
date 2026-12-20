namespace DbzLotss.RemakeRuntime;

public sealed class PcNamekGuardRunnerFilmData
{
    public int[] Frames {get;set;}=[];
    public byte[] Clock {get;set;}=[];
    public byte[] Counter {get;set;}=[];
    public byte[] Brightness {get;set;}=[];
    public byte[] LivePose {get;set;}=[];
    public PcNamekReturnPause[] Pauses {get;set;}=[];
    public Dictionary<int,int[]> WaitingFrames {get;set;}=[];
    public Dictionary<int,int> WaitingLoopStarts {get;set;}=[];
    public int MusicStartFrame {get;set;}=49;
    internal void Validate(int pictureCount)
    {
        if(Frames.Length!=287||Frames.Any(i=>i<0||i>=pictureCount)||Clock.Length!=287||Counter.Length!=287||Brightness.Length!=287||LivePose.Length!=287||
            Clock.Any(v=>v>3)||Counter.Any(v=>v>4)||Brightness.Any(v=>v>15)||LivePose.Any(v=>v>1)||MusicStartFrame!=49||
            Pauses.Length!=2||!Pauses.Select(p=>p.Frame).SequenceEqual(new[]{229,264})||Pauses.Any(p=>p.ResumeFrame!=p.Frame+1)||
            !WaitingFrames.Keys.Order().SequenceEqual(Pauses.Select(p=>p.Frame))||!WaitingLoopStarts.Keys.Order().SequenceEqual(WaitingFrames.Keys.Order())||
            WaitingFrames.Any(p=>p.Value is not{Length:>=64 and<=128}||p.Value.Any(i=>i<0||i>=pictureCount)||WaitingLoopStarts[p.Key]<0||p.Value.Length-WaitingLoopStarts[p.Key]!=64))
            throw new InvalidDataException("Invalid complete third-form encounter entrance.");
    }
}
public sealed partial class PcSession
{
    private bool GuardRunnerEntryConfirmation=>State.Story?.Guards is{RunnerEntryFrame:{} frame}&&
        Data.NamekGuardCinematic!.FullFilm!.Runner!.Pauses.Any(p=>p.Frame==frame);
    private bool GuardRunnerEntryNeedsTicks=>State.Story?.Guards?.RunnerEntryFrame is not null&&!GuardRunnerEntryConfirmation;
    private bool TryBeginGuardRunnerEntry()
    {
        if(Data.NamekGuardCinematic?.FullFilm?.Runner is null)return false;
        var guard=State.Story!.Guards!;guard.CinematicFrame=null;guard.FullMovie=false;guard.CinematicWaitTicks=0;
        guard.Phase=PcNamekGuardPhase.RunnerEntry;guard.RunnerEntryFrame=0;guard.RunnerWaitTicks=0;return true;
    }
    private bool TickGuardRunnerEntry()
    {
        if(State.Story?.Guards is not{RunnerEntryFrame:{} frame} guard)return false;
        if(GuardRunnerEntryConfirmation)throw new InvalidOperationException("The third-form introduction waits for its real acknowledgement.");
        var film=Data.NamekGuardCinematic!.FullFilm!.Runner!;AdvanceGuardFilmClock(film.Clock[frame],film.Counter[frame]);
        if(frame+1<film.Frames.Length)guard.RunnerEntryFrame=frame+1;
        else{guard.RunnerEntryFrame=null;guard.RunnerWaitTicks=0;BeginGuardRunner();}
        return true;
    }
    private void ConfirmGuardRunnerEntry()
    {
        var guard=State.Story!.Guards!;var frame=guard.RunnerEntryFrame!.Value;var film=Data.NamekGuardCinematic!.FullFilm!.Runner!;
        AdvanceGuardFilmClock(film.Clock[frame],film.Counter[frame]);guard.RunnerEntryFrame=film.Pauses.Single(p=>p.Frame==frame).ResumeFrame;guard.RunnerWaitTicks=0;
    }
    private byte[]? RenderGuardRunnerEntry()
    {
        if(State.Story?.Guards is not{RunnerEntryFrame:{} frame} guard)return null;
        var film=Data.NamekGuardCinematic!.FullFilm!;var runner=film.Runner!;var picture=runner.Frames[frame];
        if(GuardRunnerEntryConfirmation)
        {var waits=runner.WaitingFrames[frame];var loop=runner.WaitingLoopStarts[frame];var tick=guard.RunnerWaitTicks;picture=waits[tick<waits.Length?(int)tick:loop+(int)((tick-loop)%(waits.Length-loop))];}
        var result=film.Pictures[picture].ToArray();
        if(runner.LivePose[frame]==0)return result;
        ApplyGuardExitPose(result,runner.Brightness[frame]);
        return result;
    }
    private static void ValidateGuardRunnerEntry(PcSave save,PcGameData data)
    {
        var guard=save.Story!.Guards!;var film=data.NamekGuardCinematic?.FullFilm?.Runner;
        if(guard.RunnerEntryFrame is{} frame&&(film is null||guard.Phase!=PcNamekGuardPhase.RunnerEntry||frame<0||frame>=film.Frames.Length)||
            guard.Phase==PcNamekGuardPhase.RunnerEntry&&guard.RunnerEntryFrame is null||guard.RunnerWaitTicks<0||guard.RunnerWaitTicks>save.Ticks||
            guard.RunnerEntryFrame is null&&guard.RunnerWaitTicks!=0||
            guard.RunnerWaitTicks!=0&&!film!.Pauses.Any(p=>p.Frame==guard.RunnerEntryFrame))
            throw new InvalidDataException("Invalid retained third-form introduction.");
    }
}
