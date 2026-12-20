namespace DbzLotss.RemakeRuntime;

public sealed class PcGokuShipData
{
    public string DepartureGround { get; set; }="story/goku-ship/departure-ground";
    public PcGokuShipFrame[] Frames { get; set; }=[];
    public byte[] FrameByWindow { get; set; }=[];
    public string? ViewportImage {get;set;}
    public string[] AscentGroundImages {get;set;}=[];
    public string[] SpaceNearImages {get;set;}=[];
    public string[] SpaceFarImages {get;set;}=[];
    public string? ShadowImage { get; set; }
}
public sealed record PcGokuShipFrame(string Image,int X,int Y);
public enum PcGokuShipPhase { BulmaApproach, BulmaDialogue, Pause, PlayerExit, CinematicOpening, CinematicWait, CinematicLaunch, CinematicDialogue, CinematicExit, ShipFade, ShipDialogue, TrainingFade }
public sealed class PcGokuShipState
{
    public PcGokuShipPhase Phase { get; set; }
    public int Timer { get; set; }
    public int OriginX { get; set; }
    public int OriginY { get; set; }
    public int BulmaPixels { get; set; }
    public PcShipMotionState? Motion { get; set; }
    public PcDialogueState? HiddenDialogue { get; set; }
}
public sealed class PcGokuShipFieldState
{public int[] NamekOrder { get; set; }=[];public byte[] GravityWins { get; set; }=new byte[10];}

