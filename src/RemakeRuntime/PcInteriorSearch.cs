namespace DbzLotss.RemakeRuntime;

public static class PcInteriorSearchRules
{
    // Source01:8627 returns the first blocked probe, otherwise the final one.
    public static byte Terrain(PcMap map,int x,int y,int facing)
    {
        var points=facing switch{0=>new[]{(x+4,y+4),(x-4,y+4)},1=>new[]{(x+4,y-4),(x-4,y-4)},2=>new[]{(x-8,y)},3=>new[]{(x+8,y)},_=>throw new ArgumentOutOfRangeException(nameof(facing))};
        byte last=0;
        foreach(var (px,py) in points)
        {
            if((uint)px>=map.Width||(uint)py>=map.Height)throw new ArgumentOutOfRangeException(nameof(x),"Search probes must remain on the resolved map.");
            last=map.TerrainAt(px,py);
            var blocked=last>=128?(last&15) switch{0=>facing!=1||(py&7)>=4,1=>facing==1||(py&7)>=4,2=>facing is 0 or 3?(px&7)+(py&7)>=7:(px&7)+(py&7)<8,3=>facing is 0 or 2?(py&7)>=(px&7):(px&7)>=(py&7),4=>facing==3||(px&7)==0,5=>facing==2||(px&7)==7,_=>throw new InvalidDataException("Unknown Search terrain shape.")}:last is 1 or 2||(last&64)!=0;
            if(blocked)break;
        }
        return last;
    }
    public static bool Target(int x,byte terrain,bool found)=>(x&128)!=0&&terrain==65&&!found;
}
public sealed partial class PcSession
{
    private bool TryInteriorTreasure()
    {
        if(State.Map!=50||!PcInteriorSearchRules.Target(State.X,PcInteriorSearchRules.Terrain(Data.Map(50),State.X,State.Y,State.Facing),QuestFlag(22)))return false;
        // Source fieldscript1E marks22 before messageDA; receipt message event20
        // grants the prepared003A Zeni only after all text pages finish.
        QuestFlag(22,true);
        State.Story=new(){Stage=PcStoryStage.FieldSearch,Search=new(){InteriorTreasure=true,Object=-1,Map=50,X=State.X,Y=State.Y,Facing=State.Facing,Message=218}};
        State.Dialogue=new(){Script=218,Money=58};PumpDialogue();return true;
    }
    private static void ValidateInteriorTreasure(PcGameData data,PcSave state,PcSearchState n)
    {
        if(state.Story is not{} story||story.Stage!=PcStoryStage.FieldSearch||state.Phase!=PcPhase.Field||state.Battle is not null||state.PendingFieldScript is not null||state.Flying||state.RoomDoor!=59||state.Map!=50||state.X!=n.X||state.Y!=n.Y||state.Facing!=n.Facing||n.Map!=50||n.Object!=-1||n.Message!=218||n.Item is not null||n.TrapRank!=0||n.TrapDamage!=0||n.StolenSlot is not null||n.StolenEntry is not null||n.EmptyTheft||n.Effect is not null||!state.StoryFlags.Contains("quest:22")||story.RemainingTicks!=0||typeof(PcStoryState).GetProperties().Any(p=>p.Name is not(nameof(PcStoryState.Stage) or nameof(PcStoryState.Search) or nameof(PcStoryState.RemainingTicks))&&p.GetValue(story) is not null))throw new InvalidDataException("Invalid interior Search owner.");
        if(!PcInteriorSearchRules.Target(state.X,PcInteriorSearchRules.Terrain(data.Map(50),state.X,state.Y,state.Facing),false))throw new InvalidDataException("Invalid interior Search target.");
        if(state.Dialogue is not{} d||d.Script!=218||d.Money!=58||d.SourceValue is not null||d.SourceKind is not null||d.TargetValue is not null||d.Npc is not null||d.WaitTicks!=0||d.PendingGift is not null||d.Choice is not null||d.UnportedEvent is not null||d.Shop is not null||d.StopBeforeOperation is not null||d.GiftAttributes is not null||d.LastConditionFlag!=0)throw new InvalidDataException("Invalid interior treasure narration.");
    }
}
