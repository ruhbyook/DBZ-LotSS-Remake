namespace DbzLotss.RemakeRuntime;

// Ordinary field encounters (01B0), repeat requests (01B1) and the resettable
// low frame counter51 are distinct from the unreset field frame4F.
public sealed class PcNamekChaseField
{
    public int Encounters { get; set; }
    public int Repeats { get; set; }
    public ushort Counter { get; set; }=1;
    public bool FollowingRequested { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcIslandArrival? IslandArrival {get;set;}
}
public static class PcNamekChaseRules
{
    public static int Request(int encounters,int repeats,byte fieldClock,bool started,bool arrived)
        =>!started||arrived||encounters<3||encounters<5&&(fieldClock&1)==0?0:repeats==3?63:61;
}
public enum PcNamekChasePhase { Battle,Escape,LeadAway,MoveXSetup,MoveX,MoveYSetup,MoveY,Wait,EscapeEntry,EscapeReturn,LeadEntry,LeadReturn,IslandLandSetup,IslandLanding }
public sealed class PcNamekChaseState
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool RepeatMovie {get;set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? EscapeFrame {get;set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcIslandLeadState? Island {get;set;}
    public PcNamekChasePhase Phase { get; set; }
    public int Sequence { get; set; }
    public int OriginX { get; set; }
    public int OriginY { get; set; }
    public bool WasFlying { get; set; }
    public int Remaining { get; set; }
    public int Direction { get; set; }
    public int StepsX { get; set; }
    public int StepsY { get; set; }
    public PcFighter? Opponent { get; set; }
    public int Rounds { get; set; }
}
public sealed partial class PcSession
{
    private bool InNamekChase=>State.Story?.Chase is not null;
    private bool NamekChaseNeedsTicks=>IslandLeadNeedsTicks||RepeatEscapeNeedsTicks||State.Story?.Chase?.Phase is PcNamekChasePhase.MoveXSetup or PcNamekChasePhase.MoveX or PcNamekChasePhase.MoveYSetup or PcNamekChasePhase.MoveY or PcNamekChasePhase.Wait;
    private void AdvanceNamekFieldCounter()
    {
        if(State.Map!=24||State.RoomDoor is not null)return;
        var field=BindNamekChaseField();field.Counter=FrameCounter;
    }
    private bool TryNamekChaseEncounter()
    {
        if(State.Map!=24||State.RoomDoor is not null)return false;
        var field=BindNamekChaseField();var request=PcNamekChaseRules.Request(field.Encounters,field.Repeats,unchecked((byte)(FieldDrawClock+2)),QuestFlag(0),QuestFlag(8));
        if(request==0){field.Encounters=(field.Encounters+1)&255;return false;}
        if(request==63){field.Repeats=0;field.Encounters=0;State.EncounterRate=0;State.Region=0; State.FieldEncounterInitialized=false;}
        else field.Repeats++;
        State.PendingFieldScript=request;StartPendingStory();return true;
    }
    private void BeginNamekChase()
    {
        if(State.Map!=24||State.RoomDoor is not null||State.PendingFieldScript is not(61 or 63)||State.ChaseField is not{} field||field.FollowingRequested)throw new InvalidOperationException("No Frieza chase request.");
        var final=State.PendingFieldScript==63;State.PendingFieldScript=null;field.Encounters=0;
        var n=new PcNamekChaseState{OriginX=State.X,OriginY=State.Y,WasFlying=State.Flying,Sequence=final?4:field.Repeats,Phase=PcNamekChasePhase.Battle};
        State.Story=new(){Stage=PcStoryStage.NamekChase,Chase=n};CleanupNamekFieldRecords();
        if(final){QuestFlag(16,true);QuestFlag(17,true);}
        var island=final&&IslandData is not null?CreateIslandLeadState():null;
        BeginBattleCore(89);
        if(!final)return;
        // 03:DC5F / E160: the fourth appearance is message279 and a
        // living-opponent field return before any combat round or XP scan.
        n.Opponent=CloneFighter(State.Battle!.Enemies.Single());RestoreBattlePower();foreach(var p in State.Party)p.BattleDefense=null;
        State.Battle=null;State.Phase=PcPhase.Field;n.Phase=PcNamekChasePhase.LeadAway;State.Story.Scene=new(){Kind=PcEarlySceneKind.NamekChase};
        if(island is not null)StartIslandLead(island);else StartMessage(279);
    }
    private void TryNamekChaseRoundExit()
    {
        if(State.Phase!=PcPhase.Battle||State.Story?.Chase is not{Phase:PcNamekChasePhase.Battle} n||State.Battle is not{Encounter:89,Round:>=2} battle||battle.EventCursor!=battle.Events.Count)return;
        n.Opponent=CloneFighter(battle.Enemies.Single());n.Rounds=battle.Round-1;RestoreBattlePower();RemoveVegetaSupport(battle);foreach(var p in State.Party)p.BattleDefense=null;
        State.Battle=null;State.Phase=PcPhase.Field;n.Phase=PcNamekChasePhase.Escape;State.Story.Scene=new(){Kind=PcEarlySceneKind.NamekChase};if(!TryBeginRepeatEscape())StartMessage(274);
    }
    private void CompleteNamekChaseVictory()
    {
        var n=State.Story!.Chase!;var b=State.Battle!;n.Opponent=CloneFighter(b.Enemies.Single());n.Rounds=b.Round;RestoreBattlePower();RemoveVegetaSupport(b);foreach(var p in State.Party)p.BattleDefense=null;
        State.Battle=null;State.Phase=PcPhase.Field;FinishNamekChaseReturn();
    }
    private void FinishNamekChaseReturn(bool preserveCounter=false)
    {
        CleanupNamekFieldRecords();State.NamekField??=new();State.NamekField.RemovedNpcs.Add(100);State.NamekField.GuardsComplete=true;
        State.EncounterDelay=59;
        // The complete original repeat return preserves51; the old owner
        // reset it after the caption. Keep old saved continuations canonical.
        if(!preserveCounter)ResetFrameCounterLow(1);else State.ChaseField!.Counter=FrameCounter;
        State.Story=null;
    }
    private void ContinueNamekChaseDialogue()
    {
        var n=State.Story!.Chase!;
        if(n.Phase==PcNamekChasePhase.Escape){if(!TryBeginRepeatEscapeReturn())FinishNamekChaseReturn();return;}
        if(n.Phase!=PcNamekChasePhase.LeadAway)throw new InvalidOperationException("No chase dialogue continuation.");
        if(BeginIslandReturn())return;
        State.Flying=true;n.Phase=PcNamekChasePhase.MoveXSetup;
    }
    private void TickNamekChase()
    {
        if(TickIslandLead()||TickRepeatEscape())return;
        var n=State.Story!.Chase!;State.Ticks++;
        switch(n.Phase)
        {
            case PcNamekChasePhase.MoveXSetup:n.Remaining=Math.Abs(2176-State.X)/4;n.Direction=State.X<=2176?3:2;n.Phase=PcNamekChasePhase.MoveX;break;
            case PcNamekChasePhase.MoveX:
                if(n.Remaining--==0){n.Remaining=0;n.Phase=PcNamekChasePhase.MoveYSetup;break;}
                State.X+=n.Direction==3?4:-4;State.Facing=n.Direction;n.StepsX++;break;
            case PcNamekChasePhase.MoveYSetup:n.Remaining=Math.Abs(2688-State.Y)/4;n.Direction=State.Y<=2688?0:1;n.Phase=PcNamekChasePhase.MoveY;break;
            case PcNamekChasePhase.MoveY:
                if(n.Remaining--==0){n.Remaining=32;State.Flying=false;State.Facing=1;n.Phase=PcNamekChasePhase.Wait;break;}
                State.Y+=n.Direction==0?4:-4;State.Facing=n.Direction;n.StepsY++;break;
            case PcNamekChasePhase.Wait:
                if(--n.Remaining!=0)break;
                QuestFlag(22,false);QuestFlag(23,false);CleanupNamekFieldRecords();State.ChaseField!.FollowingRequested=true;ResetFrameCounterLow(1);
                // Retain the exact next command11/group55 request. Its battle
                // callbacks and following forms are the next native owner.
                State.Story=null;State.PendingFieldScript=63;break;
            default:throw new InvalidOperationException("No timed chase phase.");
        }
    }
    private static void ValidateNamekChaseField(PcSave s)
    {
        if(s.ChaseField is{} f&&(f.Encounters is <0 or >255||f.Repeats is <0 or >3||f.FollowingRequested&&(f.Encounters!=0||f.Repeats!=0||f.IslandArrival is null&&(f.Counter&255)!=1||s.Map!=24||s.RoomDoor is not null||s.PendingFieldScript!=63||s.Story is not null||s.Flying||s.Facing!=1||s.X is <2173 or >2179||s.Y is <2685 or >2691||s.StoryFlags.Contains("quest:22")||s.StoryFlags.Contains("quest:23"))))throw new InvalidDataException("Invalid saved chase counters/request.");
    }
    private static void ValidateNamekChase(PcSave s,PcGameData data)
    {
        ValidateIslandLead(s,data);ValidateRepeatEscape(s,data);var n=s.Story!.Chase;
        if(n is null||!Enum.IsDefined(n.Phase)||s.Map!=24||s.RoomDoor is not null||s.PendingFieldScript is not null||s.FirstFriezaField is not null||s.ChaseField is not{} f||f.FollowingRequested||f.Encounters!=0||n.Sequence is <1 or >4||s.Story.RemainingTicks!=0||!s.StoryFlags.Contains("quest:0")||s.StoryFlags.Contains("quest:8"))throw new InvalidDataException("Invalid chase owner.");
        if(typeof(PcStoryState).GetProperties().Any(p=>p.Name is not(nameof(PcStoryState.Chase) or nameof(PcStoryState.Scene) or nameof(PcStoryState.Stage) or nameof(PcStoryState.RemainingTicks))&&p.GetValue(s.Story) is not null))throw new InvalidDataException("Conflicting chase owner.");
        if(n.Sequence==4?f.Repeats!=0||n.Phase is PcNamekChasePhase.Battle or PcNamekChasePhase.Escape:f.Repeats!=n.Sequence||n.Phase is not(PcNamekChasePhase.Battle or PcNamekChasePhase.Escape or PcNamekChasePhase.EscapeEntry or PcNamekChasePhase.EscapeReturn))throw new InvalidDataException("Invalid repeated/final chase phase.");
        if(n.Phase==PcNamekChasePhase.Battle)
        {if(s.Phase is not(PcPhase.Battle or PcPhase.Victory or PcPhase.Defeat)||s.Battle is not{Encounter:89}||s.Dialogue is not null||s.Story.Scene is not null||s.X!=n.OriginX||s.Y!=n.OriginY||s.Flying!=n.WasFlying||n.Opponent is not null||n.Rounds!=0)throw new InvalidDataException("Invalid chase battle.");}
        else
        {
            if(s.Phase!=PcPhase.Field||s.Battle is not null||s.Story.Scene is not{Kind:PcEarlySceneKind.NamekChase,Frames:0,Step:0,Timer:0,PlayerX:0,PlayerY:0,Takeoff:0,ExitFadeTicks:0,Departure:null} scene||scene.Actors.Count!=0||n.Opponent is not{Hp:>0}||!EnemyHasIdentity(n.Opponent,100))throw new InvalidDataException("Invalid chase field result.");
            var script=n.Phase==PcNamekChasePhase.Escape?274:n.Phase==PcNamekChasePhase.LeadAway?279:0;
            if(script==0?s.Dialogue is not null:s.Dialogue is not{} d||d.Script!=script||d.Npc is not null||d.PendingGift is not null||d.Choice is not null||d.UnportedEvent is not null||d.WaitTicks!=0||d.SourceKind is not null||d.SourceValue is not null||d.TargetValue is not null||d.StopBeforeOperation is not null||d.Money!=0)throw new InvalidDataException("Invalid chase dialogue.");
            if(n.Phase is(PcNamekChasePhase.Escape or PcNamekChasePhase.EscapeEntry or PcNamekChasePhase.EscapeReturn)&&(n.Rounds<1||s.X!=n.OriginX||s.Y!=n.OriginY||s.Flying!=n.WasFlying))throw new InvalidDataException("Invalid one-round escape.");
        }
        if(n.OriginX<16||n.OriginY<16||n.OriginX>data.Map(24).Width-16||n.OriginY>data.Map(24).Height-16||n.Remaining<0||n.Remaining>Math.Max(data.Map(24).Width,data.Map(24).Height)/4||n.Direction is <0 or >3||n.StepsX<0||n.StepsY<0)throw new InvalidDataException("Invalid chase movement.");
        if(n.Sequence<4&&(n.Remaining!=0||n.Direction!=0||n.StepsX!=0||n.StepsY!=0)||n.Phase is(PcNamekChasePhase.Escape or PcNamekChasePhase.EscapeEntry or PcNamekChasePhase.EscapeReturn)&&n.Rounds!=1)throw new InvalidDataException("Invalid repeat-only movement/round fields.");
        if(n.Phase==PcNamekChasePhase.Battle&&s.Battle is{} b&&(b.Round is <1 or >2||b.Round==2&&(s.Phase!=PcPhase.Battle||b.EventCursor==b.Events.Count)))throw new InvalidDataException("Invalid chase round boundary.");
        if(n.Sequence==4)
        {
            if(n.Rounds!=0||n.Opponent is not{Hp:1500,Ki:400}||!s.StoryFlags.Contains("quest:16")||!s.StoryFlags.Contains("quest:17"))throw new InvalidDataException("Invalid no-round fourth introduction.");
            if(n.Island is not null)return;
            var totalX=Math.Abs(2176-n.OriginX)/4;var totalY=Math.Abs(2688-n.OriginY)/4;
            var remaining=n.Phase==PcNamekChasePhase.MoveX?totalX-n.StepsX:n.Phase==PcNamekChasePhase.MoveY?totalY-n.StepsY:n.Phase==PcNamekChasePhase.Wait?n.Remaining:0;
            if(n.Remaining!=remaining||n.Phase<=PcNamekChasePhase.MoveX&&(n.StepsY!=0||n.Phase!=PcNamekChasePhase.MoveX&&n.StepsX!=0)||n.Phase>=PcNamekChasePhase.MoveYSetup&&n.StepsX!=totalX||n.Phase==PcNamekChasePhase.Wait&&n.StepsY!=totalY)throw new InvalidDataException("Invalid native3B segment counters.");
            var dx=n.OriginX<=2176?1:-1;var dy=n.OriginY<=2688?1:-1;
            if(n.StepsX>Math.Abs(2176-n.OriginX)/4||n.StepsY>Math.Abs(2688-n.OriginY)/4||s.X!=n.OriginX+dx*n.StepsX*4||s.Y!=n.OriginY+dy*n.StepsY*4||n.Phase==PcNamekChasePhase.Wait&&(n.Remaining is <1 or >32||s.Flying||s.Facing!=1)||n.Phase is PcNamekChasePhase.MoveXSetup or PcNamekChasePhase.MoveX or PcNamekChasePhase.MoveYSetup or PcNamekChasePhase.MoveY&&!s.Flying)throw new InvalidDataException("Invalid native3B movement future.");
        }
    }
}
