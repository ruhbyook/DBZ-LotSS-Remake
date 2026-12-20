namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSession
{
    // Message27's greeting is part of the live BUY/SELL panel. Its preceding
    // balance event does not require a separate text-page acknowledgement.
    private bool SkipShopGreeting()
    {
        if(State is not{Phase:PcPhase.Field,Story:null,Battle:null,RoomDoor:{} door,
            Dialogue:{Script:27,Operation:1,Page:0,Shop:null,PendingGift:null,Choice:null,UnportedEvent:null,WaitTicks:0} dialogue}||
            PcShopCatalog.Stock(door).Count==0)return false;
        var operations=Data.Messages.Single(message=>message.Id==27).Operations;
        if(operations.Length<3||operations[1].Kind!="text"||operations[1].Pages is not{Length:1}||
            operations[2].Kind!="event"||operations[2].Value!=9)return false;
        dialogue.Reveal=null;dialogue.Operation=2;return true;
    }
    private void ResumeShopGreeting(){if(SkipShopGreeting())PumpDialogue();}
}
