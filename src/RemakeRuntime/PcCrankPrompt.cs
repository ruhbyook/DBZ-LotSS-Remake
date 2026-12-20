namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSession
{
    private void BeginCrankPrompt()
    {
        // AF's source conversation tests quest0,not the current room flag.
        var message=QuestFlag(0)?228:227;
        State.Story=new(){Stage=PcStoryStage.FieldSearch,Search=new(){CrankPrompt=true,Object=175,Map=State.Map,X=State.X,Y=State.Y,Facing=State.Facing,Message=message}};
        StartMessage(message);
    }
    private void ChooseCrankPrompt(int selection)
    {
        var n=State.Story?.Search;var d=State.Dialogue;
        if(n is not{CrankPrompt:true}||d is null||d.Script!=n.Message||d.Operation!=1||d.Choice!=(n.Message==227?28:29))throw new InvalidOperationException("No crank confirmation is waiting.");
        if(n.Message==228)
        {
            // OriginalD90E ignores the selected row and advances to Nothing
            // there;both responses leave the finished puzzle unchanged.
            d.Choice=null;d.Operation++;PumpDialogue();return;
        }
        State.Dialogue=null;State.Story=null;
        if(selection==1)return; // D8E8 No closes without requesting a script.
        State.PendingFieldScript=State.Map-2;StartPendingStory();
    }
    private static void ValidateCrankPrompt(PcGameData data,PcSave state,PcSearchState n)
    {
        var story=state.Story!;var d=state.Dialogue;
        if(story.Stage!=PcStoryStage.FieldSearch||state.Phase!=PcPhase.Field||state.Battle is not null||state.PendingFieldScript is not null||!IsNamekCrankPromptMap(state.Map,state.StoryFlags.Contains("quest:0"))||state.RoomDoor is not null||state.Flying||n.Map!=state.Map||n.Object!=175||n.X!=state.X||n.Y!=state.Y||n.Facing!=state.Facing||n.Message!=(state.StoryFlags.Contains("quest:0")?228:227)||
            n.InteriorTreasure||n.Effect is not null||n.EmptyTheft||n.Item is not null||n.StolenSlot is not null||n.StolenEntry is not null||n.TrapRank!=0||n.TrapDamage!=0||story.RemainingTicks!=0||
            typeof(PcStoryState).GetProperties().Any(p=>p.Name is not(nameof(PcStoryState.Stage) or nameof(PcStoryState.Search) or nameof(PcStoryState.RemainingTicks))&&p.GetValue(story) is not null))throw new InvalidDataException("Invalid crank prompt owner.");
        var p=state.Facing switch{0=>(state.X,state.Y+4),1=>(state.X,state.Y-8),2=>(state.X-4,state.Y),_=>(state.X+4,state.Y)};
        var obj=data.Map(state.Map).Objects.FirstOrDefault(o=>o.Id is >=160 and <=210&&Overlaps(p.Item1,p.Item2,o.X,o.Y,12,12));
        if(obj?.Id!=175)throw new InvalidDataException("Crank prompt origin misses its object.");
        if(d is null||d.Script!=n.Message||d.Npc is not null||d.SourceValue is not null||d.SourceKind is not null||d.TargetValue is not null||d.GiftAttributes is not null||d.Money!=0||d.LastConditionFlag!=0||d.WaitTicks!=0||d.PendingGift is not null||d.Shop is not null||d.StopBeforeOperation is not null||d.UnportedEvent is not null||d.Page!=0||
            d.Operation is <0 or >2||n.Message==227&&d.Operation==2||(d.Operation==1?d.Choice!=(n.Message==227?28:29):d.Choice is not null))throw new InvalidDataException("Invalid crank prompt dialogue.");
    }
}
