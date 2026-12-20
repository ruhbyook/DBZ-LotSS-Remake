namespace DbzLotss.RemakeRuntime;

public sealed class PcNamekWarriorState
{
    public int Npc {get;set;}
    public int OriginX {get;set;}
    public int OriginY {get;set;}
    public int Facing {get;set;}
}

public sealed partial class PcSession
{
    public bool NamekWarriorBattleActive=>State.Story?.Warriors is not null&&State.Battle is not null;
    private PcNpcPlacement? NamekWarriorContact()
    {
        if(State.Map!=9||State.RoomDoor is not null||State.Flying||QuestFlag(5)||QuestFlag(28)||!QuestFlag(4))return null;
        var p=InteractionPoint(State.Facing);var map=Data.Map(9);
        var counter=(uint)p.X<map.Width&&(uint)p.Y<map.Height&&map.TerrainAt(p.X,p.Y)==0x44;
        p=InteractionPoint(State.Facing,counter?16:0);
        return VisibleNpcs.FirstOrDefault(n=>Overlaps(p.X,p.Y,n.X,n.Y,n.HalfWidth,n.HalfHeight)) is{Id:60 or 61} npc?npc:null;
    }
    private void BeginNamekWarriors(PcNpcPlacement npc)
    {
        if(State.PendingFieldScript!=20||State.Phase!=PcPhase.Field||State.Story is not null||State.Dialogue is not null)throw new InvalidOperationException("No warrior battle request is ready.");
        State.PendingFieldScript=null;
        // Script14 at06:D53B sets both flags BEFORE its battle request.
        // Control20 permits forced Run;EA2=20 disables the power variant.
        QuestFlag(30,true);QuestFlag(27,true);
        State.Story=new(){Stage=PcStoryStage.NamekWarriors,Warriors=new(){Npc=npc.Id,OriginX=State.X,OriginY=State.Y,Facing=State.Facing}};
        BeginBattleCore(38);
    }
    private void ReturnFromNamekWarriorVictory()
    {
        // The original script simply clears battle controls and returns.
        // No additional gift,recruit or quest flag is granted on victory.
        CleanupNamekBattleParty();State.Story=null;
    }
    private void ResumeNamekWarriors()
    {
        if(State.PendingFieldScript==20&&State.Phase==PcPhase.Field&&State.Battle is null&&State.Story is null&&State.Dialogue is null&&NamekWarriorContact() is not null)StartPendingStory();
    }
    private static void ValidateNamekWarriors(PcGameData data,PcSave state)
    {
        var story=state.Story!;var n=story.Warriors;
        if(n is null||n.Npc is not(60 or 61)||state.Map!=9||state.RoomDoor is not null||state.Flying||state.PendingFieldScript is not null||state.Dialogue is not null||state.Battle?.Encounter!=38||state.Phase is not(PcPhase.Battle or PcPhase.Victory or PcPhase.Defeat)||
            n.OriginX!=state.X||n.OriginY!=state.Y||n.Facing!=state.Facing||!state.StoryFlags.Contains("quest:4")||!state.StoryFlags.Contains("quest:27")||!state.StoryFlags.Contains("quest:30")||state.StoryFlags.Contains("quest:5")||state.StoryFlags.Contains("quest:28")||story.RemainingTicks!=0||
            typeof(PcStoryState).GetProperties().Any(p=>p.Name is not(nameof(PcStoryState.Stage) or nameof(PcStoryState.Warriors) or nameof(PcStoryState.RemainingTicks))&&p.GetValue(story) is not null))throw new InvalidDataException("Invalid Namek warrior battle owner.");
        var map=data.Map(9);var npc=map.Npcs.Single(p=>p.Id==n.Npc);
        var x=state.X+(state.Facing==2?-4:state.Facing==3?4:0);var y=state.Y+(state.Facing==0?4:state.Facing==1?-8:0);
        if((uint)x<map.Width&&(uint)y<map.Height&&map.TerrainAt(x,y)==0x44){x+=state.Facing==2?-16:state.Facing==3?16:0;y+=state.Facing==0?16:state.Facing==1?-16:0;}
        if(!Overlaps(x,y,npc.X,npc.Y,npc.HalfWidth,npc.HalfHeight))throw new InvalidDataException("Warrior battle origin is not its NPC contact.");
    }
}