public sealed partial class PcSession
{
    private bool gokuShipExitRequested;
    private bool GokuShipAnimatesDialogue=>State.Story?.GokuShip?.Phase is PcGokuShipPhase.CinematicWait or PcGokuShipPhase.CinematicLaunch or PcGokuShipPhase.CinematicDialogue;
    private bool GokuShipNeedsTicks=>State.Story?.Stage==PcStoryStage.NamekGokuShip&&State.Story.GokuShip?.Phase is not(PcGokuShipPhase.BulmaDialogue or PcGokuShipPhase.ShipDialogue);
    private void BeginGokuShipAftermath()
    {
        if(!State.StoredParty.Any(p=>p.Curve==0)||State.Party.Any(p=>p.Curve is null)||State.Map!=9||State.Phase!=PcPhase.Field||State.Dialogue is not null)
            throw new InvalidOperationException("Goku's chapter needs his stored record and the earned Namek party.");
        State.Story=new(){Stage=PcStoryStage.NamekGokuShip,GokuShip=new(){OriginX=State.X,OriginY=State.Y},Scene=new(){Kind=PcEarlySceneKind.NamekGokuShip}};
    }
    private bool TrySuspendGokuShipDialogue(PcDialogueState dialogue)
    {
        if(State.Story?.GokuShip is not{} n||n.Phase is not(PcGokuShipPhase.CinematicWait or PcGokuShipPhase.CinematicLaunch)||dialogue.Script!=126)return false;
        n.HiddenDialogue=dialogue;State.Dialogue=null;return true;
    }
    private void ContinueGokuShipDialogue()
    {
        var n=State.Story!.GokuShip!;
        switch(n.Phase)
        {
            case PcGokuShipPhase.BulmaDialogue:n.Phase=PcGokuShipPhase.Pause;n.Timer=0;break;
            case PcGokuShipPhase.CinematicDialogue:n.Phase=PcGokuShipPhase.CinematicExit;n.Timer=0;break;
            case PcGokuShipPhase.ShipDialogue:State.Story=null;break;
            default:throw new InvalidOperationException("Unexpected Goku ship narration.");
        }
    }
    private void TickGokuShip()
    {
        var n=State.Story!.GokuShip!;var scene=State.Story.Scene!;State.Ticks++;scene.Frames++;var clock=unchecked((int)(State.Ticks-1));
        switch(n.Phase)
        {
            case PcGokuShipPhase.BulmaApproach:
                n.Timer++;if(n.Timer is >=3 and <=114)n.BulmaPixels++;
                if(n.Timer==116){n.Timer=0;n.Phase=PcGokuShipPhase.BulmaDialogue;StartMessage(0x15E);}break;
            case PcGokuShipPhase.Pause:if(++n.Timer==32){n.Timer=0;n.Phase=PcGokuShipPhase.PlayerExit;}break;
            case PcGokuShipPhase.PlayerExit:
                n.Timer++;if(n.Timer is >=3 and <=81){State.Y-=4;State.Facing=1;State.LastMovedTick=State.Ticks;}
                if(n.Timer==83){n.Timer=0;n.Phase=PcGokuShipPhase.CinematicOpening;n.Motion=new(){Window=72};}break;
            case PcGokuShipPhase.CinematicOpening:
                n.Timer++;if(n.Timer>=64&&(clock&7)==0&&--n.Motion!.Window<64){n.Timer=0;n.Motion.Window=48;n.Phase=PcGokuShipPhase.CinematicWait;StartMessage(126);}break;
            case PcGokuShipPhase.CinematicWait:
                if(++n.Timer==64){n.Timer=0;n.Phase=PcGokuShipPhase.CinematicLaunch;}
                break;
            case PcGokuShipPhase.CinematicLaunch:
                if(n.Motion!.Advance(false,clock))
                {n.Phase=PcGokuShipPhase.CinematicDialogue;if(n.HiddenDialogue is not null){State.Dialogue=n.HiddenDialogue;n.HiddenDialogue=null;PumpDialogue();}}
                break;
            case PcGokuShipPhase.CinematicDialogue:
                n.Motion!.Scroll();if(State.Dialogue is null){n.Phase=PcGokuShipPhase.CinematicExit;n.Timer=0;}break;
            case PcGokuShipPhase.CinematicExit:
                n.Motion!.Scroll();if(++n.Timer>=64+Data.VegetaDeparture.FadeOut.Length)RestoreGokuOnShip();break;
            case PcGokuShipPhase.ShipFade:
                if(++n.Timer==33){n.Timer=0;n.Phase=PcGokuShipPhase.ShipDialogue;StartMessage(QuestFlag(1)?0x160:0x15F);}break;
            case PcGokuShipPhase.TrainingFade:
                if(++n.Timer==33)State.Story=null;break;
            default:throw new InvalidOperationException("No timed Goku ship phase.");
        }
    }
    private void RestoreGokuOnShip()
    {
        var order=State.Party.Select(p=>p.Curve!.Value).ToArray();StoreActiveParty();var goku=CloneFighter(State.StoredParty.Single(p=>p.Curve==0));goku.Unavailable=false;
        State.StoryFlags.RemoveWhere(f=>f.StartsWith("quest:",StringComparison.Ordinal)&&int.TryParse(f.AsSpan(6),out var flag)&&flag<128);
        if(Enumerable.Range(128,8).Any(QuestFlag))QuestFlag(1,true);else GrantScriptedLevels(goku,(13-goku.Level)&255);
        State.Party=[goku];State.GokuShipField=new(){NamekOrder=order,GravityWins=State.StoredGravityWins?.ToArray()??new byte[10]};State.StoredGravityWins=null;State.Map=62;State.RoomDoor=159;State.X=76;State.Y=112;State.Facing=0;State.Flying=false;State.WorldPlayerGroup=0;
        State.Region=0; State.FieldEncounterInitialized=false;State.EncounterRate=0;State.EncounterDelay=59;State.LastMovedTick=-1;State.NamekField=null;State.CaveBoulder=null;State.TrainingOpponent=null;
        State.Story=new(){Stage=PcStoryStage.NamekGokuShip,GokuShip=new(){Phase=PcGokuShipPhase.ShipFade},Scene=new(){Kind=PcEarlySceneKind.NamekGokuShip}};
    }
    private bool TryGokuShipRoomExit()
    {
        if(State.GokuShipField is null||State.RoomDoor is not(158 or 159))return false;
        var training=State.RoomDoor==159;State.RoomDoor=training?158:159;State.Map=training?61:62;State.X=training?80:76;State.Y=training?128:112;State.Facing=training?1:0;
        State.Region=0; State.FieldEncounterInitialized=false;State.EncounterRate=0;State.LastMovedTick=-1;
        State.Story=new(){Stage=PcStoryStage.NamekGokuShip,GokuShip=new(){Phase=PcGokuShipPhase.TrainingFade},Scene=new(){Kind=PcEarlySceneKind.NamekGokuShip}};return true;
    }
    private bool TryGokuGravityTrigger()
    {
        if(State.GokuShipField is null||State.RoomDoor!=158)return false;
        var map=Data.Map(State.Map);var x=State.X;var y=State.Y;
        var hit=State.Facing is 2 or 3?map.TerrainAt(x+(State.Facing==2?-8:8),y)==0x43:map.TerrainAt(x-4,y+(State.Facing==0?4:-4))==0x43||map.TerrainAt(x+4,y+(State.Facing==0?4:-4))==0x43;
        if(!hit)return false;
        State.PendingFieldScript=0x45;return true;
    }
    // 06:F98D sends door9F to virtual field15 and door9E to14. 00:8BEF
    // reconstructs those as the opposite room. Active script48 makes02:D97D
    // use the scripted training spawn (128,142), not the walking spawn (80,128).
    private static PcSpawn ShipEscapeDestination(int door)=>door switch
    {159=>new(61,128,142,1),158=>new(62,76,112,1),_=>throw new InvalidDataException("Invalid ship Escape door.")};
    private static int? EscapeDestinationDoor(PcSave state)=>state.GokuShipField is null?null:state.Story?.Escape?.OriginDoor switch{158=>159,159=>158,_=>null};
    private static bool EscapeRoomFlight(PcSave state)=>state.Story is{Stage:PcStoryStage.FieldEscape,Escape:{Phase:PcFieldEscapePhase.FadeIn or PcFieldEscapePhase.Landing}}&&EscapeDestinationDoor(state) is not null;
    private static void ValidateGokuShipField(PcSave state)
    {
        if(state.Dialogue is{Choice:37} food&&(state.GokuShipField is null||state.RoomDoor!=159||food.Script!=291||food.Operation!=1))throw new InvalidDataException("Invalid ship food choice.");
        if(state.GokuShipField is not{} f)return;
        if(f.GravityWins.Length!=10||f.NamekOrder.Length is <1 or >9||f.NamekOrder.Contains(0)||f.NamekOrder.Distinct().Count()!=f.NamekOrder.Length||f.NamekOrder.Any(c=>!state.StoredParty.Any(p=>p.Curve==c))||state.RoomDoor is not(158 or 159)||state.Map!=(state.RoomDoor==159?62:61)||state.WorldPlayerGroup!=0||state.Flying&&!EscapeRoomFlight(state)||state.Party.Count!=1||state.Party[0].Curve!=0||state.PendingFieldScript is not(null or 0x45)||state.PendingFieldScript==0x45&&state.RoomDoor!=158)
            throw new InvalidDataException("Invalid retained Goku ship field.");
    }
    private static void ValidateGokuShipStory(PcSave state,PcGameData data)
    {
        var story=state.Story!;var n=story.GokuShip;
        if(n is null||!Enum.IsDefined(n.Phase)||story.Scene is not{Kind:PcEarlySceneKind.NamekGokuShip} scene||scene.Departure is not null||scene.Step!=0||scene.Timer!=0||scene.PlayerX!=0||scene.PlayerY!=0||scene.Takeoff!=0||scene.ExitFadeTicks!=0||scene.Actors.Count!=0||scene.Frames<0||story.RemainingTicks!=0||story.Dodoria is not null||story.Cui is not null||story.Child is not null||story.Village is not null||story.Namek is not null||story.Saiyan is not null||story.Survivors is not null||story.Recruitment is not null||state.Phase!=PcPhase.Field||state.Battle is not null||state.PendingFieldScript is not null||state.Flying||n.Timer<0)
            throw new InvalidDataException("Invalid Goku ship story.");
        var field=n.Phase is PcGokuShipPhase.ShipFade or PcGokuShipPhase.ShipDialogue or PcGokuShipPhase.TrainingFade;
        if(field?(state.GokuShipField is null||n.Motion is not null||n.HiddenDialogue is not null||n.BulmaPixels!=0):state.GokuShipField is not null||state.Map!=9||state.RoomDoor is not null||!state.StoredParty.Any(p=>p.Curve==0)||state.X!=n.OriginX||state.Y!=n.OriginY-(n.Phase==PcGokuShipPhase.PlayerExit?Math.Clamp(n.Timer-2,0,79)*4:n.Phase>=PcGokuShipPhase.CinematicOpening?316:0))throw new InvalidDataException("Invalid Goku ship retained roster/location.");
        var limit=n.Phase switch{PcGokuShipPhase.BulmaApproach=>116,PcGokuShipPhase.Pause=>32,PcGokuShipPhase.PlayerExit=>83,PcGokuShipPhase.CinematicOpening=>136,PcGokuShipPhase.CinematicWait=>64,PcGokuShipPhase.CinematicExit=>64+data.VegetaDeparture.FadeOut.Length,PcGokuShipPhase.ShipFade or PcGokuShipPhase.TrainingFade=>33,_=>1};
        if(n.Timer>=limit||n.BulmaPixels!=(field?0:n.Phase==PcGokuShipPhase.BulmaApproach?Math.Clamp(n.Timer-2,0,112):112))throw new InvalidDataException("Invalid Goku ship timer/motion.");
        var cinematic=n.Phase is >=PcGokuShipPhase.CinematicOpening and <=PcGokuShipPhase.CinematicExit;
        if(cinematic!=(n.Motion is not null))throw new InvalidDataException("Missing Goku departure motion.");
        if(n.Motion is{} m&&(m.Stage is <0 or >15||m.Window is <0 or >72||m.Landed||new[]{m.NearX,m.NearY,m.FarX,m.FarY}.Any(v=>v is <0 or >65535)))throw new InvalidDataException("Invalid Goku departure scroll.");
        var message=n.Phase switch{PcGokuShipPhase.BulmaDialogue=>0x15E,PcGokuShipPhase.CinematicWait or PcGokuShipPhase.CinematicLaunch=>n.HiddenDialogue is null?126:0,PcGokuShipPhase.CinematicDialogue=>state.Dialogue is null?0:126,PcGokuShipPhase.ShipDialogue=>state.StoryFlags.Contains("quest:1")?0x160:0x15F,_=>0};
        if(message==0?state.Dialogue is not null:state.Dialogue?.Script!=message)throw new InvalidDataException("Invalid Goku ship dialogue.");
        if(n.HiddenDialogue is{} hidden&&(n.Phase is not(PcGokuShipPhase.CinematicWait or PcGokuShipPhase.CinematicLaunch)||hidden.Script!=126||hidden.Operation!=1||hidden.Page!=0||hidden.WaitTicks!=0||hidden.Choice is not null||hidden.UnportedEvent is not null))throw new InvalidDataException("Invalid suspended departure caption.");
    }
}

