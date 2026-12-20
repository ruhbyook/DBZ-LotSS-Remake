namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSession
{
    private bool GuardCinematicActive=>State.Story?.Guards is{Phase:PcNamekGuardPhase.Cinematic,CinematicFrame:not null};
    private bool GuardCinematicConfirmation=>GuardRunnerEntryConfirmation||GuardCinematicActive&&GuardCinematicPauses.Any(p=>p.Frame==State.Story!.Guards!.CinematicFrame);
    private PcNamekReturnPause[] GuardCinematicPauses=>State.Story!.Guards!.FullMovie?Data.NamekGuardCinematic!.FullFilm!.Pauses:Data.NamekGuardCinematic!.Pauses;
    private bool GuardCinematicNeedsTicks=>GuardCinematicActive&&!GuardCinematicConfirmation;
    private bool BeginGuardCinematic()
    {
        if(Data.NamekGuardCinematic is null)return false;
        var guard=State.Story!.Guards!;guard.Preview=null;guard.CinematicFrame=0;guard.Phase=PcNamekGuardPhase.Cinematic;guard.CinematicWaitTicks=0;guard.FullMovie=Data.NamekGuardCinematic.FullFilm is not null;
        if(guard.FullMovie){var film=Data.NamekGuardCinematic.FullFilm!;AdvanceGuardFilmClock(film.MovieClock,film.MovieCounter);}return true;
    }
    private void ConfirmGuardCinematic()
    {
        if(!GuardCinematicConfirmation)throw new InvalidOperationException("No guard cinematic page is waiting.");
        if(GuardRunnerEntryConfirmation){ConfirmGuardRunnerEntry();return;}
        var guard=State.Story!.Guards!;
        if(guard.FullMovie){var film=Data.NamekGuardCinematic!.FullFilm!;AdvanceGuardFilmClock(film.Clock[guard.CinematicFrame!.Value],film.Counter[guard.CinematicFrame.Value]);}else State.Ticks++;
        guard.CinematicFrame=GuardCinematicPauses.Single(p=>p.Frame==guard.CinematicFrame).ResumeFrame;guard.CinematicWaitTicks=0;
    }
    private void TickGuardCinematic()
    {
        if(!GuardCinematicNeedsTicks)throw new InvalidOperationException("Guard cinematic waits for confirmation.");
        if(TickFullGuardFilm())return;
        State.Ticks++;var guard=State.Story!.Guards!;
        if(guard.CinematicFrame+1<Data.NamekGuardCinematic!.Frames.Length){guard.CinematicFrame++;return;}
        BeginGuardRunner();
    }
    private void BeginGuardRunner()
    {
        var guard=State.Story!.Guards!;guard.CinematicFrame=null;guard.FullMovie=false;guard.CinematicWaitTicks=0;guard.Preview=null;guard.Phase=PcNamekGuardPhase.Runner;State.Story.Scene=null;BeginBattleCore(89);
    }
    internal byte[] RenderGuardCinematic()=>RenderGuardEscape()??RenderGuardRunnerEntry()??RenderFullGuardScene()??(GuardCinematicActive?Content.Pixels(Data.NamekGuardCinematic!.Frames[State.Story!.Guards!.CinematicFrame!.Value]).ToArray():RenderGuardReturn()??PcFieldRenderer.Render(this,256,239));
    private static void ValidateGuardCinematic(PcSave save,PcGameData data)
    {
        var guard=save.Story!.Guards!;
        if(guard.Phase==PcNamekGuardPhase.Cinematic)
        {
            if(data.NamekGuardCinematic is null||guard.CinematicFrame is null or <0||guard.CinematicFrame>=(guard.FullMovie?data.NamekGuardCinematic.FullFilm?.Frames.Length??0:data.NamekGuardCinematic.Frames.Length)||save.Dialogue is not null||guard.Preview is not null||guard.Timer!=0)
                throw new InvalidDataException("Invalid guard cinematic playback.");
        }
        else if(guard.CinematicFrame is not null)throw new InvalidDataException("Orphaned guard cinematic playback.");
    }
}
