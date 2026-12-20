namespace DbzLotss.RemakeRuntime;

public enum PcHealerServicePhase { FadeOut,Wait,FadeIn,Resume }
public sealed class PcHealerService
{
    public PcHealerServicePhase Phase { get; set; }
    public int Timer { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool GokuShipFood { get; set; }
}
public sealed partial class PcSession
{
    public bool HealerServiceActive=>State.Dialogue?.Healer is not null;
    public int HealerServiceBrightness=>State.Dialogue?.Healer is{} n?n.Phase switch
    {PcHealerServicePhase.FadeOut=>15-Math.Clamp(n.Timer-1,0,15),PcHealerServicePhase.Wait=>0,PcHealerServicePhase.FadeIn=>Math.Clamp(n.Timer-1,0,15),_=>15}:15;
    public int HealerServiceMosaic=>HealerServiceActive?15-HealerServiceBrightness:0;
    private void BeginHealerService(PcDialogueState dialogue,bool gokuShipFood=false)
    {
        // 01:D701/D718 restores only C0 physical records, before fading.
        RestoreAvailableParty();dialogue.Healer=new(){GokuShipFood=gokuShipFood};dialogue.Operation++;dialogue.WaitTicks=1;dialogue.Reveal=null;
    }
    private void TickHealerService(PcDialogueState dialogue)
    {
        var n=dialogue.Healer!;
        // 00's common fade runs before 01:D6F1's service callback. Each
        // A1/61 fade has initialization,15 brightness steps,17 final waits.
        switch(n.Phase)
        {
            case PcHealerServicePhase.FadeOut:
                if(++n.Timer==33){n.Phase=PcHealerServicePhase.Wait;n.Timer=64;dialogue.WaitTicks=64;}break;
            case PcHealerServicePhase.Wait:
                if(--n.Timer==0){n.Phase=PcHealerServicePhase.FadeIn;dialogue.WaitTicks=1;}
                else dialogue.WaitTicks=n.Timer;break;
            case PcHealerServicePhase.FadeIn:
                if(++n.Timer==33){n.Phase=PcHealerServicePhase.Resume;n.Timer=0;}break;
            case PcHealerServicePhase.Resume:
                // D75B is a separate callback after fade completion.
                dialogue.Healer=null;dialogue.WaitTicks=0;
                // 01:D9CC ends the food prompt and requests script44/message124.
                // It shares D701/D73E/D747 fades, but not event0D's text return.
                if(n.GokuShipFood)StartMessage(292);else PumpDialogue();break;
            default:throw new InvalidOperationException("Unknown healer service phase.");
        }
    }
    private static void ValidateHealerService(PcGameData data,PcSave state)
    {
        if(state.Dialogue?.Healer is not{} n)return;
        var d=state.Dialogue;var message=data.Messages.SingleOrDefault(m=>m.Id==d.Script);
        if(state.Phase!=PcPhase.Field||state.Battle is not null||message is null||d.Operation<1||d.Operation>message.Operations.Length||
            message.Operations[d.Operation-1].Kind!="event"||
            (n.GokuShipFood?d.Script!=291||d.Operation!=2||state.GokuShipField is null||state.RoomDoor!=159||message.Operations[d.Operation-1].Value!=37:message.Operations[d.Operation-1].Value!=13)||!Enum.IsDefined(n.Phase)||
            d.Page!=0||d.Reveal is not null||d.Shop is not null||d.PendingGift is not null||d.Choice is not null||d.UnportedEvent is not null||
            (n.Phase==PcHealerServicePhase.Wait?n.Timer is <1 or >64||d.WaitTicks!=n.Timer:
             n.Phase==PcHealerServicePhase.Resume?n.Timer!=0||d.WaitTicks!=1:n.Timer is <0 or >=33||d.WaitTicks!=1))
            throw new InvalidDataException("Invalid healer service continuation.");
    }
}
public static partial class PcFieldRenderer
{
    private static void HealerMosaic(PcSession session,byte[] pixels,int width,int height)
    {
        var size=session.HealerServiceMosaic+1;if(size==1)return;
        // MOSAIC affects the map BG, not the later OBJ actors or PC controls.
        for(var y=0;y<height;y++)for(var x=0;x<width;x++)
            pixels.AsSpan(((y-y%size)*width+x-x%size)*4,4).CopyTo(pixels.AsSpan((y*width+x)*4,4));
    }
    private static void HealerBrightness(PcSession session,byte[] pixels)
    {
        var brightness=session.HealerServiceBrightness;if(brightness==15)return;
        for(var i=0;i<pixels.Length;i+=4)for(var c=0;c<3;c++)pixels[i+c]=(byte)(pixels[i+c]*brightness/15);
    }
}
