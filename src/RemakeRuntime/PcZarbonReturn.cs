namespace DbzLotss.RemakeRuntime;
public sealed record PcFlightSegment(int Direction,int Speed,int Duration);
public sealed class PcZarbonReturnData
{
    public PcFlightSegment[][] Routes { get; set; }=[];
    public byte[] TransitionPoses { get; set; }=[];
    public byte[] StreakPoses { get; set; }=[];
    public byte[] ShadowHeights { get; set; }=[];
    public int ShadowColumns { get; set; }
    public string Player(int pose,bool mirror=false)=>$"story/namek/zarbon-return/player/{pose}{(mirror?"-mirror":"")}";
    public string Streak(int direction)=>$"story/namek/zarbon-return/streak/{direction}";
    public string Pod { get; set; }="story/namek/zarbon-return/pod";
}
public enum PcZarbonReturnPhase { BeforeFlight, FirstTakeoff, FirstFlight, Landing, Bulma, BeforeSecondFlight, SecondTakeoff, SecondFlight, RelocationFade, FieldFade, BeforePods, PodSetup, PodFlight, ArrivalSceneRequest, CaptionFadeOut, CaptionFadeIn, SpaceCaption, SpaceExit }
public sealed class PcScriptedFlight
{
    public int Stage { get; set; }
    public int Segment { get; set; }
    public int Remaining { get; set; }
    public bool Advance(PcFlightSegment[] route,out int dx,out int dy,out int? facing)
    {
        dx=dy=0;facing=null;
        if(Stage==0){Stage=1;return false;}
        if(Stage==1){if(Segment==route.Length)return true;Remaining=route[Segment++].Duration;Stage=2;return false;}
        if(Stage!=2)throw new InvalidDataException("Invalid scripted-flight stage.");
        if(--Remaining==0){Stage=1;return false;}
        var step=route[Segment-1];facing=step.Direction;
        if(step.Direction<2)dy=step.Direction==0?step.Speed:-step.Speed;else dx=step.Direction==3?step.Speed:-step.Speed;
        return false;
    }
}
public sealed class PcFlightTransition
{
    public bool Landing { get; set; }
    public int Stage { get; set; }
    public int Wait { get; set; }
    public int Offset { get; set; }
    public int Pose { get; set; }
    public bool Advance(PcGameData d,int facing,int clock)
    {
        switch(Stage)
        {
            case 0:Offset=Landing?24:0;if(Landing)Pose=d.Zarbon.Return.TransitionPoses[facing]+2;Stage=1;break;
            case 1:if(++Wait==16){Wait=0;Stage=2;}break;
            case 2:
                if(Landing){if((clock&1)!=0&&--Offset<=8){Stage=4;Pose=d.WalkingPoses[facing];}}
                else if(++Offset>8){Pose=d.Zarbon.Return.TransitionPoses[facing];Stage=4;}break;
            case 4:
                if((clock&1)!=0){Offset+=Landing?-1:2;if(Landing?Offset==0:Offset>24)Stage=5;}break;
            case 5:if(++Wait==(Landing?2:16)){Wait=0;Stage=6;}break;
            case 6:if(Landing)Pose=d.WalkingPoses[facing];return true;
            default:throw new InvalidDataException("Invalid flight-transition stage.");
        }
        return false;
    }
}
public sealed class PcZarbonReturnState
{
    public PcZarbonReturnPhase Phase { get; set; }
    public int Timer { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int DispatchTicks { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int BulmaOpeningTicks { get; set; }
    public bool FirstObjectRemoved { get; set; }
    public bool SilentTravel { get; set; }
    public PcFlightTransition? Transition { get; set; }
    public PcScriptedFlight? Route { get; set; }
    public int PodOffset { get; set; }
}
public sealed partial class PcSession
{
    private bool ZarbonReturnNeedsTicks=>State.Story?.Zarbon?.Phase==PcZarbonPhase.FlightRequest||State.Story?.Zarbon?.Return is{} r&&(r.Phase is not(PcZarbonReturnPhase.Bulma or PcZarbonReturnPhase.SpaceCaption)||r.BulmaOpeningTicks>0);
    private void BeginZarbonReturn()
    {var n=State.Story!.Zarbon!;n.Phase=PcZarbonPhase.Aftermath;n.Return=new();}
    private void TickZarbonReturn()
    {
        var n=State.Story!.Zarbon!;var r=n.Return!;State.Ticks++;
        void Transition(PcZarbonReturnPhase phase,bool landing=false){r.Phase=phase;r.Transition=new(){Landing=landing,Pose=Data.StandingPoses[State.Facing]};}
        void Route(PcZarbonReturnPhase phase){r.Phase=phase;r.Route=new();r.Transition=null;r.DispatchTicks=1;State.Flying=true;}
        switch(r.Phase)
        {
            case PcZarbonReturnPhase.BeforeFlight:
                if(++r.Timer==16){r.Timer=0;r.FirstObjectRemoved=true;Transition(PcZarbonReturnPhase.FirstTakeoff);}break;
            case PcZarbonReturnPhase.FirstTakeoff:case PcZarbonReturnPhase.SecondTakeoff:
                if(r.Transition!.Advance(Data,State.Facing,unchecked((int)(State.Ticks-1))))Route(r.Phase==PcZarbonReturnPhase.FirstTakeoff?PcZarbonReturnPhase.FirstFlight:PcZarbonReturnPhase.SecondFlight);break;
            case PcZarbonReturnPhase.FirstFlight:case PcZarbonReturnPhase.SecondFlight:
                if(r.DispatchTicks>0){r.DispatchTicks--;break;}
                var first=r.Phase==PcZarbonReturnPhase.FirstFlight;
                if(r.Route!.Advance(Data.Zarbon.Return.Routes[first?0:1],out var dx,out var dy,out var facing))
                {
                    r.Route=null;
                    if(first){Transition(PcZarbonReturnPhase.Landing,true);r.DispatchTicks=2;}
                    else{for(var flag=24;flag<32;flag++)QuestFlag(flag,true);State.Flying=false;r.Phase=PcZarbonReturnPhase.RelocationFade;r.Timer=0;}
                }
                else{State.X=(State.X+dx)&65535;State.Y=(State.Y+dy)&65535;if(facing is{} direction)State.Facing=direction;}
                break;
            case PcZarbonReturnPhase.Landing:
                if(r.DispatchTicks>0){r.DispatchTicks--;break;}
                if(r.Transition!.Advance(Data,State.Facing,unchecked((int)(State.Ticks-1)))){r.Transition=null;State.Flying=false;r.Phase=PcZarbonReturnPhase.Bulma;r.BulmaOpeningTicks=1;}break;
            case PcZarbonReturnPhase.Bulma:
                if(++r.BulmaOpeningTicks==10)State.Ticks--;
                if(r.BulmaOpeningTicks==13){r.BulmaOpeningTicks=0;StartMessage(238);}
                break;
            case PcZarbonReturnPhase.BeforeSecondFlight:
                if(++r.Timer==16){r.Timer=0;Transition(PcZarbonReturnPhase.SecondTakeoff);}break;
            case PcZarbonReturnPhase.RelocationFade:
                if(++r.Timer==33)
                {
                    CleanupNamekFieldRecords();State.Map=16;SeedFieldTravel(16);State.X=2176;State.Y=896;State.Facing=0;State.WorldPlayerGroup=1;State.RoomDoor=null;State.NamekField=null;State.GuruRoom=null;State.CaveProgress=null;State.Region=0; State.FieldEncounterInitialized=false;State.EncounterRate=0;State.LastMovedTick=-1;
                    r.Timer=0;r.Phase=PcZarbonReturnPhase.FieldFade;
                }break;
            case PcZarbonReturnPhase.FieldFade:if(++r.Timer==33){r.Timer=0;r.Phase=PcZarbonReturnPhase.BeforePods;}break;
            case PcZarbonReturnPhase.BeforePods:if(++r.Timer==32){r.Timer=0;r.Phase=PcZarbonReturnPhase.PodSetup;}break;
            case PcZarbonReturnPhase.PodSetup:r.Phase=PcZarbonReturnPhase.PodFlight;break;
            case PcZarbonReturnPhase.PodFlight:
                if((r.PodOffset+=2)==192)r.Phase=PcZarbonReturnPhase.ArrivalSceneRequest;break;
            case PcZarbonReturnPhase.ArrivalSceneRequest:r.Phase=PcZarbonReturnPhase.CaptionFadeOut;r.Timer=1;break;
            case PcZarbonReturnPhase.CaptionFadeOut:
                if(++r.Timer==Data.VegetaDeparture.FadeOut.Length)
                {
                    // 03:C1BF retires the five actors at scene88,not at request08.
                    r.PodOffset=0;r.Timer=0;r.Phase=PcZarbonReturnPhase.CaptionFadeIn;
                    State.Map=20;State.Story!.Scene=new(){Kind=PcEarlySceneKind.NamekZarbonSpaceCaption};
                }break;
            case PcZarbonReturnPhase.CaptionFadeIn:
                if(++r.Timer==33){r.Timer=0;r.Phase=PcZarbonReturnPhase.SpaceCaption;StartMessage(120);}break;
            case PcZarbonReturnPhase.SpaceExit:
                if(++r.Timer==Data.VegetaDeparture.FadeOut.Length)RestoreGokuOnShip();break;
            default:throw new InvalidOperationException("No timed post-Zarbon return phase.");
        }
    }
    private void ContinueZarbonReturnDialogue()
    {
        var r=State.Story!.Zarbon!.Return!;
        if(r.Phase==PcZarbonReturnPhase.SpaceCaption){r.Timer=0;r.Phase=PcZarbonReturnPhase.SpaceExit;return;}
        if(r.Phase!=PcZarbonReturnPhase.Bulma)throw new InvalidOperationException("No post-Zarbon dialogue.");
        r.SilentTravel=true;r.Timer=0;r.Phase=PcZarbonReturnPhase.BeforeSecondFlight;
    }
    private static void ValidateZarbonReturn(PcSave s,PcGameData d)
    {
        var n=s.Story!.Zarbon!;var r=n.Return;
        if(r is null||!Enum.IsDefined(r.Phase)||n.Victories!=2||s.Phase!=PcPhase.Field||s.Battle is not null||s.PendingFieldScript is not null||s.RoomDoor is not null||!s.StoryFlags.Contains("quest:2")||s.Story.RemainingTicks!=0||(r.Phase>=PcZarbonReturnPhase.CaptionFadeIn?s.Story.Scene is not{Kind:PcEarlySceneKind.NamekZarbonSpaceCaption,Frames:0,Step:0,Timer:0,PlayerX:0,PlayerY:0,Takeoff:0,ExitFadeTicks:0,Departure:null} scene||scene.Actors.Count!=0:s.Story.Scene is not null)||s.Story.Guru is not null||s.Story.Bobo is not null||s.Story.Fairy is not null||s.Story.CaveQuest is not null||s.Story.FieldReturn is not null||s.Story.Cutaway is not null||s.Story.Piccolo is not null||s.Story.Gravity is not null||s.Story.GokuShip is not null||s.Story.Dodoria is not null||s.Story.Cui is not null||s.Story.Child is not null||s.Story.Village is not null||s.Story.Survivors is not null||s.Story.Namek is not null||s.Story.Saiyan is not null||s.Story.Recruitment is not null)throw new InvalidDataException("Invalid Zarbon aftermath owner.");
        var relocated=r.Phase>=PcZarbonReturnPhase.FieldFade;var afterSecond=r.Phase>=PcZarbonReturnPhase.RelocationFade;
        if(s.Map!=(r.Phase>=PcZarbonReturnPhase.CaptionFadeIn?20:relocated?16:11)||relocated&&(s.X!=2176||s.Y!=896)||r.FirstObjectRemoved!=(r.Phase!=PcZarbonReturnPhase.BeforeFlight)||r.SilentTravel!=(r.Phase>=PcZarbonReturnPhase.BeforeSecondFlight)||afterSecond&&Enumerable.Range(24,8).Any(i=>!s.StoryFlags.Contains("quest:"+i))||!afterSecond&&s.StoryFlags.Contains("quest:31"))throw new InvalidDataException("Invalid Zarbon aftermath map/flags.");
        var limit=r.Phase switch{PcZarbonReturnPhase.BeforeFlight or PcZarbonReturnPhase.BeforeSecondFlight=>16,PcZarbonReturnPhase.RelocationFade or PcZarbonReturnPhase.FieldFade=>33,PcZarbonReturnPhase.BeforePods=>32,PcZarbonReturnPhase.CaptionFadeIn=>33,PcZarbonReturnPhase.CaptionFadeOut or PcZarbonReturnPhase.SpaceExit=>d.VegetaDeparture.FadeOut.Length,_=>1};
        if(r.Timer<0||r.Phase==PcZarbonReturnPhase.CaptionFadeOut&&r.Timer==0||r.Timer>=limit||r.PodOffset<0||r.PodOffset>192||(r.PodOffset&1)!=0||r.Phase<PcZarbonReturnPhase.PodFlight&&r.PodOffset!=0||r.Phase==PcZarbonReturnPhase.PodFlight&&r.PodOffset>=192||r.Phase is PcZarbonReturnPhase.ArrivalSceneRequest or PcZarbonReturnPhase.CaptionFadeOut&&r.PodOffset!=192||r.Phase>=PcZarbonReturnPhase.CaptionFadeIn&&r.PodOffset!=0)throw new InvalidDataException("Invalid Zarbon aftermath timing.");
        var transition=r.Phase is PcZarbonReturnPhase.FirstTakeoff or PcZarbonReturnPhase.Landing or PcZarbonReturnPhase.SecondTakeoff;
        var route=r.Phase is PcZarbonReturnPhase.FirstFlight or PcZarbonReturnPhase.SecondFlight;
        if(transition!=(r.Transition is not null)||route!=(r.Route is not null))throw new InvalidDataException("Invalid Zarbon flight owner.");
        if(r.DispatchTicks<0||r.DispatchTicks>2||r.DispatchTicks>0&&!(r.Phase==PcZarbonReturnPhase.Landing&&r.Transition is{Stage:0}||r.Phase is PcZarbonReturnPhase.FirstFlight or PcZarbonReturnPhase.SecondFlight&&r.Route is{Stage:0}&&r.DispatchTicks==1))throw new InvalidDataException("Invalid Zarbon flight dispatch.");
        if(r.BulmaOpeningTicks<0||r.BulmaOpeningTicks>12||r.BulmaOpeningTicks>0&&(r.Phase!=PcZarbonReturnPhase.Bulma||s.Dialogue is not null))throw new InvalidDataException("Invalid Bulma window transfer.");
        var flying=r.Phase is PcZarbonReturnPhase.FirstFlight or PcZarbonReturnPhase.Landing or PcZarbonReturnPhase.SecondFlight;
        if(s.Flying!=flying)throw new InvalidDataException("Invalid Zarbon flying state.");
        if(r.Transition is{} t&&((t.Stage is not(0 or 1 or 2 or 4 or 5 or 6))||t.Wait<0||t.Wait>=(t.Stage==5&&t.Landing?2:t.Stage is 1 or 5?16:1)||t.Offset<0||t.Offset>25||t.Pose<0||t.Pose>24||t.Landing!=(r.Phase==PcZarbonReturnPhase.Landing)))throw new InvalidDataException("Invalid Zarbon flight-transition cursor.");
        var x=n.OriginX;var y=n.OriginY;
        if(r.Phase>=PcZarbonReturnPhase.Landing){foreach(var seg in d.Zarbon.Return.Routes[0])Add(seg,(seg.Duration-1));}
        if(r.Phase>=PcZarbonReturnPhase.RelocationFade){foreach(var seg in d.Zarbon.Return.Routes[1])Add(seg,(seg.Duration-1));}
        if(r.Route is{} path)
        {
            var segments=d.Zarbon.Return.Routes[r.Phase==PcZarbonReturnPhase.FirstFlight?0:1];
            if(path.Stage is <0 or >2||path.Segment<0||path.Segment>segments.Length||path.Stage==0&&(path.Segment!=0||path.Remaining!=0)||path.Stage==1&&path.Remaining!=0||path.Stage==2&&(path.Segment==0||path.Remaining<1||path.Remaining>segments[path.Segment-1].Duration))throw new InvalidDataException("Invalid Zarbon route cursor.");
            for(var i=0;i<path.Segment-(path.Stage==2?1:0);i++)Add(segments[i],segments[i].Duration-1);
            if(path.Stage==2)Add(segments[path.Segment-1],segments[path.Segment-1].Duration-path.Remaining);
        }
        if(!relocated&&(s.X!=x||s.Y!=y))throw new InvalidDataException("Invalid Zarbon scripted position.");
        if(r.BulmaOpeningTicks>0?s.Dialogue is not null:r.Phase is PcZarbonReturnPhase.Bulma or PcZarbonReturnPhase.SpaceCaption?s.Dialogue is not{} dialogue||dialogue.Script!=(r.Phase==PcZarbonReturnPhase.Bulma?238:120)||dialogue.SourceValue is not null||dialogue.TargetValue is not null||dialogue.Npc is not null||dialogue.WaitTicks!=0||dialogue.Choice is not null||dialogue.PendingGift is not null||dialogue.UnportedEvent is not null||dialogue.StopBeforeOperation is not null:s.Dialogue is not null)throw new InvalidDataException("Invalid Bulma aftermath dialogue.");
        void Add(PcFlightSegment seg,int count){var delta=seg.Speed*count;if(seg.Direction<2)y+=seg.Direction==0?delta:-delta;else x+=seg.Direction==3?delta:-delta;}
    }
}
