using System.Text.Json;
using System.Text.Json.Serialization;
namespace DbzLotss.RemakeRuntime;

// Original AB76/EB84 confirmation owns the still-present inventory record.
// Activation and the existing transaction happen once, on source A only.
public sealed class PcItemActivation
{
    public int Slot { get; set; }
    public int Item { get; set; }
    public byte Attributes { get; set; }
    public int InventoryCount { get; set; }
    public PcPhase Context { get; set; }
    public int Map { get; set; }
    public int X { get; set; }
    public int Y { get; set; }
    public int? Room { get; set; }
    public int Encounter { get; set; }
    public int Round { get; set; }
}
public sealed partial class PcSave
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public PcItemActivation? ItemActivation { get; set; }
}
public sealed partial class PcSession
{
    public bool ItemActivationActive => State.ItemActivation is not null;
    public bool CanPresentItemActivation(int slot) => PcFieldMenuRenderer.ActivationAvailable(this) &&
        (uint)slot<State.Inventory.Count && (State.Inventory[slot].Id switch
        {
            16 or 17 => State.Phase==PcPhase.Field && CanUseFieldUtility(slot),
            20 => CanUseMoon(slot),
            26 => CanUseGohanSupport(slot),
            _ => false
        });
    public void BeginItemActivation(int slot)
    {
        if (!CanPresentItemActivation(slot)) throw new InvalidOperationException("No supported item confirmation is ready.");
        var item=State.Inventory[slot];
        if(item.Id is 16 or 17)State.Scouter=new(){Item=item.Id,Counter=128};
        // 01:EC9D -> EB73: queue the request, retain stock until fresh A.
        if(item.Id==26){State.Battle!.GohanSupportFlags|=32;State.EncounterAvoidance=128;}
        State.ItemActivation=new(){Slot=slot,Item=item.Id,Attributes=item.Attributes,InventoryCount=State.Inventory.Count,
            Context=State.Phase,Map=State.Map,X=State.X,Y=State.Y,Room=State.RoomDoor,
            Encounter=State.Battle?.Encounter??0,Round=State.Battle?.Round??0};
    }
    public void TickItemActivation()
    {
        if (!ItemActivationActive) throw new InvalidOperationException("No item confirmation is active.");
        State.Ticks++;
    }
    public void ConfirmItemActivation()
    {
        var owner=State.ItemActivation??throw new InvalidOperationException("No item confirmation is active.");
        // Work on a candidate: a rejected continuation retains both owner and stock.
        var copy=new PcSession(Content,JsonSerializer.Deserialize<PcSave>(Save())!);
        copy.State.ItemActivation=null;
        if(owner.Context==PcPhase.Field)copy.UseFieldUtility(owner.Slot);
        else copy.UseBattleItem(owner.Slot,-1);
        State=copy.State;
    }
    public void CancelItemActivation()
    {
        var owner=State.ItemActivation??throw new InvalidOperationException("No item confirmation is active.");
        // EB54 accepts B before the Moon is queued. Scouter E633 waits for A.
        if(owner.Item==20)State.ItemActivation=null;
    }
    private static void ValidateItemActivation(PcSave state,PcGameData data)
    {
        if(state.ItemActivation is not{} n)return;
        if(n.Item is not(16 or 17 or 20 or 26)||n.Context is not(PcPhase.Field or PcPhase.Battle)||n.Context!=state.Phase||n.Map!=state.Map||n.X!=state.X||n.Y!=state.Y||n.Room!=state.RoomDoor||
            n.InventoryCount!=state.Inventory.Count||(uint)n.Slot>=state.Inventory.Count||
            state.Inventory[n.Slot]!=new PcInventoryItem(n.Item,n.Attributes)||state.Dialogue is not null||
            state.PendingFieldScript is not null||state.CardUtility is not null||state.RunResult is not null||state.FieldFlight is not null||state.Radar is not null||
            n.Context==PcPhase.Field&&(n.Item is 20 or 26||state.Scouter is not{Counter:128}||state.Scouter.Item!=n.Item||state.Story is not null||state.Battle is not null||n.Encounter!=0||n.Round!=0)||
            n.Context==PcPhase.Battle&&(n.Item is not(20 or 26)||state.Battle is not{} b||b.Encounter!=n.Encounter||b.Round!=n.Round||
                b.Presentation is not null||b.ScouterScan is not null||b.DendeRecovery is not null||b.EventCursor!=b.Events.Count||
                b.RaditzDialogue is not null||
                n.Item==20&&PcMoonSupport.Find(state.Party.Select(p=>p.ToRecord(data)).ToArray())<0||
                n.Item==26&&(b.Encounter!=5||b.GohanSupportFlags is not(32 or 48)||state.EncounterAvoidance!=128)))
            throw new InvalidDataException("Invalid saved item confirmation.");
    }
}
