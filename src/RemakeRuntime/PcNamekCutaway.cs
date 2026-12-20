namespace DbzLotss.RemakeRuntime;

public sealed class PcNamekCutawayData
{
    public int Caption { get; set; }
    public int NextCinematic { get; set; }
    public string[] AttackFrames { get; set; }=[];
    public string[] ImpactFrames { get; set; }=[];
    public string[] ReturnFrames { get; set; }=[];
    public PcNamekReturnPause[] ReturnPauses { get; set; }=[];
    public PcStorySetting Setting { get; set; }=new(11,11,512,1024,800,1140,4);
    public PcStoryActor[] Actors { get; set; }=[];
    public int[] TrainedIdentities { get; set; }=[];
    public string Image(int type,int pose)=>$"story/namek/vegeta-cutaway/{type}/{pose}";
}
public sealed record PcNamekReturnPause(int Frame,int ResumeFrame);
public enum PcNamekCutawayPhase { Lead, Caption, FadeIn, Motion, Dialogue, FadeToAction, ActionRequest, Attack, ImpactRequest, Impact, ReturnActionRequest, ReturnedAction, NextCaptionRequest }
public sealed class PcNamekCutawayMotion
{
    public int Stage { get; set; }
    public int Counter { get; set; }
    public int ActorX { get; set; }
    public int ActorY { get; set; }
    public int ActorType { get; set; }
    public int ActorPose { get; set; }
    public int OtherY { get; set; }
    public int OtherPose { get; set; }
    public int PlayerX { get; set; }
    public bool Advance(int clock)
    {
        switch(Stage)
        {
            case 0:
                if(OtherY>=80){Stage=1;OtherPose|=128;}
                if((clock&1)==0)OtherY=(OtherY+1)&65535;
                break;
            case 1:
                if(ActorX>=132){ActorX=(ActorX-4)&65535;PlayerX=(PlayerX-4)&65535;break;}
                Counter=(Counter+1)&255;
                if(Counter<48){ActorPose=128;break;}
                PlayerX&=255;
                if(ActorY<128){if((clock&1)!=0)ActorY=(ActorY+1)&65535;ActorPose=129;}
                else{Stage=2;Counter=0;ActorType=19;ActorPose=130;}
                break;
            case 2:
                var ready=Counter>=32;Counter=(Counter+1)&255;if(ready){Stage=3;return true;}break;
            default:throw new InvalidOperationException("No moving cutaway stage.");
        }
        return false;
    }
}
public sealed class PcNamekCutawayState
{
    public PcNamekCutawayPhase Phase { get; set; }
    public int Timer { get; set; }
    public int AttackFrame { get; set; }
    public int ImpactFrame { get; set; }
    public int ReturnFrame { get; set; }
    public int[] Trained { get; set; }=[];
    public int[] ReturnOrder { get; set; }=[];
    public PcNamekCutawayMotion Motion { get; set; }=new();
}

