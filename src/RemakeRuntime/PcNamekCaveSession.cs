namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSession
{
    public bool NamekCaveBoulderActive => State.Story?.Stage==PcStoryStage.NamekCaveBoulder;
    private bool TryBeginNamekCaveBoulder()
    {
        if(State.Map!=10||State.RoomDoor is not null||State.Flying||State.X<1280||State.Y>=1280||QuestFlag(20))return false;
        State.CaveBoulder=new(){Fraction=State.CaveBoulder?.Fraction??0};
        State.Story=new(){Stage=PcStoryStage.NamekCaveBoulder};return true;
    }
    public void TickNamekCaveBoulder(int dx,int dy)
    {
        if(!NamekCaveBoulderActive||State.CaveBoulder is not{Active:true} b||dx is <-1 or >1||dy is <-1 or >1)
            throw new InvalidOperationException("No cave movement controller is active.");
        State.Ticks++;
        if(!b.Frozen)
        {
            var direction=dx>0?3:dx<0?2:dy>0?0:dy<0?1:-1;
            if(direction>=0)
            {
                State.Facing=direction;var x=State.X+(direction==3?1:direction==2?-1:0);var y=State.Y+(direction==0?1:direction==1?-1:0);
                if(CanStand(State.X,State.Y,false,direction)&&!BlockedByWorld(direction)&&CanAdvanceField(direction))
                {State.X=x;State.Y=y;State.LastMovedTick=State.Ticks;}
            }
        }
        PcNamekCaveBoulder.Step(b,State.X,State.Y,State.Ticks-1,State.Party);
        if(b.Passed)QuestFlag(20,true);
        if(!b.Active){State.Story=null;StartPendingStory();}
    }
    private void BeginNamekCaveBall()
    {
        if(State.Map!=10||State.RoomDoor is not null||State.Flying||QuestFlag(0))throw new InvalidOperationException("No cave Dragon Ball is available.");
        State.PendingFieldScript=null;QuestFlag(0,true);QuestFlag(30,true);
        State.Story=new(){Stage=PcStoryStage.NamekCaveBall};
        // Script18 prepares six-star ball26hex. Inventory appending uses the
        // ordinary item attributes,not the temporary field script's scratch.
        State.Dialogue=new(){Script=0xCB,SourceValue=38,SourceKind="item"};PumpDialogue();
    }
    private static void ValidateNamekCave(PcSave state)
    {
        if(state.CaveBoulder is not{} b)
        {if(state.Story?.Stage==PcStoryStage.NamekCaveBoulder)throw new InvalidDataException("Missing cave controller.");return;}
        if(state.Map!=10||state.RoomDoor is not null||b.Phase is <0 or >3||b.RockX!=1408||b.RockY is <0 or >65535||
            b.RockPose!=0&&b.RockPose is not(>=128 and <=131)||b.ImpactX is <0 or >=1792||b.ImpactY is <0 or >=2048||
            b.Wait>1||b.Wait!=0&&b.Phase!=3||b.Frozen!=(b.Active&&b.Phase==2)||b.ImpactVisible!=b.Frozen||
            b.Passed!=state.StoryFlags.Contains("quest:20")||b.Active!=(state.Story?.Stage==PcStoryStage.NamekCaveBoulder)||
            b.Active&&(!b.RockVisible||state.Flying)||!b.Active&&b.Passed&&b.RockVisible)
            throw new InvalidDataException("Invalid cave boulder state.");
    }
    private static void ValidateNamekCaveStory(PcSave state)
    {
        var story=state.Story!;
        if(state.Map!=10||state.RoomDoor is not null||state.Flying||state.Phase!=PcPhase.Field||state.Battle is not null||state.PendingFieldScript is not null&&!(story.Stage==PcStoryStage.NamekCaveBoulder&&state.PendingFieldScript==24)||
            story.Scene is not null||story.Child is not null||story.Village is not null||story.Survivors is not null||story.Namek is not null||story.Saiyan is not null||story.Recruitment is not null||story.RemainingTicks!=0)
            throw new InvalidDataException("Invalid cave story owner.");
        if(story.Stage==PcStoryStage.NamekCaveBoulder)
        {if(state.Dialogue is not null||state.CaveBoulder is not{Active:true})throw new InvalidDataException("Invalid active cave controller.");}
        else if(state.Dialogue is not{Script:0xCB,SourceValue:38,SourceKind:"item",GiftAttributes:null,Money:0}||!state.StoryFlags.Contains("quest:0")||!state.StoryFlags.Contains("quest:30")||state.CaveBoulder is{Active:true})
            throw new InvalidDataException("Invalid cave Dragon Ball dialogue.");
    }
}
