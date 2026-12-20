using System.Text.Json;

namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSession
{
    public static bool SupportedHandItem(int item)=>item is 10 or 11 or 12 or 28;
    public bool ItemTargetsHand(int slot)=>(uint)slot<State.Inventory.Count&&SupportedHandItem(State.Inventory[slot].Id);
    // Selection includes maxed cards: the original defaults to the first card
    // and rejects a redundant upgrade only after that card is confirmed.
    public IReadOnlyList<int> HandItemSelectionTargets(int slot)
    {
        if (!(CanOpenFieldItems || CanOpenBattleItems) || !ItemTargetsHand(slot) ||
            State.Inventory[slot].Id == 28 && !CanOpenBattleItems) return [];
        return Enumerable.Range(0, State.Hand.Count).ToArray();
    }
    public IReadOnlyList<int> HandItemTargets(int slot)
    {
        if(!(CanOpenFieldItems||CanOpenBattleItems)||!ItemTargetsHand(slot))return [];
        var item=State.Inventory[slot].Id;
        // 01:C584: 0A..0C are field/battle cards;1C is battle-only.
        if(item==28&&!CanOpenBattleItems)return [];
        return State.Hand.Select((c,i)=>(c,i)).Where(v=>item switch
        {
            10=>v.c.Attack!=8,11=>v.c.Defense!=8,12=>v.c.Style!=5,
            28=>v.c.Attack!=8||v.c.Defense!=8||v.c.Style!=7,_=>false
        }).Select(v=>v.i).ToArray();
    }
    public int UseHandItem(int slot,int target)
    {
        if(!HandItemTargets(slot).Contains(target))throw new ArgumentException("Choose an available item and eligible hand card.");
        var candidate=new PcSession(Content,JsonSerializer.Deserialize<PcSave>(Save())!);
        var result=candidate.ApplyHandItem(slot,target);State=candidate.State;return result.Item;
    }
    private PcBattleItemResult ApplyHandItem(int slot,int target)
    {
        var item=State.Inventory[slot].Id;var card=State.Hand[target];
        // Original E0DA/E105/E130/ECF9 writes only this compact card.
        State.Hand[target]=item switch
        {
            10=>card with{Attack=8},11=>card with{Defense=8},12=>card with{Style=5},
            28=>new(8,8,7),_=>throw new ArgumentException("Unsupported hand item.")
        };
        State.Inventory.RemoveAt(slot);return new(item,target,0,0,0,0);
    }
}
