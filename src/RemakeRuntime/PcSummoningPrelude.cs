namespace DbzLotss.RemakeRuntime;
public enum PcSummoningPhase { Intro, FormationFade, Conversation, GuruCutawayRequest }
public sealed record PcSummoningPoint(int X,int Y);
public sealed record PcSummoningActor(int Type,int Pose,int X,int Y);
public sealed class PcSummoningData
{
    public PcSummoningPoint[] Coordinates { get; set; }=[];
    public int[] TypesByCurve { get; set; }=[];
    public int[] Poses { get; set; }=[];
    public string Art(int type,int pose)=>$"story/namek/summoning/{type}/{pose}";
    public static IEnumerable<string> RequiredArt=>new[]{19,20,21,22,23}.SelectMany(t=>new[]{0,1,4,5,6,7}.Select(p=>$"story/namek/summoning/{t}/{p}")).Concat(new[]{0,1}.Select(p=>$"story/namek/summoning/54/{p}"));
}
public sealed class PcSummoningState
{
    public PcSummoningPhase Phase { get; set; }
    public int Timer { get; set; }
    public int OriginX { get; set; }
    public int OriginY { get; set; }
    public int OriginalRosterFlags { get; set; }
    public int[] ReadyOrder { get; set; }=[];
    public PcSummoningActor[] Actors { get; set; }=[];
    public int Conversation { get; set; }
    public int NextCinematic { get; set; }
    public int GuruDoor { get; set; }
}
public sealed partial class PcSession
{
    private bool PendingSummoning=>State.Story is null&&State.Dialogue is null&&State.Phase==PcPhase.Field&&State.Map==16&&State.RoomDoor is null&&State.PendingFieldScript==52;
    private bool SummoningNeedsTicks=>State.Story?.Summoning?.Phase==PcSummoningPhase.FormationFade;
    private void BeginSummoningPrelude()
    {
        if(!PendingSummoning||State.Flying||new[]{10,12,26}.Any(f=>!QuestFlag(f)))throw new InvalidOperationException("No outside summoning request.");
        var active=State.Party.Any(p=>(p.RosterIdentity??p.Curve)==11);var stored=State.StoredParty.SingleOrDefault(p=>p.Curve==11);
        if(!active&&stored is null)throw new NotSupportedException("Summoning requires Dende's existing stored record.");
        var n=new PcSummoningState{OriginX=State.X,OriginY=State.Y,OriginalRosterFlags=Enumerable.Range(3,5).Where(QuestFlag).Sum(f=>1<<f)};
        // Script34 begins STZ D87,set quest02,then opcode2B/identity0B.
        // Opcode2B readies the stored record;it never heals or reconstructs it.
        if(active){if(stored is not null)ReadyStoredStoryFighter(stored);}
        else RestoreStoredStoryFighter(stored!);
        State.PendingFieldScript=null;State.Story=new(){Stage=PcStoryStage.NamekSummoning,Summoning=n};QuestFlag(2,true);State.Ticks++;StartMessage(243);
    }
    private void ContinueSummoningPreludeDialogue()
    {
        var n=State.Story!.Summoning!;
        if(n.Phase==PcSummoningPhase.Intro)
        {
            // Opcode31 is03:E4D1's ready-order capture,not a record store.
            n.ReadyOrder=State.Party.Where(p=>p.ToRecord(Data).SlotFlags>=0xC0).Select(p=>p.RosterIdentity??p.Curve!.Value).ToArray();
            var actors=new List<PcSummoningActor>();
            foreach(var p in State.Party.Take(6))
            {
                var record=p.ToRecord(Data);var curve=record.OriginalRosterIndex;
                if(record.SlotFlags<128||curve is <3 or >7)continue;
                var point=Data.Summoning.Coordinates[actors.Count];var pose=Data.Summoning.Poses[actors.Count];QuestFlag(curve,true);
                actors.Add(new(Data.Summoning.TypesByCurve[curve],pose,point.X,point.Y));
            }
            var cluster=Data.Summoning.Coordinates[^1];actors.Add(new(54,0,cluster.X,cluster.Y));n.Actors=actors.ToArray();
            State.X=1920;State.Y=888;State.Facing=1;State.Flying=false;State.Region=0; State.FieldEncounterInitialized=false;State.EncounterRate=0;State.LastMovedTick=-1;
            n.Phase=PcSummoningPhase.FormationFade;
        }
        else if(n.Phase==PcSummoningPhase.Conversation)
        {
            // Door50/object-group10/index19 are the next scene's selectors,
            // not a claim that the field party has entered Guru's room.
            QuestFlag(3,false);n.Phase=PcSummoningPhase.GuruCutawayRequest;n.GuruDoor=50;n.NextCinematic=25;
        }
        else throw new InvalidOperationException("Unexpected summoning conversation.");
    }
    public static int SummoningConversation(bool krillin,bool yamcha,bool vegeta)=>krillin?(yamcha?(vegeta?244:327):(vegeta?328:329)):(yamcha?(vegeta?323:324):(vegeta?325:326));
    private void TickSummoningPrelude()
    {
        var n=State.Story!.Summoning!;if(n.Phase!=PcSummoningPhase.FormationFade)throw new InvalidOperationException("No timed summoning formation.");
        State.Ticks++;if(++n.Timer<33)return;n.Timer=0;n.Phase=PcSummoningPhase.Conversation;QuestFlag(33,QuestFlag(3));
        n.Conversation=SummoningConversation(QuestFlag(3),QuestFlag(4),QuestFlag(7));StartMessage(n.Conversation);
    }
    private static void NormalizeSummoningBallPosition(PcSave state,PcGameData data)
    {
        var formation=state.Story?.Summoning??state.Story?.Nail?.Prelude;
        if(formation?.Actors is not{Length:>=1 and <=5} actors)return;
        var ball=actors[^1];var old=data.Summoning.Coordinates[actors.Length-1];
        if(ball.Type!=54||ball.Pose!=0||ball.X!=old.X||ball.Y!=old.Y)return;
        // Older saves used the next ally slot. 03:F894 sets X=0014 before
        // 03:F93F reads the sixth, fixed coordinate pair for the Dragon Balls.
        var fixedPoint=data.Summoning.Coordinates[^1];
        actors[^1]=ball with{X=fixedPoint.X,Y=fixedPoint.Y};
    }

