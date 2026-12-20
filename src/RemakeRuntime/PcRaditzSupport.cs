using System.Text.Json;
using DbzLotss.RemakeCore.Battle;

namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSession
{
    // 01:EC9D sets C35bit20. 01:9764 offers the special Goku menu,
    // so a confirmed card unlocks the grab even before the helper is shown.
    public bool CanUseGohanSupport(int slot)=>CanOpenBattleItems&&State.Battle!.Encounter==5&&
        (uint)slot<State.Inventory.Count&&State.Inventory[slot].Id==26;
    private PcBattleItemResult QueueGohanSupport(int slot)
    {
        var candidate=new PcSession(Content,JsonSerializer.Deserialize<PcSave>(Save())!);
        candidate.State.Inventory.RemoveAt(slot);candidate.State.Battle!.GohanSupportFlags|=32;candidate.State.EncounterAvoidance=128;
        State=candidate.State;return new(26,-1,0,0,0,0);
    }
    private bool ResolveGohanSupport(BattleRecord[] players, BattleRecord[] enemies,
        DbzLotss.RemakeCore.Random.OriginalRandomState random)
    {
        var battle=State.Battle!;
        if((battle.GohanSupportFlags&48)!=32)return false;
        // 05:84E5 assigns C35=30, clearing Moon's pending bit. Its
        // round-entry stock remains in the bag. Phase18/9281 returns
        // directly to selection: no HP damage, Ki debit, progression,
        // counter/follow-up, random draw or copyback of the fake helper.
        battle.GohanSupportFlags=48;battle.MoonPending=false;
        battle.AppendEvent(new(-1,false,0,61,0,false,false,PcBattleEventKind.GohanSupport));
        RecordGohanSupportVisual();
        // Transient source1D:9502, used only by the private graphics owner.
        var helper = new BattleRecord
        {
            SlotFlags=192,CardId=9,QueuedCardId=9,Level=1,CurrentHp=1,CurrentKi=1,
            BaseBattlePower=1,MaxHp=1,MaxKi=1,PriorityValue=1,ActionId=61,
            CardAttack=1,CardDefense=1,Mode=1,Control=128
        };
        CaptureNativeHelper(players,enemies,0,helper,new(0,0,0),0,0,
            attackSeed:random.Attack,defenseSeed:random.Defense);
        return true;
    }
    private static void ValidateGohanSupport(PcBattleState battle)
    {
        if(battle.GohanSupportFlags is not(0 or 32 or 48)||battle.GohanSupportFlags!=0&&battle.Encounter!=5)
            throw new InvalidDataException("Invalid retained Gohan support request.");
        var events=battle.Events.Where(e=>e.Kind==PcBattleEventKind.GohanSupport).ToArray();
        if(events.Length>1||events.Any(e=>battle.Encounter!=5||e.Actor!=-1||e.EnemyActor||e.Target!=0||e.Action!=61||e.Damage!=0||e.Missed||e.Ko))
            throw new InvalidDataException("Invalid Gohan support presentation.");
    }
}
