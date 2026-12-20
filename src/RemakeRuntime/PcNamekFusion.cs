namespace DbzLotss.RemakeRuntime;

public enum PcNamekFusionPhase { FirstGift,BeforeSecondGift,SecondGift,Repeat,FusionDialogue,BeforeDende,DendeOffer,BeforeOutcome,Flash,Outcome,FirstFusionMovie,SpecialFusionMovie,DendeFusionMovie }
public sealed class PcNamekFusionState
{
    public PcNamekFusionPhase Phase { get; set; }
    public int Timer { get; set; }
    public int OriginX { get; set; }
    public int OriginY { get; set; }
    public int Message { get; set; }
    public int Parameter { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int Cadence { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int[]? PortraitOrder { get; set; }
}
public sealed partial class PcSession
{
    private bool NamekFusionNeedsTicks=>State.Story?.NamekFusion is{Phase:PcNamekFusionPhase.BeforeSecondGift or PcNamekFusionPhase.BeforeDende or PcNamekFusionPhase.BeforeOutcome or PcNamekFusionPhase.Flash or PcNamekFusionPhase.FirstFusionMovie or PcNamekFusionPhase.SpecialFusionMovie or PcNamekFusionPhase.DendeFusionMovie};
    private void BeginNamekFusion()
    {
        if(State.Map!=24||State.PendingFieldScript!=60||State.RoomDoor is not null||State.Flying)throw new InvalidOperationException("No Namekian fusion request.");
        State.PendingFieldScript=null;
        if(State.Party.Any(p=>p.ToRecord(Data).SlotFlags>=128&&(p.RosterIdentity??p.Curve)==2))QuestFlag(1,true);
        var n=new PcNamekFusionState{OriginX=State.X,OriginY=State.Y,Cadence=Data.FirstFrieza.NamekFusionFilm is null?0:1};
        State.Story=new(){Stage=PcStoryStage.NamekFusion,NamekFusion=n,Scene=new(){Kind=PcEarlySceneKind.NamekFusion}};
        var missing=QuestFlag(16)?1:QuestFlag(17)?2:0;
        if(QuestFlag(1))
        {n.Parameter=missing==0?4:2;FusionMessage(PcNamekFusionPhase.FusionDialogue,missing==0?266:missing==1?317:318);}
        else if(QuestFlag(2))FusionMessage(PcNamekFusionPhase.Repeat,missing==0?263:missing==1?321:322);
        else
        {QuestFlag(2,true);FusionMessage(PcNamekFusionPhase.FirstGift,missing==0?362:missing==1?319:320,6);}
    }
    private void FusionMessage(PcNamekFusionPhase phase,int message,int? item=null)
    {
        var n=State.Story!.NamekFusion!;n.Phase=phase;n.Timer=0;n.Message=message;
        // Gift context must be present before empty translated fragments pump.
        State.Dialogue=new(){Script=message,SourceValue=item,SourceKind=item is null?null:"item"};PumpDialogue();
    }
    private void GrantNamekFusionLevels(int parameter)
    {
        var p=State.Party.FirstOrDefault(p=>p.ToRecord(Data).SlotFlags>=128&&(p.RosterIdentity??p.Curve)==2);
        if(p is not null)GrantScriptedLevels(p,parameter);
    }
    private void ApplySpecialNamekFusion()
    {
        // Native66 uses03:F021, which only finds a ready physical record.
        var p=State.Party.FirstOrDefault(p=>p.ToRecord(Data).SlotFlags>=192&&(p.RosterIdentity??p.Curve)==2);
        if(p is null)return;
        // The flag7 branch installs Piccolo's absolute cap+1 row, retaining XP.
        var row=Data.Curves.Single(c=>c.Id==2).Levels.Single(l=>l.Level==Data.Combat.LevelCaps[2]+1);
        p.Id=62;p.Level=row.Level;p.Hp=p.MaxHp=row.Hp;p.Ki=p.MaxKi=row.Ki;p.Bp=row.Bp;
        p.BattleRage=checked((byte)row.Rage);p.BattleFavorite=checked((byte)Data.Actor(62).Favorite);
        p.BattleDefense=checked((byte)Data.Actor(62).Defense);
    }
    private void ContinueNamekFusionDialogue()
    {
        var n=State.Story!.NamekFusion!;n.Timer=0;n.Message=0;
        switch(n.Phase)
        {
            case PcNamekFusionPhase.FirstGift:n.Phase=PcNamekFusionPhase.BeforeSecondGift;break;
            case PcNamekFusionPhase.SecondGift or PcNamekFusionPhase.Repeat or PcNamekFusionPhase.Outcome:State.Story=null;break;
            case PcNamekFusionPhase.FusionDialogue:
                if(n.Cadence==1){n.Phase=PcNamekFusionPhase.FirstFusionMovie;State.Ticks++;break;}
                GrantNamekFusionLevels(n.Parameter);
                if(QuestFlag(154)&&n.Parameter>=4)QuestFlag(7,true);
                State.NamekField??=new();State.NamekField.RemovedNpcs.UnionWith(Data.Map(24).Npcs.Where(p=>p.Type==39).Select(p=>p.Id));
                QuestFlag(16,true);QuestFlag(17,true);n.Phase=PcNamekFusionPhase.BeforeDende;break;
            case PcNamekFusionPhase.DendeOffer:
                if(n.Cadence==1&&!QuestFlag(3)){n.Phase=QuestFlag(7)?PcNamekFusionPhase.SpecialFusionMovie:PcNamekFusionPhase.DendeFusionMovie;State.Ticks++;}
                else n.Phase=PcNamekFusionPhase.BeforeOutcome;break;
            default:throw new InvalidOperationException("No fusion dialogue continuation.");
        }
    }
    private void ChooseDendeFusion(int selection)
    {
        if(State.Story?.NamekFusion is not{Phase:PcNamekFusionPhase.DendeOffer}||State.Dialogue is not{Script:267,Operation:1,Choice:31})throw new InvalidOperationException("No Dende fusion choice.");
        // 01:D92C only sets quest3 for the second option; an earlier set
        // flag is not cleared by the first option.
        if(selection==1)QuestFlag(3,true);
        State.Dialogue.Choice=null;State.Dialogue.Operation++;PumpDialogue();
    }
    private void TickNamekFusion()
    {
        if(TickNamekFusionFilm())return;
        var n=State.Story!.NamekFusion!;State.Ticks++;n.Timer++;
        switch(n.Phase)
        {
            case PcNamekFusionPhase.BeforeSecondGift:if(n.Timer==48)FusionMessage(PcNamekFusionPhase.SecondGift,264,29);break;
            case PcNamekFusionPhase.BeforeDende:if(n.Timer==32)FusionMessage(PcNamekFusionPhase.DendeOffer,267);break;
            case PcNamekFusionPhase.BeforeOutcome:
                if(n.Timer!=32)break;
                if(QuestFlag(3)){FusionMessage(PcNamekFusionPhase.Outcome,270);}
                else
                {
                    // Native5A stores all actual records before compacting Dende.
                    StoreActiveParty();State.Party.RemoveAll(p=>(p.RosterIdentity??p.Curve)==11&&p.ToRecord(Data).SlotFlags>=192);
                    if(QuestFlag(7))ApplySpecialNamekFusion();
                    else GrantNamekFusionLevels(1);
                    n.Phase=PcNamekFusionPhase.Flash;n.Timer=0;
                }
                break;
            case PcNamekFusionPhase.Flash:if(n.Timer==114)FusionMessage(PcNamekFusionPhase.Outcome,QuestFlag(7)?269:268);break;
            default:throw new InvalidOperationException("No timed fusion phase.");
        }
    }
    private static void ValidateNamekFusion(PcSave s,PcGameData data)
    {
        var n=s.Story!.NamekFusion;
        if(n is null||!Enum.IsDefined(n.Phase)||s.Phase!=PcPhase.Field||s.Battle is not null||s.Map!=24||s.RoomDoor is not null||s.Flying||s.PendingFieldScript is not null||s.FirstFriezaField is not null||s.X!=n.OriginX||s.Y!=n.OriginY||s.Story.RemainingTicks!=0||n.Parameter is not(0 or 2 or 4)||n.Timer<0)throw new InvalidDataException("Invalid Namekian fusion owner.");
        if(typeof(PcStoryState).GetProperties().Any(p=>p.Name is not(nameof(PcStoryState.NamekFusion) or nameof(PcStoryState.Scene) or nameof(PcStoryState.Stage) or nameof(PcStoryState.RemainingTicks))&&p.GetValue(s.Story) is not null))throw new InvalidDataException("Conflicting fusion owner.");
        if(s.Story.Scene is not{Kind:PcEarlySceneKind.NamekFusion,Frames:0,Step:0,Timer:0,PlayerX:0,PlayerY:0,Takeoff:0,ExitFadeTicks:0,Departure:null} scene||scene.Actors.Count!=0)throw new InvalidDataException("Invalid fusion display owner.");
        if(n.Cadence is not(0 or 1)||n.Cadence==1&&data.FirstFrieza.NamekFusionFilm is null)throw new InvalidDataException("Invalid Namekian fusion cadence.");
        if(n.PortraitOrder is{} order&&(n.Cadence!=1||!(n.Phase==PcNamekFusionPhase.SpecialFusionMovie&&n.Timer is >=51 and <58||n.Phase==PcNamekFusionPhase.DendeFusionMovie&&n.Timer>=51||n.Phase==PcNamekFusionPhase.Outcome&&n.Message==268)||order.Length is <1 or >9||order.Distinct().Count()!=order.Length||order.Any(id=>s.StoredParty.Count(p=>(p.RosterIdentity??p.Curve)==id)!=1)))throw new InvalidDataException("Invalid retained fusion portraits.");
        if((n.Phase==PcNamekFusionPhase.SpecialFusionMovie&&n.Timer is >=51 and <58||n.Phase==PcNamekFusionPhase.DendeFusionMovie&&n.Timer>=51)&&n.PortraitOrder is null)throw new InvalidDataException("Missing retained fusion portraits.");
        if(n.Phase is PcNamekFusionPhase.FirstFusionMovie or PcNamekFusionPhase.SpecialFusionMovie or PcNamekFusionPhase.DendeFusionMovie)
        {
            var length=n.Phase==PcNamekFusionPhase.FirstFusionMovie?190:n.Phase==PcNamekFusionPhase.SpecialFusionMovie?591:192;
            if(n.Cadence!=1||n.Timer>=length||n.Message!=0||s.Dialogue is not null||n.Parameter==0||!s.StoryFlags.Contains("quest:1")||n.Phase==PcNamekFusionPhase.SpecialFusionMovie&&(!s.StoryFlags.Contains("quest:7")||s.StoryFlags.Contains("quest:3"))||n.Phase==PcNamekFusionPhase.DendeFusionMovie&&(s.StoryFlags.Contains("quest:7")||s.StoryFlags.Contains("quest:3")))throw new InvalidDataException("Invalid complete fusion continuation.");
            return;
        }
        var timed=n.Phase is PcNamekFusionPhase.BeforeSecondGift or PcNamekFusionPhase.BeforeDende or PcNamekFusionPhase.BeforeOutcome or PcNamekFusionPhase.Flash;
        var limit=n.Phase==PcNamekFusionPhase.BeforeSecondGift?48:n.Phase==PcNamekFusionPhase.Flash?114:timed?32:1;
        if(timed?(n.Timer>=limit||s.Dialogue is not null||n.Message!=0):n.Timer>=limit||s.Dialogue is not{} d||d.Script!=n.Message||d.Npc is not null||d.TargetValue is not null||d.StopBeforeOperation is not null||d.UnportedEvent is not null||d.WaitTicks!=0||d.Money!=0||d.GiftAttributes is not null||d.SourceKind!=(n.Phase is PcNamekFusionPhase.FirstGift or PcNamekFusionPhase.SecondGift?"item":null)||d.SourceValue!=(n.Phase==PcNamekFusionPhase.FirstGift?6:n.Phase==PcNamekFusionPhase.SecondGift?29:null)||d.Choice is not(null or 31)||d.Choice==31&&(n.Phase!=PcNamekFusionPhase.DendeOffer||d.Operation!=1))throw new InvalidDataException("Invalid fusion dialogue/timer.");
        var validMessage=n.Phase switch{PcNamekFusionPhase.FirstGift=>n.Message is 362 or 319 or 320,PcNamekFusionPhase.SecondGift=>n.Message==264,PcNamekFusionPhase.Repeat=>n.Message is 263 or 321 or 322,PcNamekFusionPhase.FusionDialogue=>n.Message==(n.Parameter==4?266:s.StoryFlags.Contains("quest:16")?317:318),PcNamekFusionPhase.DendeOffer=>n.Message==267,PcNamekFusionPhase.Outcome=>n.Message==(s.StoryFlags.Contains("quest:3")?270:s.StoryFlags.Contains("quest:7")?269:268),_=>n.Message==0};
        if(n.Phase==PcNamekFusionPhase.FusionDialogue&&(!s.StoryFlags.Contains("quest:1")||n.Parameter!=(s.StoryFlags.Contains("quest:16")||s.StoryFlags.Contains("quest:17")?2:4))||n.Phase<=PcNamekFusionPhase.Repeat&&(!s.StoryFlags.Contains("quest:2")||s.StoryFlags.Contains("quest:1")))throw new InvalidDataException("Invalid fusion branch flags.");
        if(!validMessage||n.Phase>=PcNamekFusionPhase.FusionDialogue&&n.Parameter==0||n.Phase>=PcNamekFusionPhase.BeforeDende&&(s.NamekField is null||!s.NamekField.RemovedNpcs.IsSupersetOf(new[]{95,96})||new[]{16,17}.Any(i=>!s.StoryFlags.Contains("quest:"+i)))||n.Phase==PcNamekFusionPhase.Flash&&s.Party.Any(p=>(p.RosterIdentity??p.Curve)==11&&!p.Unavailable&&p.Hp>0&&(p.BodyFlags is null||(p.BodyFlags.Value&0xC0)==0xC0)))throw new InvalidDataException("Invalid fusion consequence.");
    }
}
public static class PcNamekFusionRenderer
{
    public static byte[] Render(PcSession s)
    {
        var image=s.RenderNamekFusionFilm();if(image is not null)return image;
        image=PcFieldRenderer.Render(s,256,239);var n=s.State.Story!.NamekFusion!;
        // Native65 alternates the original palette with white every four ticks.
        if(n.Phase==PcNamekFusionPhase.Flash&&(n.Timer&4)==0)for(var i=0;i<image.Length;i+=4)image[i]=image[i+1]=image[i+2]=255;
        return image;
    }
}
