using System.Text.Json;
using System.Text.Json.Serialization;
using DbzLotss.RemakeCore.Random;
namespace DbzLotss.RemakeRuntime;

// Native01:E0DA/E105/E130/E14F/E2A5/ECF9. The source item remains carried
// until DDCF (or E324 for one Porunga charge), after the actual frame program.
public sealed class PcHandChange
{
    public int Slot { get; set; }
    public int Item { get; set; }
    public int Target { get; set; }
    public bool PorungaWish { get; set; }
    public PcPhase Context { get; set; }
    public int Map { get; set; }
    public int X { get; set; }
    public int Y { get; set; }
    public int? Room { get; set; }
    public int Encounter { get; set; }
    public int Round { get; set; }
    public long StartTicks { get; set; }
    public ushort StartCounter { get; set; }
    public ushort AttackRandom { get; set; }
    public ushort DefenseRandom { get; set; }
    public int Steps { get; set; }
    public PcInventoryItem[] Inventory { get; set; } = [];
    public PcCard[] OriginalHand { get; set; } = [];
    public static int Duration(int item,bool porungaWish=false) => item switch {13=>258,15=>porungaWish?534:535,10=>225,11 or 12 or 28=>193,_=>throw new ArgumentOutOfRangeException(nameof(item))};
    [JsonIgnore]
    public int ProgramSteps => Steps+(PorungaWish?1:0);
    [JsonIgnore]
    public int ActiveCard => Item==15?Math.Min(4,Math.Max(0,ProgramSteps-2)/97):Target;
    [JsonIgnore]
    public int DisplayTimer => Item==15?(Math.Max(0,ProgramSteps-2)%97==96?0:Math.Max(0,ProgramSteps-2)%97):Steps<=(Item==10?128:96)?Math.Max(0,Steps-1):0;
    [JsonIgnore]
    public int BackMask
    {
        get
        {
            if(Item!=13)return 0;
            // Vblank uploads the previous callback queue before its new writes.
            var visible=Steps-1;
            if(visible<=96)return (1<<Math.Min(5,Math.Max(0,visible-1)/16))-1;
            var revealed=Math.Clamp((visible-129)/16,0,5);
            return 31&~((1<<revealed)-1);
        }
    }
}
public sealed partial class PcSave
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public PcHandChange? HandChange { get; set; }
}
public sealed partial class PcSession
{
    public bool HandChangeActive => State.HandChange is not null;
    private static T HandChangeCopy<T>(T value)=>JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(value,SaveOptions))!;
    public bool CanPresentHandChange(int slot,int target=-1,bool porungaWish=false)
    {
        if(!PcFieldMenuRenderer.HandChangeAvailable(this)||(uint)slot>=State.Inventory.Count)return false;
        var id=State.Inventory[slot].Id;
        if(porungaWish)return id==15&&target==-1&&CanUsePorungaWish(slot,PcPorungaWish.Hand);
        return id switch
        {
            10 or 11 or 12 or 28=>HandItemTargets(slot).Contains(target),
            13=>target==-1&&CanUseOolong(slot),
            15=>target==-1&&CanOpenFieldItems&&CanUseFieldUtility(slot),
            _=>false
        };
    }
    public void BeginHandChange(int slot,int target=-1,bool porungaWish=false)
    {
        if(!CanPresentHandChange(slot,target,porungaWish))throw new ArgumentException("Choose an available hand-changing item and eligible target.");
        State.HandChange=new(){Slot=slot,Item=State.Inventory[slot].Id,Target=target,PorungaWish=porungaWish,
            Context=State.Phase,Map=State.Map,X=State.X,Y=State.Y,Room=State.RoomDoor,
            Encounter=State.Battle?.Encounter??0,Round=State.Battle?.Round??0,
            StartTicks=State.Ticks,StartCounter=FrameCounter,AttackRandom=State.AttackRandom,DefenseRandom=State.DefenseRandom,
            Inventory=HandChangeCopy(State.Inventory.ToArray()),OriginalHand=State.Hand.ToArray()};
    }
    private static (PcCard[] Hand,ushort Attack,ushort Defense) HandChangeExpected(PcGameData data,PcHandChange n)
    {
        var hand=n.OriginalHand.ToArray();var rng=new OriginalRandomState(n.AttackRandom,n.DefenseRandom);
        if(n.Item==13&&n.Steps>=97)
        {
            // E18E/C236 draws all5 in one callback, after the sixth16-frame
            // boundary. Their style uses this saved0051, never the begin clock.
            for(var i=0;i<5;i++)
            {var c=rng.GenerateCompactCard(data.HandProfile,unchecked((byte)(n.StartCounter+96)));hand[i]=new(c.Attack,c.Defense,c.Mode);}
        }
        else if(n.Item==15)
        {
            // E2D6 changes card at97,194,291,388,485; E2F2 advances on
            // the following frame. DD54 waits48 only after the last card.
            for(var i=0;i<5;i++)if(n.ProgramSteps>=(i+1)*97)hand[i]=new(8,8,5);
        }
        else if(n.Item is 10 or 11 or 12 or 28&&n.Steps>=(n.Item==10?128:96))
        {
            var c=hand[n.Target];hand[n.Target]=n.Item switch
            {10=>c with{Attack=8},11=>c with{Defense=8},12=>c with{Style=5},28=>new(8,8,7),_=>c};
        }
        return(hand,rng.Attack,rng.Defense);
    }
    private static PcInventoryItem[] HandChangeInventory(PcHandChange n)
    {
        var stock=n.Inventory.ToArray();
        if(n.PorungaWish&&n.Steps>=485)
        {
            // E2F2/E30E debits and marks the wish immediately after the last
            // cursor advance, before DD54's48-frame tail. E324 only deletes
            // an exhausted record or resumes the remaining wish menu.
            var item=stock[n.Slot];var before=item.Porunga??PcPorungaStock.Fresh;
            stock[n.Slot]=item with{Porunga=new(before.Charge-50,(byte)(before.UsedWishes|0x80))};
        }
        return stock;
    }
    private static bool ExhaustedHandChangeStock(PcSave state,int slot,PcInventoryItem item)=>
        state.HandChange is{Item:15,PorungaWish:true,Steps:>=485} n&&n.Slot==slot&&
        item is{Id:15,Porunga:{Charge:0,UsedWishes:0xE0}};
    public void TickHandChange()
    {
        var n=State.HandChange??throw new InvalidOperationException("No hand-changing item is active.");
        // Native frame callbacks read the old clock before the NMI increment.
        n.Steps++;State.Inventory=HandChangeInventory(n).ToList();var expected=HandChangeExpected(Data,n);State.Hand=expected.Hand.ToList();
        State.AttackRandom=expected.Attack;State.DefenseRandom=expected.Defense;
        TickMotionAudioRelease();TickIdleNativeGraphicsClock();State.Ticks=checked(State.Ticks+1);
        if(State.Map==24&&State.ChaseField is{} field)field.Counter=FrameCounter;
        if(n.Steps!=PcHandChange.Duration(n.Item,n.PorungaWish))return;
        if(!n.PorungaWish||State.Inventory[n.Slot].Porunga!.Charge==0)State.Inventory.RemoveAt(n.Slot);
        State.HandChange=null;
    }
    private static void ValidateHandChange(PcContent content,PcSave state)
    {
        if(state.HandChange is not{} n)return;
        if(n.Item is not(10 or 11 or 12 or 13 or 15 or 28)||n.Context!=state.Phase||n.Context is not(PcPhase.Field or PcPhase.Battle)||
            n.Map!=state.Map||n.X!=state.X||n.Y!=state.Y||n.Room!=state.RoomDoor||n.StartTicks<0||n.Steps<0||n.Steps>=PcHandChange.Duration(n.Item,n.PorungaWish)||
            state.Ticks-n.StartTicks!=n.Steps||unchecked((ushort)(state.Ticks+state.FrameCounterOffset.GetValueOrDefault()))!=unchecked((ushort)(n.StartCounter+n.Steps))||
            n.Inventory is not{Length:>0}||n.Inventory.Any(i=>i is null)||(uint)n.Slot>=n.Inventory.Length||n.Inventory[n.Slot].Id!=n.Item||
            JsonSerializer.Serialize(HandChangeInventory(n),SaveOptions)!=JsonSerializer.Serialize(state.Inventory.ToArray(),SaveOptions)||
            n.OriginalHand is not{Length:5}||n.OriginalHand.Any(c=>c is null||c.Attack is<1 or>8||c.Defense is<1 or>8||c.Style>7)||
            (n.Item is 10 or 11 or 12 or 28?(uint)n.Target>=5:n.Target!=-1)||n.PorungaWish&&(n.Item!=15||n.Context!=PcPhase.Battle)||
            state.Dialogue is not null||state.PendingFieldScript is not null||state.CardUtility is not null||state.ItemActivation is not null||state.BattleRecovery is not null||state.RunResult is not null||state.Radar is not null||state.FieldFlight is not null||
            n.Context==PcPhase.Field&&(state.Battle is not null||state.Story is not null||n.Encounter!=0||n.Round!=0)||
            n.Context==PcPhase.Battle&&(state.Battle is not{} b||n.Encounter!=b.Encounter||n.Round!=b.Round||b.Presentation is not null||b.Introduction is not null||b.ScouterScan is not null||b.DendeRecovery is not null||b.EventCursor!=b.Events.Count))
            throw new InvalidDataException("Invalid saved hand-changing item owner.");
        var expected=HandChangeExpected(content.Data,n);
        if(!state.Hand.SequenceEqual(expected.Hand)||state.AttackRandom!=expected.Attack||state.DefenseRandom!=expected.Defense)
            throw new InvalidDataException("Saved hand-changing values/RNG differ from their native frame program.");
        // Validate selection against the unmodified parent. This also retains
        // refusal, attributes, per-target eligibility and Porunga stock rules.
        var parent=HandChangeCopy(state);parent.HandChange=null;parent.GiftMenu=null;parent.Hand=n.OriginalHand.ToList();parent.Inventory=HandChangeCopy(n.Inventory.ToList());
        parent.Ticks=n.StartTicks;parent.FrameCounterOffset=unchecked((ushort)(n.StartCounter-n.StartTicks));
        parent.AttackRandom=n.AttackRandom;parent.DefenseRandom=n.DefenseRandom;
        if(parent.Map==24&&parent.ChaseField is{} chase)chase.Counter=n.StartCounter;
        if(!new PcSession(content,parent).CanPresentHandChange(n.Slot,n.Target,n.PorungaWish))
            throw new InvalidDataException("Invalid saved hand-changing selection.");
    }
}
