namespace DbzLotss.RemakeRuntime;

public enum PcNamekFieldReturnPhase { FadeOut, Caption, Flight, Landing, Safe, BulmaFade, Bulma, Pause, Introduction, AllyFade, Farewell, BeforeDeparture, Departure, Final }
public sealed class PcNamekFieldReturnState
{
    public PcNamekFieldReturnPhase Phase { get; set; }
    public int Timer { get; set; }
    public int RouteStage { get; set; }
    public int Segment { get; set; }
    public int Remaining { get; set; }
    public int LandingStage { get; set; }
    public int LandingWait { get; set; }
    public int VisualOffset { get; set; }=24;
    public int AllyY { get; set; }=2688;
    public bool Tsumuri { get; set; }
    public bool Maima { get; set; }
    public bool Krillin { get; set; }
}

public sealed partial class PcSession
{
    private bool NamekFieldReturnNeedsTicks=>State.Story?.FieldReturn?.Phase is PcNamekFieldReturnPhase.FadeOut or PcNamekFieldReturnPhase.Flight or PcNamekFieldReturnPhase.Landing or PcNamekFieldReturnPhase.BulmaFade or PcNamekFieldReturnPhase.Pause or PcNamekFieldReturnPhase.AllyFade or PcNamekFieldReturnPhase.BeforeDeparture or PcNamekFieldReturnPhase.Departure;
    private void BeginNamekFieldReturn()
    {
        if(State.Story?.Cutaway is not{Phase:PcNamekCutawayPhase.NextCaptionRequest})throw new InvalidOperationException("The Namek return requires its completed cutaway.");
        State.Story=new(){Stage=PcStoryStage.NamekFieldReturn,FieldReturn=new(),Scene=new(){Kind=PcEarlySceneKind.NamekFieldReturn}};
    }
    private void RestoreNamekFieldParty()
    {
        var n=State.Story!.FieldReturn!;
        // 03:ECEF copies available stored records, never the frozen interlude
        // actor. Tsumuri/Maima leave active order but remain in storage.
        State.Party=new[]{1,3,4,5,6,11,12}.Select(c=>State.StoredParty.SingleOrDefault(p=>p.Curve==c)).Where(p=>p is not null&&!p.Unavailable&&p.Hp>0).Select(p=>CloneFighter(p!)).ToList();
        if(State.Party.Count==0)throw new InvalidOperationException("No available saved Namek party.");
        n.Tsumuri=State.StoredParty.Any(p=>p.Curve==9&&!p.Unavailable&&p.Hp>0);n.Maima=State.StoredParty.Any(p=>p.Curve==10&&!p.Unavailable&&p.Hp>0);n.Krillin=State.Party.Any(p=>p.Curve==3);
        State.StoredGravityWins=State.PiccoloField!.Ship.GravityWins.ToArray();
        State.PiccoloField=null;State.NamekField=new(){ReturnedParty=true};State.GokuShipField=null;
        for(var i=0;i<128;i++)QuestFlag(i,false);
        QuestFlag(0,n.Tsumuri||n.Maima);QuestFlag(25,n.Tsumuri);QuestFlag(26,n.Maima);QuestFlag(31,true);
        State.Map=11;SeedFieldTravel(11);State.WorldPlayerGroup=1;State.RoomDoor=null;State.X=2696;State.Y=2880;State.Facing=1;State.Flying=true;
        State.Region=0; State.FieldEncounterInitialized=false;State.EncounterRate=0;State.EncounterDelay=59;State.LastMovedTick=-1;State.TrainingOpponent=null;
        n.Phase=PcNamekFieldReturnPhase.Flight;n.Timer=0;
    }
    private void TickNamekFieldReturn()
    {
        var n=State.Story!.FieldReturn!;State.Ticks++;State.Story.Scene!.Frames++;
        switch(n.Phase)
        {
            case PcNamekFieldReturnPhase.FadeOut:if(++n.Timer==33){n.Timer=0;n.Phase=PcNamekFieldReturnPhase.Caption;StartMessage(130);}break;
            case PcNamekFieldReturnPhase.Flight:
                if(n.RouteStage==0)n.RouteStage=1;
                else if(n.RouteStage==1)
                {
                    if(n.Segment==2){n.Phase=PcNamekFieldReturnPhase.Landing;n.RouteStage=0;n.Segment=0;n.Remaining=0;}
                    else{n.Remaining=n.Segment==0?49:1;n.Segment++;n.RouteStage=2;}
                }
                else if(--n.Remaining==0)n.RouteStage=1;
                else{State.Y-=4;State.LastMovedTick=State.Ticks;}
                break;
            case PcNamekFieldReturnPhase.Landing:
                // 01:A424 landing: sixteen waits,24 downward pixels on odd
                // clocks,then two waits. Position itself stays at the landing.
                if(n.LandingStage==0)n.LandingStage=1;
                else if(n.LandingStage==1){if(++n.LandingWait==16){n.LandingWait=0;n.LandingStage=2;}}
                else if(n.LandingStage is 2 or 4)
                {if(((State.Ticks-1)&1)!=0&&--n.VisualOffset==(n.LandingStage==2?8:0)){n.LandingStage=n.LandingStage==2?4:5;}}
                else if(n.LandingStage==5){if(++n.LandingWait==2){n.LandingWait=0;n.LandingStage=6;}}
                else{State.Flying=false;n.Phase=PcNamekFieldReturnPhase.Safe;StartMessage(213);}
                break;
            case PcNamekFieldReturnPhase.BulmaFade:
                if(++n.Timer==15){n.Timer=0;QuestFlag(24,n.Krillin);n.Phase=PcNamekFieldReturnPhase.Bulma;StartMessage(n.Krillin?305:308);}break;
            case PcNamekFieldReturnPhase.Pause:if(++n.Timer==32){n.Timer=0;n.Phase=PcNamekFieldReturnPhase.Introduction;StartMessage(214);}break;
            case PcNamekFieldReturnPhase.AllyFade:
                if(++n.Timer==15){n.Timer=0;n.Phase=PcNamekFieldReturnPhase.Farewell;StartMessage(n.Tsumuri?n.Maima?307:216:306);State.Dialogue!.SourceKind="actor";State.Dialogue.SourceValue=n.Tsumuri?35:82;State.Dialogue.TargetValue=n.Maima?36:82;}break;
            case PcNamekFieldReturnPhase.BeforeDeparture:
                if(++n.Timer==(n.Tsumuri||n.Maima?16:12)){n.Timer=0;if(n.Tsumuri||n.Maima)n.Phase=PcNamekFieldReturnPhase.Departure;else BeginNamekReturnFinal();}break;
            case PcNamekFieldReturnPhase.Departure:
                if(n.RouteStage==0)n.RouteStage=1;
                else if(n.RouteStage==1){if(n.Segment==1)BeginNamekReturnFinal();else{n.Remaining=144;n.Segment=1;n.RouteStage=2;}}
                else{n.Remaining=(n.Remaining-1)&255;if(n.Remaining>=241)n.RouteStage=1;else n.AllyY++;}break;
            default:throw new InvalidOperationException("No timed Namek return phase.");
        }
    }
    private void BeginNamekReturnFinal(){var n=State.Story!.FieldReturn!;n.Phase=PcNamekFieldReturnPhase.Final;n.RouteStage=0;n.Segment=0;n.Remaining=0;StartMessage(215);}
    private void ContinueNamekFieldReturnDialogue()
    {
        var n=State.Story!.FieldReturn!;
        switch(n.Phase)
        {
            case PcNamekFieldReturnPhase.Caption:RestoreNamekFieldParty();break;
            case PcNamekFieldReturnPhase.Safe:State.NamekField!.BulmaReturned=true;n.Phase=PcNamekFieldReturnPhase.BulmaFade;break;
            case PcNamekFieldReturnPhase.Bulma:n.Phase=PcNamekFieldReturnPhase.Pause;break;
            case PcNamekFieldReturnPhase.Introduction:n.Phase=n.Tsumuri||n.Maima?PcNamekFieldReturnPhase.AllyFade:PcNamekFieldReturnPhase.BeforeDeparture;break;
            case PcNamekFieldReturnPhase.Farewell:n.Phase=PcNamekFieldReturnPhase.BeforeDeparture;break;
            case PcNamekFieldReturnPhase.Final:QuestFlag(0,false);QuestFlag(4,false);State.Story=null;break;
            default:throw new InvalidOperationException("Unexpected Namek return dialogue.");
        }
    }
    private static void ValidateNamekFieldReturn(PcSave s)
    {
        var story=s.Story!;var n=story.FieldReturn;
        if(n is null||!Enum.IsDefined(n.Phase)||s.Phase!=PcPhase.Field||s.Battle is not null||s.PendingFieldScript is not null||s.RoomDoor is not null||story.Scene is not{Kind:PcEarlySceneKind.NamekFieldReturn} scene||scene.Frames<0||scene.Step!=0||scene.Timer!=0||scene.Actors.Count!=0||scene.Departure is not null||story.Cutaway is not null||story.Piccolo is not null||story.Gravity is not null||story.GokuShip is not null||story.Dodoria is not null||story.Cui is not null||story.Child is not null||story.Village is not null||story.Namek is not null||story.Survivors is not null||story.Saiyan is not null||story.Recruitment is not null||story.RemainingTicks!=0)throw new InvalidDataException("Invalid Namek field-return owner.");
        var before=n.Phase is PcNamekFieldReturnPhase.FadeOut or PcNamekFieldReturnPhase.Caption;
        if(before?(s.PiccoloField is null||s.Map!=1||s.Flying):(s.PiccoloField is not null||s.Map!=11||s.WorldPlayerGroup!=1||s.X!=2696||s.Facing!=1||s.Y is <2688 or >2880||s.Flying!=(n.Phase is PcNamekFieldReturnPhase.Flight or PcNamekFieldReturnPhase.Landing)||!s.StoryFlags.Contains("quest:31")||!s.Party.Select(p=>p.Curve!.Value).SequenceEqual(new[]{1,3,4,5,6,11,12}.Where(c=>s.StoredParty.Any(p=>p.Curve==c&&!p.Unavailable&&p.Hp>0)))||n.Tsumuri!=s.StoredParty.Any(p=>p.Curve==9&&!p.Unavailable&&p.Hp>0)||n.Maima!=s.StoredParty.Any(p=>p.Curve==10&&!p.Unavailable&&p.Hp>0)||n.Krillin!=s.Party.Any(p=>p.Curve==3)))throw new InvalidDataException("Invalid Namek return party/location.");
        var limit=n.Phase==PcNamekFieldReturnPhase.FadeOut?33:n.Phase==PcNamekFieldReturnPhase.Pause?32:n.Phase is PcNamekFieldReturnPhase.BulmaFade or PcNamekFieldReturnPhase.AllyFade?15:n.Phase==PcNamekFieldReturnPhase.BeforeDeparture?(n.Tsumuri||n.Maima?16:12):1;
        if(n.Timer<0||n.Timer>=limit||n.RouteStage is <0 or >2||n.Segment is <0 or >2||n.Remaining is <0 or >255||n.LandingStage is not(0 or 1 or 2 or 4 or 5 or 6)||n.LandingWait is <0 or >15||n.VisualOffset is <0 or >24||n.AllyY is <2688 or >2832||!before&&n.Phase!=PcNamekFieldReturnPhase.Flight&&s.Y!=2688||n.Phase is PcNamekFieldReturnPhase.AllyFade or PcNamekFieldReturnPhase.Farewell or PcNamekFieldReturnPhase.Departure&&!(n.Tsumuri||n.Maima))throw new InvalidDataException("Invalid Namek return motion/countdown.");
        if(!before&&s.NamekField?.ReturnedParty!=true)throw new InvalidDataException("Missing Namek field-return context.");
        if(!before&&(n.Phase>=PcNamekFieldReturnPhase.BulmaFade)!=(s.NamekField?.BulmaReturned==true))throw new InvalidDataException("Invalid returned NPC activation.");
        var message=n.Phase switch{PcNamekFieldReturnPhase.Caption=>130,PcNamekFieldReturnPhase.Safe=>213,PcNamekFieldReturnPhase.Bulma=>n.Krillin?305:308,PcNamekFieldReturnPhase.Introduction=>214,PcNamekFieldReturnPhase.Farewell=>n.Tsumuri?n.Maima?307:216:306,PcNamekFieldReturnPhase.Final=>215,_=>-1};
        if(message<0?s.Dialogue is not null:s.Dialogue?.Script!=message)throw new InvalidDataException("Invalid Namek return dialogue.");
        if(n.Phase==PcNamekFieldReturnPhase.Farewell&&(s.Dialogue!.SourceKind!="actor"||s.Dialogue.SourceValue!=(n.Tsumuri?35:82)||s.Dialogue.TargetValue!=(n.Maima?36:82)))throw new InvalidDataException("Invalid Namek farewell fragments.");
    }
}

public static class PcNamekFieldReturnRenderer
{
    public static byte[] Render(PcSession g)
    {
        var n=g.State.Story!.FieldReturn!;
        if(n.Phase is PcNamekFieldReturnPhase.FadeOut or PcNamekFieldReturnPhase.Caption)
        {
            var image=g.Content.Pixels(g.Data.NamekCutaway.ReturnFrames[^1]).ToArray();var light=n.Phase==PcNamekFieldReturnPhase.Caption?0:Math.Max(0,15-n.Timer/2);
            for(var i=0;i<image.Length;i++)if((i&3)!=3)image[i]=(byte)(image[i]*light/15);return image;
        }
        return PcFieldRenderer.Render(g,showNpcs:false);
    }
}
