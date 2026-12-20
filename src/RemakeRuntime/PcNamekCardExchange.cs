namespace DbzLotss.RemakeRuntime;

public enum PcCardExchangePhase { Introduction,Unavailable,FirstGift,BeforeSecondGift,SecondGift,Completed }
public sealed class PcNamekCardExchange
{
    public PcCardExchangePhase Phase { get; set; }
    public int Timer { get; set; }
    public int X { get; set; }
    public int Y { get; set; }
    public int Facing { get; set; }
}
public sealed partial class PcSession
{
    private bool CardExchangeNeedsTicks=>State.Story?.CardExchange?.Phase==PcCardExchangePhase.BeforeSecondGift;
    private void BeginCardExchange()
    {
        if(State.Phase!=PcPhase.Field||State.Map!=49||State.RoomDoor!=62||State.Story is not null||State.Dialogue is not null||State.Flying||State.PendingFieldScript is not(null or 65))throw new InvalidOperationException("No Namek card exchange.");
        State.PendingFieldScript=null;if(!QuestFlag(21))State.CardExchangeRoomOpen=true;
        var n=new PcNamekCardExchange{X=State.X,Y=State.Y,Facing=State.Facing};State.Story=new(){Stage=PcStoryStage.NamekCardExchange,CardExchange=n};
        if(QuestFlag(21)){n.Phase=PcCardExchangePhase.Completed;StartMessage(360);return;}
        if(!QuestFlag(19)){StartMessage(284);return;}
        // Native64 (03:D11F) consumes the first Scouter pair. Fusion uses
        // Native65 (03:D144), a distinct palette flash. Prior flag20 remains set.
        ConsumeExchangeScouters();
        if(!QuestFlag(20)){n.Phase=PcCardExchangePhase.Unavailable;StartMessage(283);return;}
        CardExchangeGift(PcCardExchangePhase.FirstGift,358,24);
    }
    private void ConsumeExchangeScouters()
    {
        // Native64 tests INVENTORY IDs10/11hex, not quest16/17. Consume
        // one of each only when both exist; preserve duplicate cards.
        if(!State.Inventory.Any(i=>i.Id==16)||!State.Inventory.Any(i=>i.Id==17))return;
        QuestFlag(20,true);State.Inventory.RemoveAt(State.Inventory.FindIndex(i=>i.Id==16));State.Inventory.RemoveAt(State.Inventory.FindIndex(i=>i.Id==17));
    }
    private void CardExchangeGift(PcCardExchangePhase phase,int message,int item)
    {
        var n=State.Story!.CardExchange!;n.Phase=phase;n.Timer=0;
        State.Dialogue=new(){Script=message,SourceValue=item,SourceKind="item"};PumpDialogue();
    }
    private void ContinueCardExchange()
    {
        var n=State.Story!.CardExchange!;
        switch(n.Phase)
        {
            case PcCardExchangePhase.Introduction:QuestFlag(19,true);State.Story=null;break;
            case PcCardExchangePhase.Unavailable or PcCardExchangePhase.Completed:State.Story=null;break;
            case PcCardExchangePhase.FirstGift:n.Phase=PcCardExchangePhase.BeforeSecondGift;break;
            case PcCardExchangePhase.SecondGift:QuestFlag(21,true);State.Story=null;break;
            default:throw new InvalidOperationException("No card-exchange dialogue continuation.");
        }
    }
    private void TickCardExchange()
    {
        var n=State.Story!.CardExchange!;State.Ticks++;
        if(++n.Timer==32)CardExchangeGift(PcCardExchangePhase.SecondGift,359,29);
    }
    private static void ValidateCardExchange(PcGameData data,PcSave s)
    {
        var story=s.Story!;var n=story.CardExchange;
        if(n is null||!Enum.IsDefined(n.Phase)||s.Phase!=PcPhase.Field||s.Battle is not null||s.Map!=49||s.RoomDoor!=62||s.Flying||s.PendingFieldScript is not null||s.X!=n.X||s.Y!=n.Y||s.Facing!=n.Facing||story.RemainingTicks!=0||typeof(PcStoryState).GetProperties().Any(p=>p.Name is not(nameof(PcStoryState.Stage) or nameof(PcStoryState.CardExchange) or nameof(PcStoryState.RemainingTicks))&&p.GetValue(story) is not null))throw new InvalidDataException("Invalid Namek card exchange owner.");
        var flags=s.StoryFlags;
        if(n.Phase==PcCardExchangePhase.Introduction?(flags.Contains("quest:19")||flags.Contains("quest:21")):n.Phase==PcCardExchangePhase.Completed?!flags.Contains("quest:21"):!flags.Contains("quest:19")||flags.Contains("quest:21"))throw new InvalidDataException("Invalid card exchange branch flags.");
        if(n.Phase==PcCardExchangePhase.Unavailable?flags.Contains("quest:20"):n.Phase is PcCardExchangePhase.FirstGift or PcCardExchangePhase.BeforeSecondGift or PcCardExchangePhase.SecondGift&&!flags.Contains("quest:20"))throw new InvalidDataException("Invalid exchange eligibility.");
        if(n.Phase==PcCardExchangePhase.BeforeSecondGift)
        {if(n.Timer is <0 or >=32||s.Dialogue is not null)throw new InvalidDataException("Invalid exchange gift wait.");return;}
        var message=n.Phase switch{PcCardExchangePhase.Introduction=>284,PcCardExchangePhase.Unavailable=>283,PcCardExchangePhase.FirstGift=>358,PcCardExchangePhase.SecondGift=>359,_=>360};
        var item=n.Phase==PcCardExchangePhase.FirstGift?24:n.Phase==PcCardExchangePhase.SecondGift?29:(int?)null;
        if(n.Timer!=0||s.Dialogue is not{} d||d.Script!=message||d.SourceValue!=item||d.SourceKind!=(item is null?null:"item")||d.GiftAttributes is not null||d.Npc is not null||d.TargetValue is not null||d.Money!=0||d.WaitTicks!=0||d.LastConditionFlag!=0||d.UnportedEvent is not null||d.Choice is not null||d.Shop is not null||d.StopBeforeOperation is not null||d.PendingGift is{} pending&&pending!=item)throw new InvalidDataException("Invalid exchange narration.");
    }
}
