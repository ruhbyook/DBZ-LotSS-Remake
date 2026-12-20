namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSession
{
    private void BeginCuiContact()
    {
        if(State.Map!=9||State.RoomDoor is not null||State.Flying||State.PendingFieldScript!=23||QuestFlag(30))
            throw new InvalidOperationException("No outdoor Cui contact is ready.");
        State.PendingFieldScript=null;
        State.Story=new(){Stage=PcStoryStage.NamekCui,Cui=new(){Contact=true,Phase=PcNamekCuiPhase.Battle,OriginX=State.X,OriginY=State.Y}};
        // This original script has no arrival or conversation prefix. Its
        // ordinary encounter/rewards still belong to the existing battle owner.
        BeginBattleCore(36);
    }

    private void ResumeCuiContact()
    {
        if(State.PendingFieldScript!=23||State.Map!=9||State.RoomDoor is not null||State.Flying||
            State.Phase!=PcPhase.Field||State.Battle is not null||State.Story is not null||State.Dialogue is not null||QuestFlag(30))return;
        var map=Data.Map(9);var point=InteractionPoint(State.Facing);
        var counter=(uint)point.X<map.Width&&(uint)point.Y<map.Height&&map.TerrainAt(point.X,point.Y)==0x44;
        // Old walking and Talk requests may have different reach at a counter.
        // Admit only an actual first matching Cui NPC,not an arbitrary pending save.
        foreach(var reach in counter?new[]{0,16}:new[]{0})
        {
            var p=InteractionPoint(State.Facing,reach);
            if(VisibleNpcs.FirstOrDefault(n=>Overlaps(p.X,p.Y,n.X,n.Y,n.HalfWidth,n.HalfHeight)) is not{Id:67,TriggerScript:23})continue;
            StartPendingStory();return;
        }
    }
}