public sealed partial class PcSession
{
    public bool NamekStoryConfirmation=>GuardCinematicConfirmation||DendeConfirmation||GinyuVictoryConfirmation||GokuCapsuleConfirmation||GinyuArrivalConfirmation||State.Story?.Cutaway is{Phase:PcNamekCutawayPhase.ReturnedAction} n&&Data.NamekCutaway.ReturnPauses.Any(p=>p.Frame==n.ReturnFrame);
    public void ContinueNamekStoryPage()
    {
        if(GuardCinematicConfirmation){ConfirmGuardCinematic();return;}
        if(DendeConfirmation){AdvanceDendeFrame(true);return;}
        if(GinyuVictoryConfirmation){AdvanceGinyuVictoryFrame(true);return;}
        if(GokuCapsuleConfirmation){AdvanceGokuCapsuleFrame(true);return;}
        if(GinyuArrivalConfirmation){AdvanceGinyuArrival();return;}
        if(!NamekStoryConfirmation)throw new InvalidOperationException("No returned story page is waiting.");
        var n=State.Story!.Cutaway!;n.ReturnFrame=Data.NamekCutaway.ReturnPauses.Single(p=>p.Frame==n.ReturnFrame).ResumeFrame;State.Ticks++;State.Story.Scene!.Frames++;
    }
    private bool NamekCutawayNeedsTicks=>State.Story?.Cutaway?.Phase==PcNamekCutawayPhase.NextCaptionRequest||State.Story?.Cutaway?.Phase is PcNamekCutawayPhase.Lead or PcNamekCutawayPhase.FadeIn or PcNamekCutawayPhase.Motion or PcNamekCutawayPhase.Dialogue or PcNamekCutawayPhase.FadeToAction or PcNamekCutawayPhase.ActionRequest or PcNamekCutawayPhase.Attack or PcNamekCutawayPhase.ImpactRequest or PcNamekCutawayPhase.Impact or PcNamekCutawayPhase.ReturnActionRequest||(State.Story?.Cutaway?.Phase==PcNamekCutawayPhase.ReturnedAction&&!NamekStoryConfirmation);
    private void BeginNamekCutaway()
    {
        if(State.Story?.Piccolo?.Phase!=PcNamekPiccoloPhase.PartyPreparationRequest||State.PiccoloField is null||State.Party.Single().Curve!=2)
            throw new InvalidOperationException("The cutaway requires Piccolo's earned farewell.");
        var planned=State.StoredParty.Select(CloneFighter).ToList();var active=State.Party.Single();planned.RemoveAll(p=>p.Curve==2);planned.Add(CloneFighter(active));
        var piccolo=planned.Single(p=>p.Curve==2);piccolo.Id=Data.NamekCutaway.TrainedIdentities[2];piccolo.BattleFavorite=0;
        var trained=new List<int>();
        foreach(var p in planned.Where(p=>p.Curve is >=3 and <=6&&(p.Unavailable||p.Hp==0)).OrderBy(p=>p.Curve))
        {
            // Source native67 changes the record's card,not its unavailable flag.
            // Keep the old traits while the defeated record is not refreshed.
            p.BattleDefense??=(byte)Data.Actor(p.Id).Defense;p.BattleFavorite??=(byte)Data.Actor(p.Id).Favorite;
            p.Id=Data.NamekCutaway.TrainedIdentities[p.Curve!.Value];
            GrantScriptedLevels(p,(piccolo.Level-(p.Level+1))&255);p.Unavailable=true;trained.Add(p.Curve.Value);
        }
        var order=new[]{1,3,4,5,6,11,12}.Where(c=>planned.Any(p=>p.Curve==c&&!p.Unavailable&&p.Hp>0)).ToArray();
        if(order.Length==0)throw new InvalidOperationException("The Namek party has no available fighter.");
        State.StoredParty=planned;var d=Data.NamekCutaway;var actor=d.Actors[0];var other=d.Actors[1];
        State.Story=new(){Stage=PcStoryStage.NamekVegetaCutaway,Cutaway=new(){Trained=trained.ToArray(),ReturnOrder=order,Motion=new(){ActorType=actor.Type,ActorX=actor.X,ActorY=actor.Y,ActorPose=actor.Pose,OtherY=other.Y,OtherPose=other.Pose,PlayerX=d.Setting.PlayerX}},Scene=new(){Kind=PcEarlySceneKind.NamekVegetaCutaway}};
        // The temporary source roster is an internal preparation operation.
        // The frozen playable Piccolo field anchor remains until the actual
        // Namek return owner switches control; it must not overwrite stored61.
    }
    private void TickNamekCutaway()
    {
        if(State.Story!.Cutaway!.Phase==PcNamekCutawayPhase.NextCaptionRequest){BeginNamekFieldReturn();TickNamekFieldReturn();return;}
        var n=State.Story!.Cutaway!;State.Ticks++;State.Story.Scene!.Frames++;
        switch(n.Phase)
        {
            case PcNamekCutawayPhase.Lead:if(++n.Timer==68){n.Timer=0;n.Phase=PcNamekCutawayPhase.Caption;StartMessage(Data.NamekCutaway.Caption);}break;
            case PcNamekCutawayPhase.FadeIn:if(++n.Timer==33){n.Timer=0;n.Phase=PcNamekCutawayPhase.Motion;}break;
            case PcNamekCutawayPhase.Motion:if(n.Motion.Advance(unchecked((int)(State.Ticks-1)))){n.Phase=PcNamekCutawayPhase.Dialogue;StartMessage(205);}break;
            case PcNamekCutawayPhase.Dialogue:break;
            case PcNamekCutawayPhase.FadeToAction:if(++n.Timer==33){n.Timer=0;n.Phase=PcNamekCutawayPhase.ActionRequest;}break;
            case PcNamekCutawayPhase.ActionRequest:n.Phase=PcNamekCutawayPhase.Attack;n.AttackFrame=0;break;
            case PcNamekCutawayPhase.Attack:if(++n.AttackFrame==Data.NamekCutaway.AttackFrames.Length-1)n.Phase=PcNamekCutawayPhase.ImpactRequest;break;
            case PcNamekCutawayPhase.ImpactRequest:n.Phase=PcNamekCutawayPhase.Impact;n.ImpactFrame=0;break;
            case PcNamekCutawayPhase.Impact:if(++n.ImpactFrame==Data.NamekCutaway.ImpactFrames.Length-1)n.Phase=PcNamekCutawayPhase.ReturnActionRequest;break;
            case PcNamekCutawayPhase.ReturnActionRequest:n.Phase=PcNamekCutawayPhase.ReturnedAction;n.ReturnFrame=0;break;
            case PcNamekCutawayPhase.ReturnedAction:if(++n.ReturnFrame==Data.NamekCutaway.ReturnFrames.Length-1){n.Phase=PcNamekCutawayPhase.NextCaptionRequest;n.Motion.Stage=5;}break;
            default:throw new InvalidOperationException("No timed cutaway phase.");
        }
    }
    private void ContinueNamekCutawayDialogue()
    {
        var n=State.Story!.Cutaway!;
        if(n.Phase==PcNamekCutawayPhase.Caption){n.Phase=PcNamekCutawayPhase.FadeIn;n.Timer=0;}
        else if(n.Phase==PcNamekCutawayPhase.Dialogue){n.Phase=PcNamekCutawayPhase.FadeToAction;n.Timer=0;n.Motion.Stage=4;}
        else throw new InvalidOperationException("Unexpected cutaway narration.");
    }
    private static void ValidateNamekCutaway(PcSave s,PcGameData data)
    {
        var story=s.Story!;var n=story.Cutaway;
        if(n is null||!Enum.IsDefined(n.Phase)||s.Flying||s.RoomDoor is not null||!s.StoryFlags.Contains("quest:1")||s.PiccoloField is null||s.Phase!=PcPhase.Field||s.Battle is not null||s.PendingFieldScript is not null||story.Scene is not{Kind:PcEarlySceneKind.NamekVegetaCutaway} scene||scene.Frames<0||scene.Step!=0||scene.Timer!=0||scene.Actors.Count!=0||scene.Departure is not null||story.Piccolo is not null||story.Gravity is not null||story.GokuShip is not null||story.Dodoria is not null||story.Cui is not null||story.Child is not null||story.Village is not null||story.Namek is not null||story.Survivors is not null||story.Saiyan is not null||story.Recruitment is not null||story.RemainingTicks!=0||n.Timer<0||s.StoredParty.SingleOrDefault(p=>p.Curve==2) is not{Id:61,BattleFavorite:0}||n.Trained.Distinct().Count()!=n.Trained.Length||n.Trained.Any(c=>c is <3 or >6||!s.StoredParty.Any(p=>p.Curve==c&&p.Unavailable&&p.Id==data.NamekCutaway.TrainedIdentities[c]))||n.ReturnOrder.Length==0||!n.ReturnOrder.SequenceEqual(new[]{1,3,4,5,6,11,12}.Where(c=>s.StoredParty.Any(p=>p.Curve==c&&!p.Unavailable&&p.Hp>0))))
            throw new InvalidDataException("Invalid Namek cutaway owner/preparation.");
        var limit=n.Phase==PcNamekCutawayPhase.Lead?68:n.Phase is PcNamekCutawayPhase.FadeIn or PcNamekCutawayPhase.FadeToAction?33:1;
        if(n.Timer>=limit)throw new InvalidDataException("Invalid cutaway timer.");
        var afterAttack=n.Phase is PcNamekCutawayPhase.ImpactRequest or PcNamekCutawayPhase.Impact or PcNamekCutawayPhase.ReturnActionRequest or PcNamekCutawayPhase.ReturnedAction or PcNamekCutawayPhase.NextCaptionRequest;
        if(n.Phase==PcNamekCutawayPhase.Attack?n.AttackFrame<0||n.AttackFrame>=data.NamekCutaway.AttackFrames.Length-1:afterAttack?n.AttackFrame!=data.NamekCutaway.AttackFrames.Length-1:n.AttackFrame!=0)throw new InvalidDataException("Invalid scripted attack frame.");
        var afterImpact=n.Phase is PcNamekCutawayPhase.ReturnActionRequest or PcNamekCutawayPhase.ReturnedAction or PcNamekCutawayPhase.NextCaptionRequest;
        if(n.Phase==PcNamekCutawayPhase.Impact?n.ImpactFrame<0||n.ImpactFrame>=data.NamekCutaway.ImpactFrames.Length-1:afterImpact?n.ImpactFrame!=data.NamekCutaway.ImpactFrames.Length-1:n.ImpactFrame!=0)throw new InvalidDataException("Invalid scripted impact frame.");
        if(n.Phase==PcNamekCutawayPhase.ReturnedAction?n.ReturnFrame<0||n.ReturnFrame>=data.NamekCutaway.ReturnFrames.Length-1:n.Phase==PcNamekCutawayPhase.NextCaptionRequest?n.ReturnFrame!=data.NamekCutaway.ReturnFrames.Length-1:n.ReturnFrame!=0)throw new InvalidDataException("Invalid returned story frame.");
        var m=n.Motion;if(m is null||m.Stage is <0 or >5||m.Counter is <0 or >255||new[]{m.ActorX,m.ActorY,m.OtherY,m.PlayerX}.Any(v=>v is <0 or >65535)||m.ActorPose is <0 or >255||m.OtherPose is <0 or >255||m.ActorType!=(m.Stage<2?data.NamekCutaway.Actors[0].Type:19))throw new InvalidDataException("Invalid cutaway motion.");
        var expectedStage=n.Phase==PcNamekCutawayPhase.NextCaptionRequest?5:n.Phase is PcNamekCutawayPhase.Dialogue?3:n.Phase is PcNamekCutawayPhase.FadeToAction or PcNamekCutawayPhase.ActionRequest or PcNamekCutawayPhase.Attack or PcNamekCutawayPhase.ImpactRequest or PcNamekCutawayPhase.Impact or PcNamekCutawayPhase.ReturnActionRequest or PcNamekCutawayPhase.ReturnedAction or PcNamekCutawayPhase.NextCaptionRequest?4:-1;
        if(expectedStage>=0?m.Stage!=expectedStage:n.Phase==PcNamekCutawayPhase.Motion?m.Stage>2:m.Stage!=0)throw new InvalidDataException("Invalid cutaway motion phase.");
        var message=n.Phase==PcNamekCutawayPhase.Caption?data.NamekCutaway.Caption:n.Phase==PcNamekCutawayPhase.Dialogue?205:-1;
        if(message<0?s.Dialogue is not null:s.Dialogue?.Script!=message)throw new InvalidDataException("Invalid cutaway dialogue.");
    }
}