public static class PcGokuShipRenderer
{
    public static byte[] RenderShip(PcSession g,PcShipMotionState d,bool framed=false)
    {
        var a=g.Data.GokuShip;
        if(a.Frames.Length==0)return PcNamekJourneyRenderer.RenderShip(g,d); // Older converted packages.
        var result=new byte[256*224*4];
        var viewport=framed&&a.ViewportImage is{} viewportId?g.Content.Image(viewportId):null;
        var viewportPixels=viewport is null?null:g.Content.Pixels(viewport.Id);
        void Sprite(string id,int x,int y)
        {
            var image=g.Content.Image(id);var pixels=g.Content.Pixels(id);
            for(var yy=0;yy<image.Height;yy++)for(var xx=0;xx<image.Width;xx++)
            {
                var dx=x-image.OriginX+xx;var dy=y-image.OriginY+yy;
                if((uint)dx>=256||(uint)dy>=224)continue;
                var p=(yy*image.Width+xx)*4;var target=dy*256+dx;
                // Converted OBJ depths use Mode0's3/6/9/12 convention.
                // This Mode1 scene with BG3 priority uses2/3/6/9 instead.
                var objectDepth=(image.Priority?[p/4]??12) switch{3=>2,6=>3,9=>6,12=>9,_=>0};
                // Source BG3 foreground pixels outrank the Mode1 objects,
                // including the shadow at the bottom of the scene window.
                if(viewportPixels is not null&&viewportPixels[target*4+3]!=0&&
                   objectDepth<=(viewport!.Priority?[target]??10))continue;
                if(pixels[p+3]!=0)pixels.AsSpan(p,4).CopyTo(result.AsSpan(target*4,4));
            }
        }
        // 04:C8AF/C8F8 selects OBJ1A..1F by window/2, then OBJ20.
        if(d.Window>=24&&a.ShadowImage is{} shadow)Sprite(shadow,0,108-unchecked((short)d.FarY));
        var frame=a.Frames[a.FrameByWindow[d.Window>>1]];Sprite(frame.Image,frame.X,frame.Y);return result;
    }
    public static byte[] Render(PcSession g)
    {
        var n=g.State.Story!.GokuShip!;var movie=n.Motion is not null;
        var ground=g.Data.GokuShip.DepartureGround;
        if(n.Motion is{Stage:<4} motion&&g.Data.GokuShip.AscentGroundImages.Length==8)
        {
            var step=unchecked((short)motion.FarY)<0?8:motion.FarY<16?(17-motion.FarY)/2:0;
            if(step>0)ground=g.Data.GokuShip.AscentGroundImages[step-1];
        }
        string? near=null,far=null;
        if(n.Motion is{Stage:>=4} space&&g.Data.GokuShip.SpaceNearImages.Length==17)
        {
            var step=0;var height=768;
            while(step<16&&height!=space.FarY){height-=(height>>5)+1;step++;}
            near=g.Data.GokuShip.SpaceNearImages[step];far=g.Data.GokuShip.SpaceFarImages[step];
        }
        var image=movie?PcNamekJourneyRenderer.RenderFlight(g,n.Motion!,ground,shipPixels:RenderShip(g,n.Motion!,framed:true),viewportPixels:g.Data.GokuShip.ViewportImage is{} viewport?g.Content.Pixels(viewport):null,spaceNear:near,spaceFar:far):PcFieldRenderer.Render(g);
        var brightness=n.Phase is PcGokuShipPhase.ShipFade or PcGokuShipPhase.TrainingFade?g.Data.TrainingJourney.FieldEntryBrightness[n.Timer]:n.Phase==PcGokuShipPhase.CinematicExit&&n.Timer>64?g.Data.VegetaDeparture.FadeOut[n.Timer-65]:15;
        if(brightness<15)for(var i=0;i<image.Length;i++)if((i&3)!=3)image[i]=(byte)(image[i]*brightness/15);return image;
    }
}
