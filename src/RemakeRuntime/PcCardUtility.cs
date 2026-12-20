using System.Text.Json;
namespace DbzLotss.RemakeRuntime;

public enum PcCardUtilityPhase { Announcement,Waiting,AfterSwap,Consume }
public sealed class PcEnemyCardTarget
{
    public int Index { get; set; }
    public int PhysicalSlot { get; set; }
    public int Identity { get; set; }
    public PcCard Card { get; set; }=new(1,1,1);
}
public sealed class PcCardUtilityState
{
    public int Item { get; set; }
    public int Slot { get; set; }
    public byte Attributes { get; set; }
    public int InventoryCount { get; set; }
    public PcPhase Context { get; set; }
    public int Map { get; set; }
    public int? Room { get; set; }
    public int Encounter { get; set; }
    public int Round { get; set; }
    public PcCardUtilityPhase Phase { get; set; }
    public int Cursor { get; set; }
    public int Timer { get; set; }
    public PcCard[] OriginalHand { get; set; }=[];
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcEnemyCardTarget? EnemyTarget { get; set; }
}
public static class PcEncounterAvoidance
{
    // 02:D289/D33C runs only after the ordinary rate/delay gates pass.
    // On expiry it returns to the ordinary encounter,skipping special requests.
    public static (byte Counter,bool Active,bool Suppressed) Advance(byte counter)
    {
        if(counter<128)return(counter,false,false);
        var next=unchecked((byte)(counter+1));return next<=133?(next,true,true):((byte)0,true,false);
    }
}
public static class PcTurtleCardRules
{
    public static PcCard Swap(PcCard card)=>new(card.Defense,card.Attack,card.Style);
}
public sealed partial class PcSession
{
    public bool CardUtilityActive=>State.CardUtility is not null;
    public bool CardUtilityNeedsConfirmation=>State.CardUtility?.Phase==PcCardUtilityPhase.Announcement;
    public bool CardUtilityAcknowledgmentActive=>State.CardUtility?.Item is 21 or 24;
    //01:EB96 accepts source A only; B and directions leave carried stock intact.
    public void UpdateCardUtilityAcknowledgment(PcFieldMenuInput input)
    {
        if(!CardUtilityAcknowledgmentActive)throw new InvalidOperationException("No utility acknowledgment is active.");
        if(input.Confirm&&CardUtilityNeedsConfirmation)ConfirmCardUtility();
    }
    public bool CanUseCardUtility(int slot)
    {
        if((uint)slot>=State.Inventory.Count)return false;
        return State.Inventory[slot].Id switch{21=>CanOpenFieldItems,24=>CanOpenBattleItems,25=>CanOpenFieldItems||CanOpenBattleItems,_=>false};
    }
    private void BeginCardUtility(int slot)
    {
        if(!CanUseCardUtility(slot))throw new InvalidOperationException("This utility card is not available here.");
        var item=State.Inventory[slot];
        State.CardUtility=new(){Item=item.Id,Slot=slot,Attributes=item.Attributes,InventoryCount=State.Inventory.Count,Context=State.Phase,Map=State.Map,Room=State.RoomDoor,Encounter=State.Battle?.Encounter??0,Round=State.Battle?.Round??0,Phase=item.Id==25?PcCardUtilityPhase.Waiting:PcCardUtilityPhase.Announcement,OriginalHand=State.Hand.ToArray()};
        if(item.Id is 21 or 24)State.EncounterAvoidance=128;
    }
    private PcBattleItemResult UseBattleCardUtility(int slot)
    {
        var copy=new PcSession(Content,JsonSerializer.Deserialize<PcSave>(Save())!);var item=copy.State.Inventory[slot].Id;copy.BeginCardUtility(slot);State=copy.State;return new(item,-1,0,0,0,0);
    }
    public void ConfirmCardUtility()
    {
        if(!CardUtilityNeedsConfirmation)throw new InvalidOperationException("No card confirmation is ready.");
        // EB96 acknowledges first; shared DDCF teardown runs on the next tick.
        State.CardUtility!.Phase=PcCardUtilityPhase.Consume;
    }
    private void CompleteCardUtility()
    {
        var n=State.CardUtility!;
        if(State.Inventory.Count!=n.InventoryCount||(uint)n.Slot>=State.Inventory.Count||State.Inventory[n.Slot]!=new PcInventoryItem(n.Item,n.Attributes))throw new InvalidOperationException("The selected utility card changed.");
        State.Inventory.RemoveAt(n.Slot);State.CardUtility=null;
    }
    public void TickCardUtility()
    {
        var n=State.CardUtility??throw new InvalidOperationException("No timed utility card is active.");if(n.Item==25){TickMotionAudioRelease();TickIdleNativeGraphicsClock();}State.Ticks++;
        if(n.Item==29){TickPiccoloCard(n);return;}
        switch(n.Phase)
        {
            case PcCardUtilityPhase.Announcement:return;
            case PcCardUtilityPhase.Waiting:
                if(++n.Timer==96){State.Hand[n.Cursor]=PcTurtleCardRules.Swap(State.Hand[n.Cursor]);n.Phase=PcCardUtilityPhase.AfterSwap;n.Timer=0;}return;
            case PcCardUtilityPhase.AfterSwap:
                if(++n.Timer==32){n.Timer=0;if(++n.Cursor==5)n.Phase=PcCardUtilityPhase.Consume;else n.Phase=PcCardUtilityPhase.Waiting;}return;
            case PcCardUtilityPhase.Consume:CompleteCardUtility();return;
            default:throw new InvalidDataException("Invalid utility card phase.");
        }
    }
    private static void ValidateCardUtility(PcSave state)
    {
        if(state.EncounterAvoidance!=0&&state.EncounterAvoidance is <128 or >133)throw new InvalidDataException("Invalid encounter prevention lifetime.");
        if(state.CardUtility is not{} n)return;
        if(n.Item is not(21 or 24 or 25 or 29)||!Enum.IsDefined(n.Phase)||n.Context!=state.Phase||n.Context is not(PcPhase.Field or PcPhase.Battle)||n.Map!=state.Map||n.Room!=state.RoomDoor||n.InventoryCount!=state.Inventory.Count||(uint)n.Slot>=state.Inventory.Count||state.Inventory[n.Slot]!=new PcInventoryItem(n.Item,n.Attributes)||n.OriginalHand is not{Length:5}||n.OriginalHand.Any(c=>c is null||c.Attack is <1 or >8||c.Defense is <1 or >8||c.Style>7)||state.Dialogue is not null||state.PendingFieldScript is not null||n.Context==PcPhase.Field&&(state.Story is not null||state.Battle is not null||n.Item is 24 or 29||n.Encounter!=0||n.Round!=0)||n.Context==PcPhase.Battle&&(n.Item==21||state.Battle is not{} b||b.Encounter!=n.Encounter||b.Round!=n.Round||b.ScouterScan is not null||b.EventCursor!=b.Events.Count||state.Story?.Stage is PcStoryStage.KingKaiTraining||state.Story?.Gravity?.Phase==PcGravityPhase.Training||state.Story?.Piccolo?.Phase==PcNamekPiccoloPhase.Training))
            throw new InvalidDataException("Invalid utility card ownership.");
        if(n.Item==29){ValidatePiccoloCard(state,n);return;}
        if(n.EnemyTarget is not null)throw new InvalidDataException("Unexpected enemy-card target.");
        if(n.Item!=25)
        {
            if(n.Phase is not(PcCardUtilityPhase.Announcement or PcCardUtilityPhase.Consume)||n.Timer!=0||n.Cursor!=0||state.EncounterAvoidance!=128||!state.Hand.SequenceEqual(n.OriginalHand))throw new InvalidDataException("Invalid encounter prevention confirmation.");return;
        }
        var valid=n.Phase switch{PcCardUtilityPhase.Waiting=>n.Cursor is >=0 and <5&&n.Timer is >=0 and <96,PcCardUtilityPhase.AfterSwap=>n.Cursor is >=0 and <5&&n.Timer is >=0 and <32,PcCardUtilityPhase.Consume=>n.Cursor==5&&n.Timer==0,_=>false};
        if(!valid)throw new InvalidDataException("Invalid Turtle card timer.");
        var count=n.Cursor+(n.Phase==PcCardUtilityPhase.AfterSwap?1:0);var expected=n.OriginalHand.Select((c,i)=>i<count?PcTurtleCardRules.Swap(c):c);
        if(!state.Hand.SequenceEqual(expected))throw new InvalidDataException("Turtle card values differ from their saved progression.");
    }
}
