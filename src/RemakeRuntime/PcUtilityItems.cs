using System.Text.Json;
namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSession
{
    public bool CanUseOolong(int slot)=>(CanOpenFieldItems||CanOpenBattleItems)&&(uint)slot<State.Inventory.Count&&State.Inventory[slot].Id==13;
    public bool CanUseFieldUtility(int slot)=>CanOpenFieldItems&&(uint)slot<State.Inventory.Count&&(State.Inventory[slot].Id is 13 or 15 or 16 or 17 or 21 or 25||CanUseRadar(slot)||CanUseEscape(slot));
    public int UseFieldUtility(int slot)
    {
        if(!CanUseFieldUtility(slot))throw new ArgumentException("Choose an available field card.");
        var candidate=new PcSession(Content,JsonSerializer.Deserialize<PcSave>(Save())!);var item=candidate.State.Inventory[slot].Id;
        if(item==23)candidate.BeginRadar(slot);
        else if(item is 21 or 25)candidate.BeginCardUtility(slot);
        else if(item==22)candidate.BeginFieldEscape(slot);
        else if(item==13)candidate.ApplyOolong(slot);
        else if(item==15){candidate.ApplyPorungaHand();candidate.State.Inventory.RemoveAt(slot);}
        else
        {
            // 01:AB76 sets80;field branchE67A increments before the
            // shared teardown consumes the selected inventory pair.
            candidate.State.Scouter=new(){Item=item,Counter=129};candidate.State.Inventory.RemoveAt(slot);
        }
        State=candidate.State;return item;
    }
    private PcBattleItemResult UseBattleOolong(int slot)
    {
        var candidate=new PcSession(Content,JsonSerializer.Deserialize<PcSave>(Save())!);candidate.ApplyOolong(slot);State=candidate.State;
        return new(13,-1,0,0,0,0);
    }
    private void ApplyOolong(int slot)
    {
        // 01:E19A -> C236: replace all five values in physical order.
        // Every draw reads the current resettable frame counter.
        var random=Random();State.Hand.Clear();
        for(var i=0;i<5;i++){var c=random.GenerateCompactCard(Data.HandProfile,CardStyleSeed);State.Hand.Add(new(c.Attack,c.Defense,c.Mode));}
        Keep(random);State.Inventory.RemoveAt(slot);
    }
}