public static class PcNamekCutawayRenderer
{
    public static byte[] Render(PcSession g)
    {
        var n=g.State.Story!.Cutaway!;var d=g.Data.NamekCutaway;
        if(n.Phase is PcNamekCutawayPhase.Attack or PcNamekCutawayPhase.ImpactRequest)return g.Content.Pixels(d.AttackFrames[n.AttackFrame]).ToArray();
        if(n.Phase is PcNamekCutawayPhase.Impact or PcNamekCutawayPhase.ReturnActionRequest)return g.Content.Pixels(d.ImpactFrames[n.ImpactFrame]).ToArray();
        if(n.Phase is PcNamekCutawayPhase.ReturnedAction or PcNamekCutawayPhase.NextCaptionRequest)return g.Content.Pixels(d.ReturnFrames[n.ReturnFrame]).ToArray();
        var black=n.Phase is PcNamekCutawayPhase.Caption or PcNamekCutawayPhase.ActionRequest||n.Phase==PcNamekCutawayPhase.Lead&&n.Timer>=33;
        var image=black?new byte[256*224*4]:n.Phase==PcNamekCutawayPhase.Lead?PcFieldRenderer.Render(g):PcFieldRenderer.RenderMap(g.Content,g.Data.Map(d.Setting.Map),d.Setting.CameraX,d.Setting.CameraY,256,224,g.State.Ticks);
        if(black)for(var i=3;i<image.Length;i+=4)image[i]=255;
        if(!black&&n.Phase!=PcNamekCutawayPhase.Lead)
        {
            void Sprite(int type,int pose,int x,int y)
            {
                var frame=(pose&63)+((pose&128)==0?(int)((g.State.Ticks>>4)&1):0);var id=d.Image(type,frame);var art=g.Content.Image(id);var pixels=g.Content.Pixels(id);
                for(var yy=0;yy<art.Height;yy++)for(var xx=0;xx<art.Width;xx++){var dx=x-art.OriginX+xx;var dy=y-art.OriginY+yy;var at=(yy*art.Width+xx)*4;if((uint)dx<256&&(uint)dy<224&&pixels[at+3]!=0)pixels.AsSpan(at,4).CopyTo(image.AsSpan((dy*256+dx)*4,4));}
            }
            Sprite(d.Actors[1].Type,n.Motion.OtherPose,d.Actors[1].X,n.Motion.OtherY);Sprite(n.Motion.ActorType,n.Motion.ActorPose,n.Motion.ActorX,n.Motion.ActorY);
        }
        var brightness=n.Phase is PcNamekCutawayPhase.Lead or PcNamekCutawayPhase.FadeToAction?Math.Max(0,15-n.Timer/2):n.Phase==PcNamekCutawayPhase.FadeIn?Math.Min(15,n.Timer/2):15;
        if(brightness<15)for(var i=0;i<image.Length;i++)if((i&3)!=3)image[i]=(byte)(image[i]*brightness/15);return image;
    }
}
