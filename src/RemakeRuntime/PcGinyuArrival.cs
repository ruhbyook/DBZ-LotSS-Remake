namespace DbzLotss.RemakeRuntime;
public sealed class PcGinyuArrivalData
{
    public string[] Frames { get; set; }=[];
    public PcNamekReturnPause[] Pauses { get; set; }=[];
    public Dictionary<int,string[]> WaitingFrames { get; set; }=[];
    public int SwitchFrame { get; set; }
    public int ReturnX { get; set; }
    public int ReturnY { get; set; }
}
public enum PcGinyuArrivalPhase { Playback, FieldRequest }
public sealed class PcGinyuArrivalState
{
    public PcGinyuArrivalPhase Phase { get; set; }
    public int Frame { get; set; }
    public int NextScript { get; set; }=47;
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public long WaitTicks { get; set; }
}
public sealed partial class PcSession
{
    private bool GinyuArrivalConfirmation=>State.Story?.GinyuArrival is{Phase:PcGinyuArrivalPhase.Playback} n&&Data.GinyuArrival.Pauses.Any(p=>p.Frame==n.Frame);
    private bool GinyuArrivalNeedsTicks=>State.Story?.GinyuArrival?.Phase==PcGinyuArrivalPhase.FieldRequest||State.Story?.GinyuArrival?.Phase==PcGinyuArrivalPhase.Playback&&!GinyuArrivalConfirmation;
    private void BeginGinyuArrival()
    {
        if(State.Story?.TrainingReturn is not{Phase:PcTrainingReturnPhase.TravelRequest}||State.GokuShipField is null)throw new InvalidOperationException("Ginyu arrival requires completed Goku training.");
        var order=new[]{1,3,4,5,6,7}.Where(c=>State.StoredParty.Any(p=>p.Curve==c)).ToArray();
        if(order.Length==0)throw new NotSupportedException("Ginyu arrival needs an occupied stored Namek record.");
        StoreActiveParty();State.StoredGravityWins=State.GokuShipField.GravityWins.ToArray();State.GokuShipField=null;
        State.Party=order.Select(c=>CloneFighter(State.StoredParty.Single(p=>p.Curve==c))).ToList();
        State.StoryFlags.RemoveWhere(f=>f.StartsWith("quest:",StringComparison.Ordinal)&&int.TryParse(f.AsSpan(6),out var id)&&id<128);
        foreach(var flag in new[]{27,28,29,31})QuestFlag(flag,true);
        var level=State.StoredParty.Single(p=>p.Curve==0).Level;QuestFlag(level<34?16:level<36?17:18,true);
        // 03:ED9C calls01:C69B once per Dragon Ball identity,not per duplicate.
        for(var id=33;id<=40;id++){var slot=State.Inventory.FindIndex(i=>i.Id==id);if(slot>=0)State.Inventory.RemoveAt(slot);}
        State.Map=16;SeedFieldTravel(16);State.RoomDoor=null;State.WorldPlayerGroup=1;State.Facing=0;State.Flying=false;State.Region=0; State.FieldEncounterInitialized=false;State.EncounterRate=0;State.LastMovedTick=-1;State.NamekField=null;State.CaveProgress=null;State.GuruRoom=null;State.TrainingOpponent=null;
        State.Ticks++;State.Story=new(){Stage=PcStoryStage.NamekGinyuArrival,GinyuArrival=new(){Frame=Data.GinyuArrival.SwitchFrame},Scene=new(){Kind=PcEarlySceneKind.NamekGinyuArrival}};
    }
    private void TickGinyuArrival(){if(State.Story!.GinyuArrival!.Phase==PcGinyuArrivalPhase.FieldRequest)BeginGinyuField();else AdvanceGinyuArrival();}
    private void AdvanceGinyuArrival()
    {
        var n=State.Story!.GinyuArrival!;n.WaitTicks=0;State.Ticks++;State.Story.Scene!.Frames++;n.Frame++;
        if(n.Frame==Data.GinyuArrival.Frames.Length-1){n.Phase=PcGinyuArrivalPhase.FieldRequest;State.X=Data.GinyuArrival.ReturnX;State.Y=Data.GinyuArrival.ReturnY;}
    }
    private static void ValidateGinyuArrival(PcSave s,PcGameData d)
    {
        var story=s.Story!;var n=story.GinyuArrival;
        if(n is not null&&(n.WaitTicks<0||n.WaitTicks>s.Ticks||
            n.WaitTicks!=0&&(n.Phase!=PcGinyuArrivalPhase.Playback||!d.GinyuArrival.WaitingFrames.ContainsKey(n.Frame))))
            throw new InvalidDataException("Invalid Ginyu introduction waiting clock.");
        if(n is null||!Enum.IsDefined(n.Phase)||n.NextScript!=47||n.Frame<d.GinyuArrival.SwitchFrame||n.Frame>=d.GinyuArrival.Frames.Length||(n.Phase==PcGinyuArrivalPhase.FieldRequest)!=(n.Frame==d.GinyuArrival.Frames.Length-1)||s.Map!=16||s.RoomDoor is not null||s.WorldPlayerGroup!=1||s.Flying||s.Phase!=PcPhase.Field||s.Battle is not null||s.Dialogue is not null||s.PendingFieldScript is not null||s.GokuShipField is not null||s.PiccoloField is not null||s.StoredGravityWins is null||story.RemainingTicks!=0||story.Scene is not{Kind:PcEarlySceneKind.NamekGinyuArrival,Step:0,Timer:0,PlayerX:0,PlayerY:0,Takeoff:0,ExitFadeTicks:0,Departure:null} scene||scene.Actors.Count!=0||scene.Frames!=n.Frame-d.GinyuArrival.SwitchFrame||!s.Party.Select(p=>p.Curve!.Value).SequenceEqual(new[]{1,3,4,5,6,7}.Where(c=>s.StoredParty.Any(p=>p.Curve==c)))||new[]{27,28,29,31}.Any(f=>!s.StoryFlags.Contains("quest:"+f))||story.TrainingReturn is not null||story.Zarbon is not null||story.Guru is not null||story.Bobo is not null||story.Fairy is not null||story.CaveQuest is not null||story.FieldReturn is not null||story.Cutaway is not null||story.Piccolo is not null||story.Gravity is not null||story.GokuShip is not null||story.Dodoria is not null||story.Cui is not null||story.Child is not null||story.Village is not null||story.Namek is not null||story.Survivors is not null||story.Saiyan is not null||story.Recruitment is not null)
            throw new InvalidDataException("Invalid native Ginyu arrival owner.");
        if(n.Phase==PcGinyuArrivalPhase.FieldRequest?(s.X!=d.GinyuArrival.ReturnX||s.Y!=d.GinyuArrival.ReturnY):(s.X!=128||s.Y!=142))throw new InvalidDataException("Invalid Ginyu arrival field request.");
        var level=s.StoredParty.Single(p=>p.Curve==0).Level;var progress=level<34?16:level<36?17:18;
        if(!s.StoryFlags.Where(f=>f.StartsWith("quest:")&&int.TryParse(f.AsSpan(6),out var id)&&id<128).Order().SequenceEqual(new[]{progress,27,28,29,31}.Select(f=>"quest:"+f).Order()))throw new InvalidDataException("Invalid Ginyu chapter flags.");
    }
}
