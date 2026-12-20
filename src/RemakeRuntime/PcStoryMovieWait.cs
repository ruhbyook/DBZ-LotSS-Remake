namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSession
{
    // These are visual video updates. The script/page/party stay at their gate.
    public bool NamekStoryWaitAnimating=>GuardRunnerEntryConfirmation||GuardFullCinematicConfirmation||GinyuArrivalConfirmation&&
        Data.GinyuArrival.WaitingFrames.ContainsKey(State.Story!.GinyuArrival!.Frame)||
        GinyuVictoryConfirmation&&Data.GinyuVictory.WaitingFrames.ContainsKey(State.Story!.GinyuParty!.Frame);

    // 01:CBE0 phase3 accepts A or B; phase2 (the middle movie page)
    // accepts A only. Keep the four-button controller behavior in this scene.
    public bool NamekStoryCancelCanConfirm=>GuardRunnerEntryConfirmation||
        GuardFullCinematicConfirmation&&State.Story!.Guards!.CinematicFrame is 170 or 470;

    public void TickNamekStoryWait()
    {
        if(!NamekStoryWaitAnimating)throw new InvalidOperationException("No animated story page is waiting.");
        if(GuardRunnerEntryConfirmation){AdvanceGuardFilmClock(1,1);State.Story!.Guards!.RunnerWaitTicks=checked(State.Story.Guards.RunnerWaitTicks+1);return;}
        if(GuardFullCinematicConfirmation){AdvanceGuardFilmClock(1,1);State.Story!.Guards!.CinematicWaitTicks=checked(State.Story.Guards.CinematicWaitTicks+1);return;}
        State.Ticks=checked(State.Ticks+1);
        if(State.Story!.GinyuArrival is{} arrival)arrival.WaitTicks=checked(arrival.WaitTicks+1);
        else if(State.Story.GinyuParty is{} victory)victory.WaitTicks=checked(victory.WaitTicks+1);
    }

    public byte[] RenderGinyuVictory()
    {
        var n=State.Story?.GinyuParty??throw new InvalidOperationException("No Ginyu healing-pod scene.");
        var id=Data.GinyuVictory.Frames[n.Frame];
        if(NamekStoryWaitAnimating)
        {
            var frames=Data.GinyuVictory.WaitingFrames[n.Frame];var loop=Data.GinyuVictory.WaitingLoopStarts[n.Frame];
            var index=n.WaitTicks<frames.Length?(int)n.WaitTicks:loop+(int)((n.WaitTicks-loop)%(frames.Length-loop));
            id=frames[index];
        }
        return Content.Pixels(id).ToArray();
    }

    public byte[] RenderGinyuArrival()
    {
        var n=State.Story?.GinyuArrival??throw new InvalidOperationException("No Ginyu introduction.");
        var id=NamekStoryWaitAnimating
            ?Data.GinyuArrival.WaitingFrames[n.Frame][(int)(n.WaitTicks%Data.GinyuArrival.WaitingFrames[n.Frame].Length)]
            :Data.GinyuArrival.Frames[n.Frame];
        return Content.Pixels(id).ToArray();
    }
}
