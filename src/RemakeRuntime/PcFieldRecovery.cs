using System.Text.Json;
namespace DbzLotss.RemakeRuntime;

public enum PcFieldRecoveryPhase { Restoring,Wait }
public sealed class PcFieldRecoveryTarget
{
    public int Index { get; set; }
    public int Identity { get; set; }
    public int StartHp { get; set; }
    public int StartKi { get; set; }
    public int GoalHp { get; set; }
    public int GoalKi { get; set; }
    public int Hp { get; set; }
    public int Ki { get; set; }
}
public sealed class PcFieldRecovery
{
    public PcFieldRecoveryPhase Phase { get; set; }
    public int Slot { get; set; }
    public int Item { get; set; }
    public int InventoryCount { get; set; }
    public int PartyCount { get; set; }
    public PcFieldRecoveryTarget[] Targets { get; set; }=[];
    public int Cursor { get; set; }
    public int Remaining { get; set; }
    public int Map { get; set; }
    public int X { get; set; }
    public int Y { get; set; }
    public int Facing { get; set; }
    public bool Flying { get; set; }
    public int? RoomDoor { get; set; }
}
public static class PcFieldRecoveryRules
{
    public static bool Supported(int item)=>item is >=0 and <=4 or 8 or 14 || PcModCard.Custom(item);
    public static bool HpItem(int item)=>item is 0 or 1 or 2 or 8 or 14 || PcModCard.Custom(item);
    public static bool KiItem(int item)=>item is 3 or 4 or 8 or 14 || PcModCard.Custom(item);
    public static (int Hp,int Ki) Goals(int item,int hp,int ki,int maxHp,int maxKi)
    {
        if(!Supported(item))throw new ArgumentOutOfRangeException(nameof(item));
        return(item switch{0 or 8 or 14=>maxHp,1=>Math.Min(maxHp,(hp+50)&65535),2=>Math.Min(maxHp,(hp+25)&65535),_=>hp},item switch{3 or 8 or 14=>maxKi,4=>Math.Min(maxKi,(ki+10)&65535),_=>ki});
    }
    internal static (int Hp,int Ki) Goals(PcGameData data,int item,int hp,int ki,int maxHp,int maxKi) =>
        data.ProjectCards.TryGetValue(item,out var card) ? card.Restore(hp,ki,maxHp,maxKi) : Goals(item,hp,ki,maxHp,maxKi);
    // 01:DD2A/DEA6 preserve word arithmetic and compare after each increment.
    public static int Step(int value,int goal,int increment)=>Math.Min(goal,(value+increment)&65535);
}
public sealed partial class PcSession
{
    public const int WholeFieldParty=-1;
    public bool CanOpenFieldItems=>!ContentModuleActive&&FullBagAllowsItemApi&&!HandChangeActive&&!ItemActivationActive&&!FieldFlightActive&&!RadarActive&&!CardUtilityActive&&State.Phase==PcPhase.Field&&State.Story is null&&State.Battle is null&&State.Dialogue is null&&State.PendingFieldScript is null;
    public IReadOnlyList<int> FieldItemSelectionTargets(int slot)
    {
        if (!CanOpenFieldItems || (uint)slot >= State.Inventory.Count) return [];
        var item = State.Inventory[slot].Id;
        if (!PcFieldRecoveryRules.Supported(item)) return [];
        if (item == 14) return FieldItemTargets(slot);
        return State.Party.Select((p,i)=>(p,i)).Where(v=>v.p.Hp>0&&!v.p.Unavailable&&
            (v.p.ToRecord(Data).SlotFlags&0xC0)==0xC0).Select(v=>v.i).ToArray();
    }
    public IReadOnlyList<int> FieldItemTargets(int slot)
    {
        if(!CanOpenFieldItems||(uint)slot>=State.Inventory.Count)return [];
        var item=State.Inventory[slot].Id;if(!PcFieldRecoveryRules.Supported(item))return [];
        // Shenron iterates every physical record,including occupied/guest
        // lanes. It changes HP/Ki only; stored actors are not that roster.
        if(item==14)return State.Party.Any(p=>p.Hp<p.MaxHp||p.Ki<p.MaxKi)?new[]{WholeFieldParty}:[];
        return State.Party.Select((p,i)=>(p,i)).Where(v=>v.p.Hp>0&&!v.p.Unavailable&&(v.p.ToRecord(Data).SlotFlags&0xC0)==0xC0&&(CuresStatus(item)||CanSetCardFlag(item)||PcFieldRecoveryRules.Goals(Data,item,v.p.Hp,v.p.Ki,v.p.MaxHp,v.p.MaxKi)!=(v.p.Hp,v.p.Ki))).Select(v=>v.i).ToArray();
    }
    public void BeginFieldRecovery(int slot,int target)
    {
        if(!FieldItemTargets(slot).Contains(target))throw new ArgumentException("Choose a recovery card and eligible field target.");
        var candidate=new PcSession(Content,JsonSerializer.Deserialize<PcSave>(Save())!);candidate.StartFieldRecovery(slot,target);State=candidate.State;
    }
    private void StartFieldRecovery(int slot,int target)
    {
        var item=State.Inventory[slot].Id;var indices=item==14?Enumerable.Range(0,State.Party.Count).ToArray():new[]{target};
        var owner=new PcFieldRecovery{Slot=slot,Item=item,InventoryCount=State.Inventory.Count,PartyCount=State.Party.Count,Map=State.Map,X=State.X,Y=State.Y,Facing=State.Facing,Flying=State.Flying,RoomDoor=State.RoomDoor};
        owner.Targets=indices.Select(i=>{var p=State.Party[i];var goal=PcFieldRecoveryRules.Goals(Data,item,p.Hp,p.Ki,p.MaxHp,p.MaxKi);if(p.Hp==0)p.BodyFlags=p.ToRecord(Data).SlotFlags;return new PcFieldRecoveryTarget{Index=i,Identity=p.Id,StartHp=p.Hp,StartKi=p.Ki,GoalHp=goal.Hp,GoalKi=goal.Ki,Hp=p.Hp,Ki=p.Ki};}).ToArray();
        State.Story=new(){Stage=PcStoryStage.FieldRecovery,Recovery=owner};
    }
    private void TickFieldRecovery()
    {
        var owner=State.Story!.Recovery!;State.Ticks++;
        if(owner.Phase==PcFieldRecoveryPhase.Wait)
        {
            if(--owner.Remaining!=0)return;
            if(++owner.Cursor<owner.Targets.Length){owner.Phase=PcFieldRecoveryPhase.Restoring;return;}
            State.Inventory.RemoveAt(owner.Slot);State.Story=null;ApplyCardFlag(owner.Item);return;
        }
        var target=owner.Targets[owner.Cursor];var p=State.Party[target.Index];
        if(PcFieldRecoveryRules.HpItem(owner.Item))p.Hp=target.Hp=PcFieldRecoveryRules.Step(p.Hp,target.GoalHp,11);
        if(PcFieldRecoveryRules.KiItem(owner.Item))p.Ki=target.Ki=PcFieldRecoveryRules.Step(p.Ki,target.GoalKi,4);
        if(p.Hp==target.GoalHp&&p.Ki==target.GoalKi){owner.Phase=PcFieldRecoveryPhase.Wait;owner.Remaining=owner.Item==14?24:48;}
    }
    private static void ValidateFieldRecovery(PcGameData data,PcSave state)
    {
        var owner=state.Story!.Recovery;
        if(owner is null||!Enum.IsDefined(owner.Phase)||state.Phase!=PcPhase.Field||state.Battle is not null||state.Dialogue is not null||state.PendingFieldScript is not null||state.Story.RemainingTicks!=0||state.Story.Scene is not null||typeof(PcStoryState).GetProperties().Any(p=>p.Name is not(nameof(PcStoryState.Recovery) or nameof(PcStoryState.Stage) or nameof(PcStoryState.RemainingTicks))&&p.GetValue(state.Story) is not null))throw new InvalidDataException("Invalid field recovery owner.");
        if(!PcFieldRecoveryRules.Supported(owner.Item)||owner.InventoryCount!=state.Inventory.Count||(uint)owner.Slot>=state.Inventory.Count||state.Inventory[owner.Slot].Id!=owner.Item||owner.PartyCount!=state.Party.Count||owner.Targets is null||owner.Targets.Length==0||owner.Cursor<0||owner.Cursor>=owner.Targets.Length||owner.Map!=state.Map||owner.X!=state.X||owner.Y!=state.Y||owner.Facing!=state.Facing||owner.Flying!=state.Flying||owner.RoomDoor!=state.RoomDoor)throw new InvalidDataException("Invalid field recovery origin/stock.");
        if(owner.Targets.Any(t=>t is null)||(owner.Item==14?!owner.Targets.Select(t=>t.Index).SequenceEqual(Enumerable.Range(0,state.Party.Count)):owner.Targets.Length!=1))throw new InvalidDataException("Invalid field recovery roster.");
        if(owner.Item==14&&!owner.Targets.Any(t=>(uint)t.Index<state.Party.Count&&(t.StartHp<state.Party[t.Index].MaxHp||t.StartKi<state.Party[t.Index].MaxKi)))throw new InvalidDataException("Fully restored party cannot start Shenron recovery.");
        if(owner.Phase==PcFieldRecoveryPhase.Restoring?owner.Remaining!=0:owner.Remaining<1||owner.Remaining>(owner.Item==14?24:48))throw new InvalidDataException("Invalid recovery wait.");
        for(var i=0;i<owner.Targets.Length;i++)
        {
            var t=owner.Targets[i];if((uint)t.Index>=state.Party.Count)throw new InvalidDataException("Invalid recovery target.");var p=state.Party[t.Index];
            if(p.Id!=t.Identity||t.StartHp<0||t.StartHp>p.MaxHp||t.StartKi<0||t.StartKi>p.MaxKi||(t.GoalHp,t.GoalKi)!=PcFieldRecoveryRules.Goals(data,owner.Item,t.StartHp,t.StartKi,p.MaxHp,p.MaxKi)||(p.Hp,p.Ki)!=(t.Hp,t.Ki)||i>owner.Cursor&&(t.Hp!=t.StartHp||t.Ki!=t.StartKi)||i<owner.Cursor&&(t.Hp!=t.GoalHp||t.Ki!=t.GoalKi)||i==owner.Cursor&&owner.Phase==PcFieldRecoveryPhase.Wait&&(t.Hp!=t.GoalHp||t.Ki!=t.GoalKi)||!PcFieldRecoveryRules.HpItem(owner.Item)&&t.Hp!=t.StartHp||!PcFieldRecoveryRules.KiItem(owner.Item)&&t.Ki!=t.StartKi)throw new InvalidDataException("Invalid saved field restoration.");
            if(owner.Item!=14&&(t.StartHp==0||p.Unavailable||(p.ToRecord(data).SlotFlags&0xC0)!=0xC0||!(data.ProjectCards.GetValueOrDefault(owner.Item)?.UseFlag!=null || (PcFieldRecoveryRules.HpItem(owner.Item)&&t.StartHp<p.MaxHp)||(PcFieldRecoveryRules.KiItem(owner.Item)&&t.StartKi<p.MaxKi))))throw new InvalidDataException("Ineligible single recovery target.");
        }
    }
}
