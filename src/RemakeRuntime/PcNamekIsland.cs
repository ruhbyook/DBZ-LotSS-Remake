using System.Text.Json.Serialization;
namespace DbzLotss.RemakeRuntime;

public sealed class PcIslandFrame
{
    // >=0 resolved cinematic artwork; -1 live field; -2 black;
    // -3 retained last caption; -4 independently captured native field layers.
    public int Picture {get;set;}
    public int Overlay {get;set;}=-1;
    public byte Brightness {get;set;}=15;
    public byte Mosaic {get;set;}=1;
    public byte Clock {get;set;}=1;
    public byte Counter {get;set;}=1;
    public byte Action {get;set;}
    public byte MapClockOffset {get;set;}
}
public sealed class PcIslandClip
{
    public PcIslandFrame[] Frames {get;set;}=[];
    public int Prefix {get;set;}
    public int MusicStart {get;set;}
    public int MusicStop {get;set;}
    public byte Clock {get;set;}=1;
    public byte Counter {get;set;}=1;
    public byte[] Backdrop {get;set;}=[];
    public byte[] Window {get;set;}=[];
}
public sealed class PcIslandVariant
{
    public PcIslandClip Entry {get;set;}=new();
    public PcIslandClip Return {get;set;}=new();
    public PcIslandClip Landing {get;set;}=new();
    public PcIslandClip Following {get;set;}=new();
    public PcIslandClip Closing {get;set;}=new();
}
public sealed class PcNamekIslandData
{
    public byte[][] Pictures {get;set;}=[];
    public PcIslandVariant Ground {get;set;}=new();
    public PcIslandVariant Flying {get;set;}=new();
    public void Validate()
    {
        const int length=256*239*4;
        bool Image(byte[]? b)=>b is{Length:length}&&Enumerable.Range(0,length/4).All(i=>b[i*4+3] is 0 or 255);
        bool Clip(PcIslandClip? c,int min,int max,bool caption=false)=>c is not null&&c.Frames is{} f&&f.Length>=min&&f.Length<=max&&
            c.Prefix>=0&&c.Prefix<=16&&c.MusicStart>=0&&c.MusicStart<=f.Length&&c.MusicStop>=0&&c.MusicStop<=c.MusicStart&&c.Clock<=3&&c.Counter<=4&&
            (!caption||Image(c.Backdrop)&&Image(c.Window))&&f.All(x=>x is not null&&x.Picture>=-4&&x.Picture<Pictures.Length&&x.Overlay>=-1&&x.Overlay<Pictures.Length&&x.Brightness<=15&&x.Mosaic is>=1 and<=16&&x.Clock<=3&&x.Counter<=4&&x.Action<=5&&x.MapClockOffset<=1);
        bool Variant(PcIslandVariant? v)=>v is not null&&Clip(v.Entry,180,240,true)&&v.Entry.Prefix==11&&Clip(v.Return,210,250)&&
            v.Return.Frames[0].Picture==-3&&Clip(v.Landing,90,120)&&Clip(v.Following,180,220,true)&&Clip(v.Closing,10,10);
        if(Pictures is not{Length:>0 and<=512}||Pictures.Any(b=>!Image(b))||!Variant(Ground)||!Variant(Flying))
            throw new InvalidDataException("Invalid independent island lead-away artwork.");
    }
}
public sealed class PcFieldLayers
{
    public byte[] Background {get;set;}=[];
    public byte[] Sprites {get;set;}=[];
}
public sealed class PcIslandLeadState
{
    public int? Frame {get;set;}
    public int OriginFacing {get;set;}
    public bool OriginStopped {get;set;}
    public bool OriginTurbo {get;set;}
    public int OriginWalkingPose {get;set;}
    public int OriginSpeed {get;set;}
    public int MotionOriginX {get;set;}
    public int MotionOriginY {get;set;}
    public bool YSetupReady {get;set;}
    public int CameraX {get;set;}
    public int CameraY {get;set;}
    public int SpriteCameraX {get;set;}
    public int SpriteCameraY {get;set;}
    public int TopRow {get;set;}
    public int BottomRow {get;set;}
    public int RamTopRow {get;set;}
    public int RamBottomRow {get;set;}
    public int RamCameraX {get;set;}
    public int RamCameraY {get;set;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public PcFieldLayers? Layers {get;set;}
}
public sealed class PcIslandArrival
{
    public bool FlyingVariant {get;set;}
    public int TopRow {get;set;}
    public int BottomRow {get;set;}
    public int CameraX {get;set;}
    public int CameraY {get;set;}
    public byte[] Overlay {get;set;}=[];
}
public sealed class PcIslandBattleEntry
{
    public bool FlyingVariant {get;set;}
    public int? Frame {get;set;}
    public bool Closing {get;set;}
    public int TopRow {get;set;}
    public int BottomRow {get;set;}
    public int CameraX {get;set;}
    public int CameraY {get;set;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public PcFieldLayers? Layers {get;set;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public byte[]? PreparedOverlay {get;set;}
}
public sealed partial class PcSession
{
    private PcNamekIslandData? IslandData=>Data.NamekGuardCinematic?.Island;
    private PcIslandVariant IslandVariant=>State.Story?.Chase is{} n?(n.WasFlying?IslandData!.Flying:IslandData!.Ground):
        State.Story?.ThirdFrieza?.Island is{FlyingVariant:true}?IslandData!.Flying:IslandData!.Ground;
    private PcIslandClip? IslandCurrentClip=>State.Story?.Chase is{Island:not null} n?n.Phase switch
    {
        PcNamekChasePhase.LeadEntry=>IslandVariant.Entry,PcNamekChasePhase.LeadReturn=>IslandVariant.Return,
        PcNamekChasePhase.IslandLanding=>IslandVariant.Landing,_=>null
    }:State.Story?.ThirdFrieza?.Island is{} b?b.Closing?IslandVariant.Closing:IslandVariant.Following:null;
    private bool IslandLeadNeedsTicks=>State.Story?.Chase is{Island:not null,Phase:not PcNamekChasePhase.LeadAway};
    private bool IslandBattleNeedsTicks=>State.Story?.ThirdFrieza?.Island?.Frame is not null;
    internal bool IslandBattlePresentation=>State.Story?.ThirdFrieza?.Island is not null;
    internal bool IslandOriginView=>State.Story?.Chase is{Island:{Frame:{} f},Phase:PcNamekChasePhase.LeadEntry}&&f<IslandVariant.Entry.Prefix+33;
    internal bool IslandHidesPlayer=>!IslandOriginView&&(State.Story?.Chase?.Island is not null||IslandBattlePresentation||State.ChaseField?.IslandArrival is not null);
    internal int? IslandWalkingPose=>IslandOriginView?State.Story!.Chase!.Island!.OriginWalkingPose:null;
    internal bool? IslandStopped=>IslandOriginView?State.Story!.Chase!.Island!.OriginStopped:null;
    internal bool? IslandTurbo=>IslandOriginView?State.Story!.Chase!.Island!.OriginTurbo:null;
    internal (int X,int Y)? IslandCamera=>State.Story?.Chase?.Island is{} c?(c.CameraX,c.CameraY):
        State.Story?.ThirdFrieza?.Island is{} b?(b.CameraX,b.CameraY):State.ChaseField?.IslandArrival is{} a?(a.CameraX,a.CameraY):null;
    internal (int X,int Y)? IslandSpriteCamera=>State.Story?.Chase is{Island:{} c,Phase:PcNamekChasePhase.MoveXSetup or PcNamekChasePhase.MoveX or PcNamekChasePhase.MoveYSetup or PcNamekChasePhase.MoveY or PcNamekChasePhase.IslandLandSetup}?(c.SpriteCameraX,c.SpriteCameraY):null;
    internal (int Top,int Bottom)? IslandRows=>State.Story?.Chase?.Island is{} c?(c.TopRow,c.BottomRow):State.ChaseField?.IslandArrival is{} a?(a.TopRow,a.BottomRow):State.Story?.ThirdFrieza?.Island is{} b?(b.TopRow,b.BottomRow):null;
    internal bool IslandRetainsNpcList=>State.ChaseField?.IslandArrival is not null||IslandBattlePresentation;
    internal int IslandMapClockOffset=>IslandCurrentFrame?.MapClockOffset??0;
    internal int IslandMosaic=>IslandCurrentFrame is{Picture:-1} f?f.Mosaic:1;
    private PcIslandFrame? IslandCurrentFrame
    {
        get
        {
            var f=State.Story?.Chase?.Island?.Frame??State.Story?.ThirdFrieza?.Island?.Frame;
            return f is{} at&&IslandCurrentClip is{} clip?clip.Frames[at]:null;
        }
    }
    internal byte[]? IslandFieldOverlay=>State.ChaseField?.IslandArrival?.Overlay??State.Story?.ThirdFrieza?.Island?.PreparedOverlay??
        (IslandCurrentFrame is{Overlay:>=0} f?IslandData!.Pictures[f.Overlay]:null);
    public bool IslandCancelCanConfirm=>PcIslandCaptionPresentation.Active(this)&&DialogueWaitingForConfirmation&&State.Dialogue!.Page==1;
    private PcIslandLeadState CreateIslandLeadState()
    {
        var map=Data.Map(State.Map);var stopped=State.FlightMotion?.Stopped??State.LastMovedTick!=State.Ticks;
        var turbo=State.FlightMotion?.Turbo??State.FastFlightTick==State.Ticks;
        return new(){Frame=0,OriginFacing=State.Facing,OriginStopped=stopped,OriginTurbo=turbo,OriginSpeed=State.Flying?(turbo?4:2):1,
            OriginWalkingPose=State.LastMovedTick<0?Data.StandingPoses[State.Facing]:Data.WalkingPoses[State.Facing]+(((State.LastMovedTick+State.FieldClockOffset.GetValueOrDefault())&8)!=0?1:0),
            CameraX=Math.Clamp(State.X-128,0,map.Width-256),RamCameraX=Math.Clamp(State.X-128,0,map.Width-256),
            CameraY=Math.Clamp(State.Y-120,0,map.Height-256),RamCameraY=Math.Clamp(State.Y-120,0,map.Height-256),
            SpriteCameraX=Math.Clamp(State.X-128,0,map.Width-256),SpriteCameraY=Math.Clamp(State.Y-120,0,map.Height-256),
            TopRow=(Math.Clamp(State.Y-120,0,map.Height-256)&~7)-8,RamTopRow=(Math.Clamp(State.Y-120,0,map.Height-256)&~7)-8,
            BottomRow=(Math.Clamp(State.Y-120,0,map.Height-256)&~7)+240,RamBottomRow=(Math.Clamp(State.Y-120,0,map.Height-256)&~7)+240};
    }
    private void StartIslandLead(PcIslandLeadState c)
    {var n=State.Story!.Chase!;n.Island=c;n.Phase=PcNamekChasePhase.LeadEntry;}
    private bool BeginIslandReturn()
    {
        var n=State.Story!.Chase!;if(n.Island is not{} c)return false;
        n.Phase=PcNamekChasePhase.LeadReturn;c.Frame=0;
        var clip=IslandVariant.Return;AdvanceGuardFilmClock(clip.Clock,clip.Counter);return true;
    }
    private void IslandCameraTick()
    {
        var c=State.Story!.Chase!.Island!;c.SpriteCameraX=c.CameraX;c.SpriteCameraY=c.CameraY;c.CameraX=c.RamCameraX;c.CameraY=c.RamCameraY;c.TopRow=c.RamTopRow;c.BottomRow=c.RamBottomRow;
    }
    private void IslandSetRamCamera()
    {
        var c=State.Story!.Chase!.Island!;var map=Data.Map(State.Map);
        var before=c.RamCameraY;var next=Math.Clamp(State.Y-120,0,map.Height-256);
        c.RamCameraX=Math.Clamp(State.X-128,0,map.Width-256);c.RamCameraY=next;
        // 06:EE42/EF9B uploads an eight-pixel strip on alternating four-pixel
        // camera steps. Overscan can expose the previous circular-map row.
        if(next>before&&(next&4)!=0){c.RamBottomRow=(next&~7)+240;c.RamTopRow=c.RamBottomRow-248;}
        else if(next<before&&(next&4)==0){c.RamTopRow=(next&~7)-8;c.RamBottomRow=c.RamTopRow+248;}
    }
    private void IslandFrameAction(PcIslandFrame f)
    {
        var n=State.Story!.Chase!;var c=n.Island!;
        if(f.Action==1)
        {
            var direction=c.OriginFacing;var distance=n.WasFlying?c.OriginSpeed:0;
            State.X+=direction==3?distance:direction==2?-distance:0;State.Y+=direction==0?distance:direction==1?-distance:0;
            IslandSetRamCamera();
        }
        else if(f.Action==2){State.Flying=true;State.WorldPlayerGroup=1;}
        else if(f.Action==3){State.LastMovedTick=-1;State.X&=~7;State.Y&=~7;}
        else if(f.Action==4){State.X=n.OriginX;State.Y=n.OriginY;}
    }
    private bool TickIslandLead()
    {
        if(State.Story?.Chase is not{Island:{} c} n)return false;
        if(n.Phase==PcNamekChasePhase.LeadAway)throw new InvalidOperationException("The island caption waits for input.");
        IslandCameraTick();
        if(IslandCurrentClip is{} clip&&c.Frame is{} f)
        {
            AdvanceGuardFilmClock(clip.Frames[f].Clock,clip.Frames[f].Counter);
            if(f+1<clip.Frames.Length)
            {
                c.Frame=f+1;IslandFrameAction(clip.Frames[f+1]);
                if(n.Phase==PcNamekChasePhase.LeadEntry&&f+1==clip.Prefix)c.Layers=PcFieldRenderer.CaptureLayers(this);
                if(n.Phase==PcNamekChasePhase.LeadEntry&&f+1==clip.Prefix+33)c.Layers=null;
            }
            else if(n.Phase==PcNamekChasePhase.LeadEntry)
            {c.Frame=null;n.Phase=PcNamekChasePhase.LeadAway;StartMessage(279);}
            else if(n.Phase==PcNamekChasePhase.LeadReturn)
            {
                c.Frame=null;c.MotionOriginX=State.X;c.MotionOriginY=State.Y;
                n.Phase=PcNamekChasePhase.MoveXSetup;n.Remaining=Math.Abs(2176-State.X)/4;n.Direction=State.X<=2176?3:2;
            }
            else
            {
                var overlay=clip.Frames[^1].Overlay>=0?IslandData!.Pictures[clip.Frames[^1].Overlay].ToArray():new byte[256*239*4];
                QuestFlag(22,false);QuestFlag(23,false);CleanupNamekFieldRecords();
                State.ChaseField!.IslandArrival=new(){FlyingVariant=n.WasFlying,CameraX=c.CameraX,CameraY=c.CameraY,TopRow=c.TopRow,BottomRow=c.BottomRow,Overlay=overlay};
                State.ChaseField.FollowingRequested=true;State.ChaseField.Counter=FrameCounter;State.Story=null;State.PendingFieldScript=63;
            }
            return true;
        }
        AdvanceGuardFilmClock(1,1);
        switch(n.Phase)
        {
            case PcNamekChasePhase.MoveXSetup:
            case PcNamekChasePhase.MoveX:
                if(n.Remaining==0){n.Phase=PcNamekChasePhase.MoveYSetup;c.YSetupReady=false;break;}
                IslandSetRamCamera();State.X+=n.Direction==3?4:-4;State.Facing=n.Direction;n.StepsX++;n.Remaining--;n.Phase=PcNamekChasePhase.MoveX;break;
            case PcNamekChasePhase.MoveYSetup:
                if(!c.YSetupReady){n.Remaining=Math.Abs(2688-State.Y)/4;n.Direction=State.Y<=2688?0:1;c.YSetupReady=true;break;}
                goto case PcNamekChasePhase.MoveY;
            case PcNamekChasePhase.MoveY:
                if(n.Remaining==0){n.Phase=PcNamekChasePhase.IslandLandSetup;break;}
                IslandSetRamCamera();State.Y+=n.Direction==0?4:-4;State.Facing=n.Direction;n.StepsY++;n.Remaining--;n.Phase=PcNamekChasePhase.MoveY;break;
            case PcNamekChasePhase.IslandLandSetup:
                State.Flying=false;State.Facing=1;State.FlightMotion=null;State.LastMovedTick=-1;
                n.Phase=PcNamekChasePhase.IslandLanding;c.Frame=0;break;
            default:throw new InvalidOperationException("No island flight step.");
        }
        return true;
    }
    internal byte[]? RenderIslandLead()
    {
        if(State.Story?.Chase is not{Island:{} c} n)return null;
        if(n.Phase==PcNamekChasePhase.LeadAway)return IslandVariant.Entry.Backdrop.ToArray();
        if(IslandCurrentFrame is{} frame)return RenderIslandFrame(frame,c.Layers,279);
        return PcFieldRenderer.Render(this,256,239);
    }
    private byte[] RenderIslandFrame(PcIslandFrame f,PcFieldLayers? layers,int script)
    {
        if(f.Picture>=0)return IslandData!.Pictures[f.Picture].ToArray();
        if(f.Picture==-2){var black=new byte[256*239*4];for(var at=3;at<black.Length;at+=4)black[at]=255;return black;}
        if(f.Picture==-3)
        {
            var page=Data.Messages.Single(m=>m.Id==script).Operations.First(o=>o.Kind=="text").Pages![^1];
            return PcIslandCaptionPresentation.ComposePage(this,(script==279?IslandVariant.Entry:IslandVariant.Following).Backdrop.ToArray(),page,false);
        }
        if(f.Picture==-4)
        {
            var image=IslandBattlePresentation?PcFieldRenderer.CaptureLayers(this).Background:layers!.Background.ToArray();PcBoboReturnRenderer.Mosaic(image,256,239,f.Mosaic);
            var sprites=IslandOriginView?PcFieldRenderer.CaptureLayers(this).Sprites:layers!.Sprites;
            for(var at=0;at<image.Length;at+=4)if(sprites[at+3]!=0)sprites.AsSpan(at,4).CopyTo(image.AsSpan(at,4));
            return PcBoboReturnRenderer.Fade(image,f.Brightness);
        }
        return PcBoboReturnRenderer.Fade(PcFieldRenderer.Render(this,256,239),f.Brightness);
    }
    private void BeginIslandBattleEntry(PcIslandArrival arrival)
    {
        var n=State.Story!.ThirdFrieza!;var b=new PcIslandBattleEntry{FlyingVariant=arrival.FlyingVariant,Frame=0,CameraX=arrival.CameraX,CameraY=arrival.CameraY,TopRow=arrival.TopRow,BottomRow=arrival.BottomRow,PreparedOverlay=arrival.Overlay};
        n.Island=b;State.ChaseField!.IslandArrival=null;
        var clip=IslandVariant.Following;AdvanceGuardFilmClock(clip.Clock,clip.Counter);b.Layers=PcFieldRenderer.CaptureLayers(this);
    }
    private bool BeginIslandBattleClosing()
    {
        if(State.Story!.ThirdFrieza!.Island is not{} b)return false;
        b.Closing=true;b.Frame=0;var clip=IslandVariant.Closing;AdvanceGuardFilmClock(clip.Clock,clip.Counter);return true;
    }
    private bool TickIslandBattle()
    {
        if(State.Story?.ThirdFrieza?.Island is not{Frame:{} f} b)return false;
        var clip=b.Closing?IslandVariant.Closing:IslandVariant.Following;
        AdvanceGuardFilmClock(clip.Frames[f].Clock,clip.Frames[f].Counter);
        if(f+1<clip.Frames.Length)
        {b.Frame=f+1;if(!b.Closing&&f+1==33){b.Layers=null;b.PreparedOverlay=null;}}
        else if(!b.Closing){b.Frame=null;StartMessage(280);}
        else
        {
            var n=State.Story.ThirdFrieza;n.Island=null;State.Battle=n.SuspendedBattle!;n.SuspendedBattle=null;
            State.Phase=PcPhase.Battle;State.Story.Scene=null;n.Phase=PcThirdFriezaPhase.ThirdBattle;
        }
        return true;
    }
    internal byte[] RenderIslandBattle()
    {
        var b=State.Story!.ThirdFrieza!.Island!;
        return b.Frame is{} f?RenderIslandFrame((b.Closing?IslandVariant.Closing:IslandVariant.Following).Frames[f],b.Layers,280):IslandVariant.Following.Backdrop.ToArray();
    }
    internal PcDialogueWindow IslandCaptionWindow=>new(1,64,191,(State.Story?.Chase is not null?IslandVariant.Entry:IslandVariant.Following).Window);
    internal bool IslandOwnsMusic=>State.Story?.Chase?.Island is not null||IslandBattlePresentation||State.ChaseField?.IslandArrival is not null;
    internal string? IslandMusic
    {
        get
        {
            if(State.Story?.Chase is{Island:{} c} n)
            {
                if(n.Phase==PcNamekChasePhase.LeadEntry)return c.Frame>=IslandVariant.Entry.MusicStart?"music-2-01":c.Frame<IslandVariant.Entry.MusicStop?PcFieldMusicRules.Select(PcFieldMusicRules.Flags(24),false).Id:null;
                if(n.Phase==PcNamekChasePhase.LeadAway)return "music-2-01";
                if(n.Phase==PcNamekChasePhase.LeadReturn)return c.Frame<IslandVariant.Return.MusicStop?"music-2-01":c.Frame>=IslandVariant.Return.MusicStart?PcFieldMusicRules.Select(PcFieldMusicRules.Flags(24),false).Id:null;
                return PcFieldMusicRules.Select(PcFieldMusicRules.Flags(24),false).Id;
            }
            if(State.Story?.ThirdFrieza?.Island is{} b)return b.Frame is null||b.Closing||b.Frame>=IslandVariant.Following.MusicStart?"music-2-01":b.Frame>=IslandVariant.Following.MusicStop?null:PcFieldMusicRules.Select(PcFieldMusicRules.Flags(24),false).Id;
            return PcFieldMusicRules.Select(PcFieldMusicRules.Flags(24),false).Id;
        }
    }
    private static bool ValidIslandRows(int top,int bottom,int cameraY)=>top>=-8&&(top&7)==0&&bottom-top==248&&Math.Abs(bottom-((cameraY&~7)+240))<=8;
    private static bool ValidIslandLayers(PcFieldLayers? p)=>p is not null&&p.Background.Length==256*239*4&&p.Sprites.Length==256*239*4;
    private static void ValidateIslandLead(PcSave s,PcGameData data)
    {
        var n=s.Story?.Chase;if(n?.Island is not{} c)return;
        var d=data.NamekGuardCinematic?.Island;var v=n.WasFlying?d?.Flying:d?.Ground;
        if(v is null||n.Sequence!=4||n.RepeatMovie||n.EscapeFrame is not null||c.OriginFacing is<0 or>3||c.OriginSpeed is not(1 or 2 or 4)||c.OriginWalkingPose is<0 or>255||
            c.CameraX<0||c.CameraY<0||c.RamCameraX<0||c.RamCameraY<0||c.CameraX>data.Map(24).Width-256||c.CameraY>data.Map(24).Height-256||
            c.RamCameraX>data.Map(24).Width-256||c.RamCameraY>data.Map(24).Height-256)throw new InvalidDataException("Invalid island flight owner.");
        if(n.Phase is not(PcNamekChasePhase.LeadEntry or PcNamekChasePhase.LeadAway or PcNamekChasePhase.LeadReturn or PcNamekChasePhase.MoveXSetup or PcNamekChasePhase.MoveX or PcNamekChasePhase.MoveYSetup or PcNamekChasePhase.MoveY or PcNamekChasePhase.IslandLandSetup or PcNamekChasePhase.IslandLanding)||
            c.OriginSpeed!=(n.WasFlying?(c.OriginTurbo?4:2):1)||c.SpriteCameraX<0||c.SpriteCameraY<0||c.SpriteCameraX>data.Map(24).Width-256||c.SpriteCameraY>data.Map(24).Height-256||
            !ValidIslandRows(c.TopRow,c.BottomRow,c.CameraY)||!ValidIslandRows(c.RamTopRow,c.RamBottomRow,c.RamCameraY))throw new InvalidDataException("Invalid island camera, cache or phase.");
        var clip=n.Phase switch{PcNamekChasePhase.LeadEntry=>v.Entry,PcNamekChasePhase.LeadReturn=>v.Return,PcNamekChasePhase.IslandLanding=>v.Landing,_=>null};
        if(clip is not null?(c.Frame is not{} f||f<0||f>=clip.Frames.Length):c.Frame is not null)throw new InvalidDataException("Invalid island clip cursor.");
        var frozen=n.Phase==PcNamekChasePhase.LeadEntry&&c.Frame>=v.Entry.Prefix&&c.Frame<v.Entry.Prefix+33;
        if(frozen?!ValidIslandLayers(c.Layers):c.Layers is not null)throw new InvalidDataException("Invalid retained island field layers.");
        if(n.Phase is PcNamekChasePhase.LeadEntry or PcNamekChasePhase.LeadAway&&(s.X!=n.OriginX||s.Y!=n.OriginY||s.Flying!=n.WasFlying))throw new InvalidDataException("Invalid island caption origin.");
        if(n.Phase is PcNamekChasePhase.LeadEntry or PcNamekChasePhase.LeadAway&&(n.Remaining!=0||n.StepsX!=0||n.StepsY!=0))throw new InvalidDataException("Invalid island preflight counters.");
        var dx=c.OriginFacing==3?c.OriginSpeed:c.OriginFacing==2?-c.OriginSpeed:0;
        var dy=c.OriginFacing==0?c.OriginSpeed:c.OriginFacing==1?-c.OriginSpeed:0;
        if(!n.WasFlying){dx=0;dy=0;}
        if(n.Phase==PcNamekChasePhase.LeadReturn&&c.Frame is{} returned)
        {
            var px=returned is>=43 and<109?n.OriginX&~7:n.OriginX;
            var py=returned is>=43 and<109?n.OriginY&~7:n.OriginY;
            if(returned>=225){px+=dx;py+=dy;}
            if(s.X!=px||s.Y!=py||s.Facing!=c.OriginFacing||s.Flying!=(returned>=9||n.WasFlying)||n.StepsX!=0||n.StepsY!=0||n.Remaining!=0)throw new InvalidDataException("Invalid island field reconstruction.");
        }
        if(n.Phase is PcNamekChasePhase.MoveXSetup or PcNamekChasePhase.MoveX or PcNamekChasePhase.MoveYSetup or PcNamekChasePhase.MoveY or PcNamekChasePhase.IslandLandSetup or PcNamekChasePhase.IslandLanding)
        {
            var totalX=Math.Abs(2176-c.MotionOriginX)/4;var totalY=Math.Abs(2688-c.MotionOriginY)/4;
            var xPhase=n.Phase is PcNamekChasePhase.MoveXSetup or PcNamekChasePhase.MoveX;
            var yPhase=n.Phase is PcNamekChasePhase.MoveY or PcNamekChasePhase.MoveYSetup&&c.YSetupReady;
            var remaining=xPhase?totalX-n.StepsX:yPhase?totalY-n.StepsY:0;
            if(c.MotionOriginX!=n.OriginX+dx||c.MotionOriginY!=n.OriginY+dy||n.Remaining!=remaining||
                xPhase&&n.StepsY!=0||!xPhase&&n.StepsX!=totalX||n.Phase is PcNamekChasePhase.IslandLandSetup or PcNamekChasePhase.IslandLanding&&n.StepsY!=totalY||
                s.Flying!=(n.Phase!=PcNamekChasePhase.IslandLanding)||n.StepsX<0||n.StepsX>totalX||n.StepsY<0||n.StepsY>totalY||
                s.X!=c.MotionOriginX+(c.MotionOriginX<=2176?4:-4)*n.StepsX||s.Y!=c.MotionOriginY+(c.MotionOriginY<=2688?4:-4)*n.StepsY||
                n.Phase==PcNamekChasePhase.IslandLanding&&(s.Flying||s.Facing!=1))throw new InvalidDataException("Invalid island movement future.");
        }
    }
    private static void ValidateIslandArrival(PcSave s,PcGameData data)
    {
        if(s.ChaseField?.IslandArrival is not{} a)return;
        if(data.NamekGuardCinematic?.Island is null||!s.ChaseField.FollowingRequested||s.Story is not null||s.PendingFieldScript!=63||s.Phase!=PcPhase.Field||
            s.ChaseField.Counter!=unchecked((ushort)(s.Ticks+s.FrameCounterOffset.GetValueOrDefault()))||a.Overlay is not{Length:256*239*4}||!ValidIslandRows(a.TopRow,a.BottomRow,a.CameraY)||Math.Abs(a.CameraX-Math.Clamp(s.X-128,0,data.Map(24).Width-256))>4||
            Math.Abs(a.CameraY-Math.Clamp(s.Y-120,0,data.Map(24).Height-256))>4)throw new InvalidDataException("Invalid island arrival request.");
    }
    private static void ValidateIslandBattle(PcSave s,PcGameData data)
    {
        if(s.Story?.ThirdFrieza?.Island is not{} b)return;
        var v=b.FlyingVariant?data.NamekGuardCinematic?.Island?.Flying:data.NamekGuardCinematic?.Island?.Ground;
        if(v is null||s.Story.ThirdFrieza.Phase!=PcThirdFriezaPhase.Introduction||b.CameraX<0||b.CameraY<0||b.CameraX>data.Map(24).Width-256||b.CameraY>data.Map(24).Height-256||!ValidIslandRows(b.TopRow,b.BottomRow,b.CameraY))throw new InvalidDataException("Invalid island battle entrance.");
        var clip=b.Closing?v.Closing:v.Following;
        if(b.Frame is{} f&&(f<0||f>=clip.Frames.Length)||b.Closing&&b.Frame is null)throw new InvalidDataException("Invalid island battle cursor.");
        var frozen=!b.Closing&&b.Frame is>=0 and<33;
        if(frozen?(!ValidIslandLayers(b.Layers)||b.PreparedOverlay is not{Length:256*239*4}):b.Layers is not null||b.PreparedOverlay is not null)throw new InvalidDataException("Invalid island battle field snapshot.");
    }
}
public static class PcIslandCaptionPresentation
{
    public static bool Active(PcSession g)=>g.State.Story?.Chase is{Island:not null,Phase:PcNamekChasePhase.LeadAway}||
        g.State.Story?.ThirdFrieza is{Island:{Frame:null}};
    public static bool BattleLayoutActive(PcSession g)=>Active(g)||g.State.Story?.Chase is{Island:{Frame:0},Phase:PcNamekChasePhase.LeadReturn}||
        g.State.Story?.ThirdFrieza is{Island:{Frame:0,Closing:true}};
    public static byte[] Compose(PcSession g,byte[] field)=>ComposePage(g,field,g.VisibleDialoguePage!,g.DialogueTextRevealing);
    internal static byte[] ComposePage(PcSession g,byte[] field,PcDialoguePage page,bool revealing)
        =>PcDialogueRenderer.ComposePage(g,field,page with{Family=1},displayFrame:g.FieldDrawClock,continuation:true,revealing:revealing,windowOverride:g.IslandCaptionWindow);
}