    private static void ValidateSummoningPrelude(PcSave s,PcGameData data)
    {
        var story=s.Story!;var n=story.Summoning;
        if(n is null||!Enum.IsDefined(n.Phase)||s.Map!=16||s.RoomDoor is not null||s.Flying||s.WorldPlayerGroup!=1||s.Phase!=PcPhase.Field||s.Battle is not null||s.PendingFieldScript is not null||s.NamekField is not null||s.GokuShipField is not null||s.PiccoloField is not null||story.Scene is not null||story.RemainingTicks!=0||n.OriginX is <0 or >=4096||n.OriginY is <0 or >=4096||n.OriginalRosterFlags<0||(n.OriginalRosterFlags&~248)!=0||n.ReadyOrder is null||n.Actors is null||n.Timer<0||n.Timer>=(n.Phase==PcSummoningPhase.FormationFade?33:1)||(!s.Party.Any(p=>(p.RosterIdentity??p.Curve)==11)&&!StoredStoryRestoreBlocked(s,data,11))||new[]{2,10,12,26}.Any(f=>!s.StoryFlags.Contains("quest:"+f)))throw new InvalidDataException("Invalid outside summoning owner.");
        if(story.CopyFrieza is not null||story.GinyuParty is not null||story.GinyuSolo is not null||story.GokuCapsule is not null||story.GinyuDuo is not null||story.GinyuField is not null||story.GinyuArrival is not null||story.TrainingReturn is not null||story.Zarbon is not null||story.Guru is not null||story.Bobo is not null||story.Fairy is not null||story.CaveQuest is not null||story.FieldReturn is not null||story.Cutaway is not null||story.Piccolo is not null||story.Gravity is not null||story.GokuShip is not null||story.Dodoria is not null||story.Cui is not null||story.Child is not null||story.Village is not null||story.Survivors is not null||story.Namek is not null||story.Saiyan is not null||story.Recruitment is not null)throw new InvalidDataException("Conflicting summoning owners.");
        if(n.Phase==PcSummoningPhase.Intro)
        {if(s.X!=n.OriginX||s.Y!=n.OriginY||n.Actors.Length!=0||n.ReadyOrder.Length!=0||n.Conversation!=0)throw new InvalidDataException("Invalid unprepared summoning party.");}
        else
        {
            if(s.X!=1920||s.Y!=888||n.Actors.Length is <1 or >6||n.ReadyOrder.Distinct().Count()!=n.ReadyOrder.Length||!n.ReadyOrder.SequenceEqual(s.Party.Where(p=>p.ToRecord(data).SlotFlags>=192).Select(p=>p.RosterIdentity??p.Curve!.Value)))throw new InvalidDataException("Invalid summoning formation/order.");
            var members=s.Party.Take(6).Select(p=>p.ToRecord(data)).Where(p=>p.SlotFlags>=128&&p.OriginalRosterIndex is >=3 and <=7).ToArray();
            if(n.Actors.Length!=members.Length+1)throw new InvalidDataException("Invalid summoning scene members.");
            for(var i=0;i<n.Actors.Length;i++)
            {
                var point=i==members.Length?data.Summoning.Coordinates[^1]:data.Summoning.Coordinates[i];var expected=new PcSummoningActor(i==members.Length?54:data.Summoning.TypesByCurve[members[i].OriginalRosterIndex],i==members.Length?0:data.Summoning.Poses[i],point.X,point.Y);
                if(n.Actors[i]!=expected)throw new InvalidDataException("Invalid original summoning actor/position/pose.");
            }
            var flags=n.OriginalRosterFlags|members.Aggregate(0,(v,p)=>v|(1<<p.OriginalRosterIndex));
            if(Enumerable.Range(3,5).Any(f=>s.StoryFlags.Contains("quest:"+f)!=(f==3&&n.Phase==PcSummoningPhase.GuruCutawayRequest?false:(flags&(1<<f))!=0)))throw new InvalidDataException("Invalid summoning roster flags.");
        }
        var message=n.Phase==PcSummoningPhase.Intro?243:n.Phase==PcSummoningPhase.Conversation?n.Conversation:0;
        var krillin=(n.OriginalRosterFlags&8)!=0||s.Party.Take(6).Any(p=>p.ToRecord(data).SlotFlags>=128&&(p.RosterIdentity??p.Curve)==3);
        if(n.Phase>=PcSummoningPhase.Conversation&&(n.Conversation!=SummoningConversation(krillin,s.StoryFlags.Contains("quest:4"),s.StoryFlags.Contains("quest:7"))||s.StoryFlags.Contains("quest:33")!=krillin))throw new InvalidDataException("Invalid conditional summoning dialogue.");
        if(message==0?s.Dialogue is not null:s.Dialogue is not{} d||d.Script!=message||d.SourceValue is not null||d.SourceKind is not null||d.TargetValue is not null||d.Npc is not null||d.WaitTicks!=0||d.PendingGift is not null||d.Choice is not null||d.UnportedEvent is not null||d.StopBeforeOperation is not null)throw new InvalidDataException("Invalid summoning text cursor.");
        if(n.Phase==PcSummoningPhase.GuruCutawayRequest?(n.GuruDoor!=50||n.NextCinematic!=25):(n.GuruDoor!=0||n.NextCinematic!=0))throw new InvalidDataException("Invalid Guru cutaway request.");
    }
}
