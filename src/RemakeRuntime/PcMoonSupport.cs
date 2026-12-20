using System.Text.Json;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Actions;
using DbzLotss.RemakeCore.Battle.Power;
using DbzLotss.RemakeCore.Random;

namespace DbzLotss.RemakeRuntime;

public static class PcMoonSupport
{
    // 05:84D0..855D: first ready base-class9, even when not assigned a card.
    public static int Find(IReadOnlyList<BattleRecord> players)
    {
        for(var i=0;i<players.Count;i++)
            if((players[i].SlotFlags&64)!=0&&CardBattlePower.GetOriginalCardClass(players[i].CardId)==9)return i;
        return -1;
    }
    public static void Transform(BattleRecord actor)
    {
        // 05:D3D6/B594 followed by effect5A/A61D. Reusing Moon on a
        // giant retains its identity but repeats the original24-bit x10.
        actor.CardId=actor.QueuedCardId=actor.CardId switch{9=>16,66=>77,_=>actor.CardId};
        actor.SlotFlags|=2;
        actor.BaseBattlePower=actor.EffectiveBattlePower=actor.BaseBattlePower*10&0xFFFFFF;
    }
}

public sealed partial class PcSession
{
    // 01:EB48..EB72 consumes a confirmed Moon and sets the pending bit.
    // Menu confirmation requires a ready Gohan. Round entry still puts one
    // queued Moon back into stock in case he became unavailable afterward.
    // Multiple confirmations share one pending bit.
    public bool CanUseMoon(int slot)=>CanOpenBattleItems&&(uint)slot<State.Inventory.Count&&State.Inventory[slot].Id==20&&
        PcMoonSupport.Find(State.Party.Select(p=>p.ToRecord(Data)).ToArray())>=0;
    private PcBattleItemResult QueueMoon(int slot)
    {
        var candidate=new PcSession(Content,JsonSerializer.Deserialize<PcSave>(Save())!);
        candidate.State.Inventory.RemoveAt(slot);candidate.State.Battle!.MoonPending=true;
        State=candidate.State;return new(20,-1,0,0,0,0);
    }
    private bool ResolveMoon(BattleRecord[] players,BattleRecord[] enemies,Dictionary<int,ActionListEntry> actions,HashSet<int> automatic,OriginalRandomState random)
    {
        var battle=State.Battle!;if(!battle.MoonPending)return false;
        battle.MoonPending=false;var index=PcMoonSupport.Find(players);if(index<0)return false;
        var slot=State.Inventory.FindIndex(i=>i.Id==20);
        if(slot<0)throw new InvalidDataException("Queued Moon is missing its round-entry stock.");
        var inventoryBefore=Content.NativeBattleGraphics is null?null:State.Inventory.ToArray();
        var retainedAction=actions.TryGetValue(index,out var previous)?previous.ActionId:State.Party[index].QueuedAction;
        var nativeMoon=CaptureNativeMoonBefore(players,enemies,index,retainedAction,random);
        State.Inventory.RemoveAt(slot);
        var actor=players[index];var from=actor.CardId;PcMoonSupport.Transform(actor);
        // Original9C57 reads the retained long-record action, not the
        // presentation's effect5A, and completes it again. Preserve that
        // source quirk, including a Ki debit after a status-skipped action.
        actor.ActionId=retainedAction;
        var appliedActor=nativeMoon is null?null:BattleRecordSnapshot.FromRecord(actor);
        var moonEvent=battle.Events.Count;
        ActionKiConsumption.Apply(actor,checked((ushort)Data.Actions.Single(a=>a.Id==actor.ActionId).KiCost));
        battle.AppendEvent(new(index,false,index,0,0,false,false,PcBattleEventKind.Transformation));RecordMoonVisual(from,index);
        var delta=TurnProgression.ResolveDelta(actor,true,0,battle.GohanState,0,random.AttackByte,Data.Combat.ProgressProfiles[actor.CardId&127],Data.Combat.ProgressDeltas);
        if(TurnProgression.Apply(actor,delta).NeedsCardRefresh)
        {
            var refreshed=RememberPartySelection(PcPlayerCardRefresh.Refresh(Data,actor,random));actions[index]=refreshed;automatic.Add(index);
            actor.ActionId=refreshed.ActionId;actor.ActionMetadata=refreshed.Metadata;actor.ActionScale=refreshed.Scale;
        }
        if(appliedActor is not null)
            RecordNativeMoonSupport(nativeMoon,inventoryBefore!,slot,appliedActor,moonEvent,players,enemies,random);
        return true;
    }
}
