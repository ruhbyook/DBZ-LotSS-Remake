namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSession
{
    private static bool VegetaAfterVictory(PcSaiyanPhase phase)=>phase is PcSaiyanPhase.VegetaVictoryBoundary or PcSaiyanPhase.VegetaDeparture or PcSaiyanPhase.VegetaDepartureCaption or PcSaiyanPhase.NamekDepartureBoundary;
    private void BeginVegetaDeparture()
    {
        var source=Data.VegetaDeparture;State.Story!.Saiyan!.Phase=PcSaiyanPhase.VegetaDeparture;
        State.Story.Scene=new(){Kind=PcEarlySceneKind.VegetaDeparture,Departure=new(){PodY=source.Pod.Y,VegetaX=source.Vegeta.X}};
    }
    private void ContinueIntoVegetaPod(PcDialogueState dialogue)
    {
        // Message event32 at01:DB9D removes the first Moon card, stores the
        // party and (except a one-record party) captures its current order.
        var slot=State.Inventory.FindIndex(i=>i.Id==0x14);if(slot>=0)State.Inventory.RemoveAt(slot);
        StoreActiveParty();var scene=State.Story!.Scene!;var owner=scene.Departure!;
        if(State.Party.Count!=1)
        {owner.StoredOrder=State.Party.Select(p=>p.Curve!.Value).ToArray();State.Story.Saiyan!.OriginalOrder=owner.StoredOrder.ToArray();}
        dialogue.Operation++;owner.HiddenDialogue=dialogue;State.Dialogue=null;scene.Step=4;scene.Timer=0;
    }
    private void ContinueVegetaDepartureDialogue()
    {
        var story=State.Story!;var scene=story.Scene!;
        if(story.Saiyan!.Phase==PcSaiyanPhase.VegetaDepartureCaption)
        {story.Saiyan.Phase=PcSaiyanPhase.NamekDepartureBoundary;story.Scene=null;return;}
        switch(scene.Step)
        {
            case 1:scene.Step=2;break;
            case 5:scene.Step=6;scene.Timer=0;break;
            case 10:scene.Step=11;scene.Timer=0;break;
            default:throw new InvalidOperationException("Unexpected Vegeta departure dialogue.");
        }
    }
    private void TickVegetaDeparture()
    {
        var scene=State.Story!.Scene!;var d=scene.Departure!;scene.Frames++;
        var even=((State.Ticks-1)&1)==0;
        // Named stages translated from04:B102; no instruction stream or CPU.
        switch(scene.Step)
        {
            case 0:if(scene.Timer++>=96){scene.Step=1;StartMessage(0x4D);}break;
            case 2:if(++d.PodY>=0x360){scene.Step=3;StartMessage(0x4E);}break;
            case 4:
                if(d.VegetaX>=136)
                {scene.Step=5;State.Dialogue=d.HiddenDialogue;d.HiddenDialogue=null;PumpDialogue();}
                else if(even)d.VegetaX++;
                break;
            case 6:
                if(d.PodY>=0x340){if(even)d.PodY--;}
                else if(d.PodY>=0x280){if(scene.Timer<32)scene.Timer++;else d.PodY-=8;}
                else{scene.Step=7;scene.Timer=0;}
                break;
            case 7:if(++scene.Timer>=Data.VegetaDeparture.FadeOut.Length){scene.Step=8;scene.Timer=0;}break;
            case 8:scene.Step=9;scene.Timer=0;break; // B0D3 switches to King Kai's map.
            case 9:scene.Step=10;scene.Timer=0;StartMessage(0x4F);break;
            case 11:
                if(scene.Timer<64)scene.Timer++;
                else if(++scene.ExitFadeTicks>=Data.VegetaDeparture.FadeOut.Length)
                {
                    State.Story.Saiyan!.Phase=PcSaiyanPhase.VegetaDepartureCaption;
                    State.Story.Scene=new(){Kind=PcEarlySceneKind.Caption,Step=12};StartMessage(Data.VegetaDeparture.Caption);
                }
                break;
            default:throw new InvalidOperationException("Departure is waiting for a dialogue page.");
        }
    }
    private static void ValidateVegetaDeparture(PcGameData data,PcSave state)
    {
        var owner=state.Story!.Saiyan!;var scene=state.Story.Scene;
        if(!VegetaAfterVictory(owner.Phase))return;
        if(owner.SourceStage is not(10 or 11))throw new InvalidDataException("Invalid departure source stage.");
        if(owner.Phase==PcSaiyanPhase.VegetaVictoryBoundary)return;
        if(owner.Phase==PcSaiyanPhase.NamekDepartureBoundary)
        {if(scene is not null||state.Dialogue is not null)throw new InvalidDataException("Invalid next cinematic boundary.");return;}
        if(owner.Phase==PcSaiyanPhase.VegetaDepartureCaption)
        {if(scene is not {Kind:PcEarlySceneKind.Caption,Step:12,Departure:null}||scene.Timer!=0||scene.Frames!=0||scene.Actors.Count!=0||state.Dialogue?.Script!=data.VegetaDeparture.Caption)throw new InvalidDataException("Invalid departure caption.");return;}
        if(scene is not {Kind:PcEarlySceneKind.VegetaDeparture,Departure:{} d}||scene.Step is <0 or >11||scene.Step==1&&scene.Timer!=97||scene.Timer is <0 or >97||scene.Frames<0||scene.Frames>2000||scene.Actors.Count!=0||
            scene.PlayerX!=0||scene.PlayerY!=0||scene.Takeoff!=0||scene.ExitFadeTicks<0||scene.ExitFadeTicks>=data.VegetaDeparture.FadeOut.Length||
            d.PodY is <631 or >864||d.VegetaX is <112 or >136||d.StoredOrder.Length>9||d.StoredOrder.Distinct().Count()!=d.StoredOrder.Length||d.StoredOrder.Any(c=>!state.Party.Any(p=>p.Curve==c))||scene.Step>=4&&state.Party.Count!=1&&
            (!d.StoredOrder.SequenceEqual(state.Party.Select(p=>p.Curve!.Value))||!owner.OriginalOrder.SequenceEqual(d.StoredOrder)))
            throw new InvalidDataException("Invalid Vegeta departure clock or actors.");
        var message=scene.Step switch{1=>0x4D,3 or 5=>0x4E,10=>0x4F,_=>-1};
        if(message<0?state.Dialogue is not null:state.Dialogue?.Script!=message)throw new InvalidDataException("Invalid departure dialogue.");
        if((scene.Step==4)!=(d.HiddenDialogue is not null))throw new InvalidDataException("Orphaned hidden departure message.");
        if(d.HiddenDialogue is {} hidden&&(hidden.Script!=0x4E||hidden.Operation!=2||hidden.Page!=0||hidden.WaitTicks!=0||hidden.PendingGift is not null||hidden.Choice is not null||hidden.UnportedEvent is not null||hidden.SourceValue is not null||hidden.SourceKind is not null||hidden.Npc is not null||hidden.StopBeforeOperation is not null))
            throw new InvalidDataException("Invalid suspended departure message.");
        if(scene.Step<=1&&(d.PodY!=data.VegetaDeparture.Pod.Y||d.VegetaX!=112)||scene.Step==2&&d.PodY>=864||scene.Step is 3 or 4 or 5&&d.PodY!=864||scene.Step>=5&&d.VegetaX!=136||scene.Step<=3&&d.StoredOrder.Length!=0||scene.Step>=7&&d.PodY>=640)
            throw new InvalidDataException("Departure placement disagrees with stage.");
    }
}
