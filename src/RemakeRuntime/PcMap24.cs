namespace DbzLotss.RemakeRuntime;

public enum PcMap24Phase { FadeOut,FadeIn,Introduction }
public sealed class PcMap24State
{
    public PcMap24Phase Phase { get; set; }
    public int Timer { get; set; }
    public int OriginX { get; set; }
    public int OriginY { get; set; }
    public int[] ReadyOrder { get; set; }=[];
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? EntryFrame { get; set; }
}
public sealed partial class PcSession
{
    private bool Map24NeedsTicks=>State.Story?.Map24 is{Phase:PcMap24Phase.FadeOut or PcMap24Phase.FadeIn};
    private void BeginMap24()
    {
        if(State.Story?.Frieza?.Combat is not{Phase:PcFriezaCombatPhase.SceneRequest,Victories:2} c||State.Phase!=PcPhase.Field)throw new InvalidOperationException("No Frieza map24 handoff.");
        State.FirstFriezaField=null;
        State.Story=new(){Stage=PcStoryStage.NamekMap24,Map24=new(){OriginX=State.X,OriginY=State.Y},Scene=new(){Kind=PcEarlySceneKind.NamekMap24}};
        if(Data.FirstFrieza.Map24Film is not null){State.Story.Map24!.EntryFrame=0;State.Ticks++;}
    }
    private void TickMap24()
    {
        var n=State.Story!.Map24!;if(n.EntryFrame is not null){TickMap24Film();return;}
        State.Ticks++;
        if(++n.Timer!=33)return;
        n.Timer=0;
        if(n.Phase==PcMap24Phase.FadeOut)
        {
            RestoreMap24ReadyParty();
        }
        else if(n.Phase==PcMap24Phase.FadeIn){n.Phase=PcMap24Phase.Introduction;StartMessage(261);}
        else throw new InvalidOperationException("No timed map24 entry.");
    }
    private void RestoreMap24ReadyParty()
    {
        var n=State.Story!.Map24!;
        // Scene6/03:EA1E stores actual records and captures only ready
        // physical entries. 03:EEE2/EF03 restores that order, without healing.
        StoreActiveParty();n.ReadyOrder=State.Party.Where(p=>p.ToRecord(Data).SlotFlags>=192).Select(p=>p.RosterIdentity??p.Curve!.Value).ToArray();
        State.Party=n.ReadyOrder.Select(c=>CloneFighter(State.StoredParty.Single(p=>(p.RosterIdentity??p.Curve)==c))).ToList();
        if(State.Party.Count==0)throw new InvalidOperationException("Original map24 return needs a ready party.");
        for(var flag=0;flag<128;flag++)QuestFlag(flag,flag is 22 or 23);
        State.Inventory=State.Inventory.Select(item=>{var attr=Data.Items.Single(i=>i.Id==item.Id).Attributes;return item with{Attributes=(byte)(attr|((attr&0xC0)==0x80?1:0))};}).ToList();
        State.Map=24;SeedFieldTravel(24);State.X=896;State.Y=2008;State.Facing=0;State.WorldPlayerGroup=1;State.Flying=false;
        State.Region=0; State.FieldEncounterInitialized=false;State.EncounterRate=0;State.EncounterDelay=59;State.LastMovedTick=-1;n.Phase=PcMap24Phase.FadeIn;
    }
    private static void ValidateMap24(PcSave s,PcGameData data)
    {
        var n=s.Story!.Map24;
        if(n is null||!Enum.IsDefined(n.Phase)||s.Phase!=PcPhase.Field||s.Battle is not null||s.FirstFriezaField is not null||s.RoomDoor is not null||s.Flying||s.NamekField is not null||s.PendingFieldScript is not null||n.Timer<0||n.Timer>=(n.Phase==PcMap24Phase.Introduction?1:33)||s.Story.RemainingTicks!=0||n.ReadyOrder is null||!n.ReadyOrder.SequenceEqual(n.ReadyOrder.Distinct()))throw new InvalidDataException("Invalid map24 scene-six entry.");
        if(typeof(PcStoryState).GetProperties().Any(p=>p.Name is not(nameof(PcStoryState.Map24) or nameof(PcStoryState.Scene) or nameof(PcStoryState.Stage) or nameof(PcStoryState.RemainingTicks))&&p.GetValue(s.Story) is not null))throw new InvalidDataException("Conflicting map24 owner.");
        if(s.Story.Scene is not{Kind:PcEarlySceneKind.NamekMap24,Frames:0,Step:0,Timer:0,PlayerX:0,PlayerY:0,Takeoff:0,ExitFadeTicks:0,Departure:null} scene||scene.Actors.Count!=0)throw new InvalidDataException("Invalid map24 display owner.");
        if(n.EntryFrame is{} frame&&(data.FirstFrieza.Map24Film is null||frame<0||frame>256||n.Timer!=0||(frame==256)!=(n.Phase==PcMap24Phase.Introduction)||(frame<data.FirstFrieza.Map24Film.RestoreFrame)!=(n.Phase==PcMap24Phase.FadeOut)))throw new InvalidDataException("Invalid complete map24 cursor.");
        if(n.Phase==PcMap24Phase.FadeOut?(s.Map!=22||s.X!=n.OriginX||s.Y!=n.OriginY||n.ReadyOrder.Length!=0):s.Map!=24||s.X!=896||s.Y!=2008||s.Facing!=0||s.WorldPlayerGroup!=1||!s.Party.Select(p=>p.RosterIdentity??p.Curve!.Value).SequenceEqual(n.ReadyOrder)||Enumerable.Range(0,128).Any(id=>s.StoryFlags.Contains("quest:"+id)!=(id is 22 or 23)))throw new InvalidDataException("Invalid map24 restoration.");
        if(n.Phase==PcMap24Phase.Introduction?(s.Dialogue is not{Script:261} d||d.SourceValue is not null||d.SourceKind is not null||d.Npc is not null||d.Choice is not null||d.PendingGift is not null||d.WaitTicks!=0||d.UnportedEvent is not null):s.Dialogue is not null)throw new InvalidDataException("Invalid map24 entry conversation.");
    }
}
public static class PcMap24Renderer
{
    public static byte[] Render(PcSession s)
    {
        var n=s.State.Story!.Map24!;
        if(n.EntryFrame is{} frame&&frame<256){var film=s.Data.FirstFrieza.Map24Film!;return film.Pictures[film.Frames[frame]].ToArray();}
        var image=PcFieldRenderer.Render(s,height:239);
        var brightness=n.Phase==PcMap24Phase.Introduction?15:s.Data.TrainingJourney.FieldEntryBrightness[n.Timer];
        if(n.Phase==PcMap24Phase.FadeOut)brightness=15-brightness;
        if(brightness!=15)for(var i=0;i<image.Length;i+=4)for(var c=0;c<3;c++)image[i+c]=(byte)(image[i+c]*brightness/15);
        return image;
    }
}
