namespace DbzLotss.RemakeRuntime;
public sealed class PcZarbonData
{
    public PcZarbonReturnData Return { get; set; }=new();
    public PcFighter? Vegeta { get; set; }
    public string Image(int type,int pose,int bank)=>$"story/namek/zarbon/{type}/{pose}/{bank}";
}
public enum PcZarbonPhase { BeforeArrival, ArrivalSetup, ArrivalFlight, ArrivalWait, ArrivalLanding, BeforeDialogue, Introduction, FirstBattle, SecondBattle, AfterBattle, FlightRequest, Aftermath, TransformDialogue, TransformAnnouncement, TransformPlayback, FirstIntroduction, IntroductionDispatch, IntroductionWindow }
public sealed class PcZarbonState
{
    public PcZarbonReturnState? Return { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcTransformationState? Transformation { get; set; }
    public PcZarbonPhase Phase { get; set; }
    public int Timer { get; set; }
    public int OriginX { get; set; }
    public int OriginY { get; set; }
    public int ActorX { get; set; }=1000;
    public int ActorY { get; set; }=948;
    public bool BlinkVisible { get; set; }
    public int Victories { get; set; }
}
public sealed partial class PcSession
{
    private bool ZarbonNeedsTicks=>State.Story?.Zarbon?.Phase==PcZarbonPhase.TransformPlayback||ZarbonReturnNeedsTicks||State.Story?.Zarbon is{} n&&n.Phase is PcZarbonPhase.BeforeArrival or PcZarbonPhase.ArrivalSetup or PcZarbonPhase.ArrivalFlight or PcZarbonPhase.ArrivalWait or PcZarbonPhase.ArrivalLanding or PcZarbonPhase.BeforeDialogue or PcZarbonPhase.IntroductionDispatch or PcZarbonPhase.IntroductionWindow;
    private bool TryPostGuruReturn()
    {
        // 03:F7A4->FB07 runs at scene reconstruction,not every movement tick.
        if(State.Map!=11||State.RoomDoor is not null||!QuestFlag(2)||State.Y<980)return false;
        CleanupNamekFieldRecords();State.PendingFieldScript=46;StartPendingStory();return true;
    }
    private void BeginZarbon()
    {
        if(State.PendingFieldScript!=46||State.Map!=11||State.RoomDoor is not null||State.Flying||!QuestFlag(2)||State.Y<980)throw new InvalidOperationException("No post-Guru story return.");
        State.PendingFieldScript=null;State.Story=new(){Stage=PcStoryStage.NamekZarbon,Zarbon=new(){OriginX=State.X,OriginY=State.Y}};
    }
    private void TickZarbon()
    {
        var n=State.Story!.Zarbon!;
        if(n.Phase==PcZarbonPhase.TransformPlayback){if(TickTransformation())FinishZarbonTransformation();return;}
        if(n.Phase==PcZarbonPhase.FlightRequest)BeginZarbonReturn();
        if(n.Phase==PcZarbonPhase.Aftermath){TickZarbonReturn();return;}
        State.Ticks++;
        switch(n.Phase)
        {
            case PcZarbonPhase.BeforeArrival:if(++n.Timer==32){n.Timer=0;QuestFlag(31,false);n.Phase=PcZarbonPhase.ArrivalSetup;}break;
            case PcZarbonPhase.ArrivalSetup:
                // 01:C69B removes one item13 (Vegeta support),if present.
                var card=State.Inventory.FindIndex(i=>i.Id==19);if(card>=0)State.Inventory.RemoveAt(card);
                n.BlinkVisible=true;n.Phase=PcZarbonPhase.ArrivalFlight;break;
            case PcZarbonPhase.ArrivalFlight:
                n.ActorX-=4;n.BlinkVisible=((State.Ticks-1)&1)==0;
                if(n.ActorX<876){n.Phase=PcZarbonPhase.ArrivalWait;n.Timer=0;}break;
            case PcZarbonPhase.ArrivalWait:
                n.BlinkVisible=((State.Ticks-1)&1)==0;if(++n.Timer==49){n.Timer=0;n.Phase=PcZarbonPhase.ArrivalLanding;}break;
            case PcZarbonPhase.ArrivalLanding:
                if(++n.ActorY==984){n.BlinkVisible=false;n.Phase=PcZarbonPhase.BeforeDialogue;n.Timer=0;}break;
            case PcZarbonPhase.BeforeDialogue:
                if(++n.Timer==16){n.Timer=0;n.Phase=PcZarbonPhase.IntroductionDispatch;}break;
            case PcZarbonPhase.IntroductionDispatch:
                if(++n.Timer==6){n.Timer=0;n.Phase=PcZarbonPhase.IntroductionWindow;}break;
            case PcZarbonPhase.IntroductionWindow:
                // The window transfer holds the field clock for one frame.
                if(++n.Timer==7)State.Ticks--;
                if(n.Timer==10){n.Timer=0;n.Phase=PcZarbonPhase.Introduction;StartMessage(235);}break;
            default:throw new InvalidOperationException("No timed Zarbon phase.");
        }
    }
    private void ContinueZarbonDialogue()
    {
        var n=State.Story!.Zarbon!;
        if(n.Phase==PcZarbonPhase.Introduction)
        {
            PlaceConstructedStoryFighter(Data.Zarbon.Vegeta!);n.Phase=PcZarbonPhase.FirstIntroduction;BeginBattleCore(56);StartMessage(236);
        }
        else if(n.Phase==PcZarbonPhase.FirstIntroduction)n.Phase=PcZarbonPhase.FirstBattle;
        else if(n.Phase==PcZarbonPhase.TransformDialogue){n.Phase=PcZarbonPhase.TransformAnnouncement;StartZarbonTransformationText(61);}
        else if(n.Phase==PcZarbonPhase.TransformAnnouncement)
        {if(BeginTransformation(30))n.Phase=PcZarbonPhase.TransformPlayback;else FinishZarbonTransformation();}
        else if(n.Phase==PcZarbonPhase.Aftermath)ContinueZarbonReturnDialogue();
        else if(n.Phase==PcZarbonPhase.AfterBattle)n.Phase=PcZarbonPhase.FlightRequest;
        else throw new InvalidOperationException("Unexpected Zarbon narration.");
    }
    private void ReturnFromZarbonVictory()
    {
        var n=State.Story!.Zarbon!;n.Victories++;
        if(n.Phase==PcZarbonPhase.FirstBattle)
        {
            if(Data.Messages.Any(m=>m.Id==65536+314)){n.Phase=PcZarbonPhase.TransformDialogue;StartZarbonTransformationText(314);}
            else FinishZarbonTransformation(); // Older content has no resolved Zarbon scene.
        }
        else if(n.Phase==PcZarbonPhase.SecondBattle){n.Phase=PcZarbonPhase.AfterBattle;StartMessage(237);}
        else throw new InvalidOperationException("Unexpected Zarbon victory.");
    }
    private void StartZarbonTransformationText(int message)
    {StartMessage(65536+message);State.Dialogue!.SourceKind="actor";State.Dialogue.SourceValue=30;}
    private void FinishZarbonTransformation()
    {var n=State.Story!.Zarbon!;n.Transformation=null;n.Phase=PcZarbonPhase.SecondBattle;BeginBattleCore(57);}
    private bool ZarbonDefeated(DbzLotss.RemakeCore.Battle.BattleRecord[] players,DbzLotss.RemakeCore.Battle.BattleRecord[]? enemies=null,IReadOnlyList<bool>? roundEntry=null)
    {
        bool ChapterDefeated(int map)=>map==24?PcNamekGuardRules.Defeated(players,roundEntry):PcOptionalTrainingRules.Defeated(map,players);
        if(InBountyCourse)return ChapterDefeated(Data.Rooms.Single(r=>r.Door==State.Story!.OptionalTraining!.Door).ExteriorMap);
        // A standalone story has its own party and mission failure rules.
        if(State.ModLocation!=null && State.ModEvent!=null)return false;
        // 05:A136 selects A21C for scenario26hex before consulting the map.
        if (State.Battle is { Encounter: 0x26 } warriorBattle)
        {
            if (PcOptionalTrainingRules.Defeated(9, players)) return true;
            var opponents = enemies ?? warriorBattle.Enemies.Select(fighter => fighter.ToRecord(Data)).ToArray();
            bool Ready(int kind) => opponents.Any(opponent => (opponent.SlotFlags & 64) != 0 &&
                (DbzLotss.RemakeCore.Battle.Power.CardBattlePower.GetOriginalCardAttribute(opponent.CardId) & 127) == kind);
            return !Ready(0x23) || !Ready(0x24);
        }
        if(FirstMapDefeated(players,enemies))return true;
        // 05:A136 resolves interior parents before the chapter table at A15F.
        // The scenario override above retains precedence over this table.
        var chapterMap = State.RoomDoor is {} door
            ? Data.Rooms.Single(room => room.Door == door).ExteriorMap
            : State.Map;
        if (chapterMap is 5 or 8 or 9 or 10 or 11 or 12 or 13 or 15 or 16 or 17 or
            20 or 21 or 22 or 23 or 24 or 25 or 26 or 27)
            return ChapterDefeated(chapterMap);
        if(State.Map==24)return PcNamekGuardRules.Defeated(players);
        if(State.Story?.Stage is not(PcStoryStage.NamekZarbon or PcStoryStage.NamekGinyuField or PcStoryStage.NamekGinyuDuo or PcStoryStage.NamekGinyuParty or PcStoryStage.NamekCopyFrieza or PcStoryStage.NamekFirstFrieza))return false;
        // Map0B selects05:A1EF: first present base-class9 (Gohan) must
        // remain ready. If that class is absent,the source falls back to
        // counting other ready physical records.
        if(State.Story.Stage is PcStoryStage.NamekGinyuField or PcStoryStage.NamekGinyuDuo or PcStoryStage.NamekGinyuParty&&players.FirstOrDefault(p=>p.SlotFlags>=128&&(DbzLotss.RemakeCore.Battle.Power.CardBattlePower.GetOriginalCardAttribute(p.CardId)&127)==0) is{} goku&&((goku.SlotFlags&64)==0||goku.CurrentHp==0))return true;
        var gohan=players.FirstOrDefault(p=>p.SlotFlags>=128&&(DbzLotss.RemakeCore.Battle.Power.CardBattlePower.GetOriginalCardAttribute(p.CardId)&127)==9);
        return gohan is not null?(gohan.SlotFlags&64)==0||gohan.CurrentHp==0:players.All(p=>(p.SlotFlags&0xC0)!=0xC0||p.CurrentHp==0);
    }
    private static void RepairZarbonArrivalVisuals(PcSave state)
    {
        if(state.Story?.Zarbon is{} n&&(n.Phase==PcZarbonPhase.ArrivalFlight&&n.ActorX<1000||n.Phase==PcZarbonPhase.ArrivalWait))
            n.BlinkVisible=((state.Ticks-1)&1)==0;
    }
    private static void ValidateZarbon(PcSave s,PcGameData data)
    {
        var story=s.Story!;var n=story.Zarbon;
        if(n?.Phase==PcZarbonPhase.Aftermath){ValidateZarbonReturn(s,data);return;}
        if(n?.Return is not null)throw new InvalidDataException("Orphaned Zarbon return.");
        if(n is null||!Enum.IsDefined(n.Phase)||s.Map!=11||s.RoomDoor is not null||s.Flying||s.PendingFieldScript is not null||!s.StoryFlags.Contains("quest:2")||s.X!=n.OriginX||s.Y!=n.OriginY||s.Y<980||story.RemainingTicks!=0||story.Scene is not null||story.Guru is not null||story.Bobo is not null||story.Fairy is not null||story.CaveQuest is not null||story.FieldReturn is not null||story.Cutaway is not null||story.Piccolo is not null||story.Gravity is not null||story.GokuShip is not null||story.Dodoria is not null||story.Cui is not null||story.Child is not null||story.Village is not null||story.Survivors is not null||story.Namek is not null||story.Saiyan is not null||story.Recruitment is not null)throw new InvalidDataException("Invalid post-Guru Zarbon owner.");
        var battle=n.Phase is PcZarbonPhase.FirstBattle or PcZarbonPhase.SecondBattle or PcZarbonPhase.FirstIntroduction;
        if(battle?(s.Phase is not(PcPhase.Battle or PcPhase.Victory or PcPhase.Defeat)||s.Battle is not{} b||b.Encounter!=(n.Phase!=PcZarbonPhase.SecondBattle?56:57)||b.Enemies.Count!=1||b.Enemies[0].Id!=(n.Phase!=PcZarbonPhase.SecondBattle?30:31)):s.Phase!=PcPhase.Field||s.Battle is not null)throw new InvalidDataException("Invalid Zarbon fight owner.");
        var transformedText=n.Phase is PcZarbonPhase.TransformDialogue or PcZarbonPhase.TransformAnnouncement;
        var message=n.Phase==PcZarbonPhase.Introduction?235:n.Phase==PcZarbonPhase.FirstIntroduction?236:n.Phase==PcZarbonPhase.AfterBattle?237:n.Phase==PcZarbonPhase.TransformDialogue?65536+314:n.Phase==PcZarbonPhase.TransformAnnouncement?65536+61:0;
        if(message==0?s.Dialogue is not null:s.Dialogue is not{} d||d.Script!=message||d.SourceValue!=(transformedText?30:null)||d.SourceKind!=(transformedText?"actor":null)||d.TargetValue is not null||d.Npc is not null||d.WaitTicks!=0||d.Choice is not null||d.PendingGift is not null||d.UnportedEvent is not null||d.StopBeforeOperation is not null)throw new InvalidDataException("Invalid Zarbon narration.");
        var limit=n.Phase switch{PcZarbonPhase.BeforeArrival=>32,PcZarbonPhase.ArrivalWait=>49,PcZarbonPhase.BeforeDialogue=>16,PcZarbonPhase.IntroductionDispatch=>6,PcZarbonPhase.IntroductionWindow=>10,_=>1};
        var wins=n.Phase is PcZarbonPhase.SecondBattle or PcZarbonPhase.TransformDialogue or PcZarbonPhase.TransformAnnouncement or PcZarbonPhase.TransformPlayback?1:n.Phase is PcZarbonPhase.AfterBattle or PcZarbonPhase.FlightRequest?2:0;
        if(n.Timer<0||n.Timer>=limit||n.Victories!=wins||n.Phase!=PcZarbonPhase.BeforeArrival&&s.StoryFlags.Contains("quest:31"))throw new InvalidDataException("Invalid Zarbon reward/timer stage.");
        var x=n.Phase is PcZarbonPhase.BeforeArrival or PcZarbonPhase.ArrivalSetup?1000:n.Phase==PcZarbonPhase.ArrivalFlight?n.ActorX:872;
        var y=n.Phase is PcZarbonPhase.BeforeArrival or PcZarbonPhase.ArrivalSetup or PcZarbonPhase.ArrivalFlight or PcZarbonPhase.ArrivalWait?948:n.Phase==PcZarbonPhase.ArrivalLanding?n.ActorY:984;
        if(n.ActorX!=x||n.ActorY!=y||n.ActorX is <872 or >1000||(n.ActorX&3)!=0||n.ActorY is <948 or >984)throw new InvalidDataException("Invalid Zarbon arrival position.");
    }
}
