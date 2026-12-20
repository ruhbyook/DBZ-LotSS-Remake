namespace DbzLotss.RemakeRuntime;

public sealed class PcGinyuVictoryData
{
    public string[] Frames { get; set; }=[];
    public PcNamekReturnPause[] Pauses { get; set; }=[];
    public Dictionary<int,string[]> WaitingFrames { get; set; }=[];
    public Dictionary<int,int> WaitingLoopStarts { get; set; }=[];
    public int ReturnX { get; set; }
    public int ReturnY { get; set; }
}
public sealed partial class PcSession
{
    private bool GinyuVictoryConfirmation=>State.Story?.GinyuParty is{Phase:PcGinyuPartyPhase.Playback} n&&Data.GinyuVictory.Pauses.Any(p=>p.Frame==n.Frame);
    private bool GinyuVictoryNeedsTicks=>State.Story?.GinyuParty?.Phase>=PcGinyuPartyPhase.CinematicRequest&&!GinyuVictoryConfirmation;
    private void TickGinyuVictory()
    {
        var n=State.Story!.GinyuParty!;State.Ticks++;
        switch(n.Phase)
        {
            case PcGinyuPartyPhase.CinematicRequest:n.Phase=PcGinyuPartyPhase.MovieFadeOut;break;
            case PcGinyuPartyPhase.MovieFadeOut:
                if(++n.Timer==33){n.Timer=0;n.Phase=PcGinyuPartyPhase.Playback;State.Story.Scene=new(){Kind=PcEarlySceneKind.NamekGinyuVictory};}break;
            case PcGinyuPartyPhase.Playback:AdvanceGinyuVictoryFrame(false);break;
            case PcGinyuPartyPhase.ReturnFadeIn:
                if(++n.Timer==33)
                {
                    // Native2A,03:C229 -> E4D1/E419: store ready order and
                    // actual occupied records. Goku remains in his prior bank.
                    StoreActiveParty();State.Party.RemoveAll(p=>p.ToRecord(Data).SlotFlags<0xC0);QuestFlag(10,false);State.EncounterDelay=59;State.Story=null;
                }break;
            default:throw new InvalidOperationException("No timed Ginyu victory phase.");
        }
    }
    private void AdvanceGinyuVictoryFrame(bool confirmation)
    {
        var n=State.Story!.GinyuParty!;if(confirmation)State.Ticks++;
        n.WaitTicks=0;n.Frame++;State.Story.Scene!.Frames++;
        if(n.Frame==Data.GinyuVictory.Frames.Length)
        {
            State.Story.Scene=null;CleanupNamekFieldRecords();State.X=Data.GinyuVictory.ReturnX;State.Y=Data.GinyuVictory.ReturnY;
            State.RoomDoor=null;State.Flying=false;State.LastMovedTick=-1;State.Region=0; State.FieldEncounterInitialized=false;State.EncounterRate=0;
            n.Phase=PcGinyuPartyPhase.ReturnFadeIn;n.Timer=0;
        }
    }
    private static void ValidateGinyuVictory(PcSave s,PcGameData data)
    {
        var story=s.Story!;var n=story.GinyuParty!;var play=n.Phase==PcGinyuPartyPhase.Playback;
        if(n.WaitTicks<0||n.WaitTicks>s.Ticks||n.WaitTicks!=0&&(!play||!data.GinyuVictory.WaitingFrames.ContainsKey(n.Frame)))
            throw new InvalidDataException("Invalid Ginyu healing-pod waiting clock.");
        if(n.Timer<0||n.Timer>=(n.Phase is PcGinyuPartyPhase.MovieFadeOut or PcGinyuPartyPhase.ReturnFadeIn?33:1)||n.Frame<0||n.Frame>data.GinyuVictory.Frames.Length||play&&n.Frame==data.GinyuVictory.Frames.Length||n.Phase<PcGinyuPartyPhase.Playback&&n.Frame!=0||n.Phase==PcGinyuPartyPhase.ReturnFadeIn&&n.Frame!=data.GinyuVictory.Frames.Length)throw new InvalidDataException("Invalid Ginyu victory movie clock.");
        if(play?(story.Scene is not{Kind:PcEarlySceneKind.NamekGinyuVictory,Step:0,Timer:0,PlayerX:0,PlayerY:0,Takeoff:0,ExitFadeTicks:0,Departure:null} scene||scene.Actors.Count!=0||scene.Frames!=n.Frame):story.Scene is not null)throw new InvalidDataException("Invalid Ginyu victory image owner.");
    }
}
