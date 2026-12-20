using System.Text.Json;

namespace DbzLotss.RemakeRuntime;

public sealed record PcBattleItemResult(int Item,int Target,int HpChange,int KiChange,long PowerChange,int Levels);

public sealed partial class PcSession
{
    public bool CanOpenBattleItems => !RaditzDialogueActive && !SaiyanAmbushActive && !HandChangeActive && !BattleRecoveryActive && !EncounterIntroductionActive && !ItemActivationActive && !DendeRecoveryActive && !InBountyCourse && !CardUtilityActive && State.Phase==PcPhase.Battle && State.Dialogue is null && !InKingKaiTraining && !InGravityTraining && !InPiccoloTraining &&
        State.Battle is{ScouterScan:null} battle && battle.EventCursor==battle.Events.Count;
    public static bool SupportedBattleItem(int item)=>PcModCard.Custom(item)||item is >=0 and <=6 or 7 or 8 or 9 or 14 or 15 or 10 or 11 or 12 or 28 or 18 or 19 or 20 or 26 or 13 or 24 or 25 or 29 or 16 or 17;
    // Target indices belong to the side selected by the item, not always the party.
    public bool BattleItemTargetsEnemies(int slot)=>(uint)slot<State.Inventory.Count&&State.Inventory[slot].Id is 7 or 18 or 29;
    public IReadOnlyList<int> BattleItemSelectionTargets(int slot)
    {
        if (!CanOpenBattleItems || (uint)slot >= State.Inventory.Count) return [];
        if (ItemTargetsHand(slot)) return HandItemSelectionTargets(slot);
        if (State.Inventory[slot].Id is not (>=0 and <=6 or 8 or >=128 and <=191)) return BattleItemTargets(slot);
        return State.Party.Select((p,i)=>(p,i)).Where(v=>v.p.Hp>0&&!v.p.Unavailable&&
            v.p.BattlePresent&&v.p.Curve!=12).Select(v=>v.i).ToArray();
    }
    public IReadOnlyList<int> BattleItemTargets(int slot)
    {
        if(!CanOpenBattleItems||(uint)slot>=State.Inventory.Count)return [];
        var item=State.Inventory[slot].Id;if(!SupportedBattleItem(item))return [];
        if(item==9)return State.Party.Select((p,i)=>(p,i)).Where(v=>v.p.Hp>0&&!v.p.Unavailable&&
            (v.p.ToRecord(Data).SlotFlags&0xD0)==0xC0).Select(v=>v.i).ToArray();
        if(ItemTargetsHand(slot))return HandItemTargets(slot);
        if(BattleItemTargetsEnemies(slot))return State.Battle!.Enemies.Select((p,i)=>(p,i))
            .Where(v=>v.p.Hp>0&&!v.p.Unavailable&&v.p.BattlePresent)
            .OrderBy(v=>EnemyItemTargetRow(v.p.FormationSlot)).Select(v=>v.i).ToArray();
        return State.Party.Select((p,i)=>(p,i)).Where(v=>v.p.Hp>0&&!v.p.Unavailable&&v.p.BattlePresent&&v.p.Curve!=12&&
            (CuresStatus(item) || item switch{0 or 1 or 2=>v.p.Hp<v.p.MaxHp,3 or 4=>v.p.Ki<v.p.MaxKi,5 or 6=>v.p.PowerCard is null,8=>v.p.Hp<v.p.MaxHp||v.p.Ki<v.p.MaxKi,_=>Data.ProjectCards.TryGetValue(item,out var card)&&(CanSetCardFlag(item)||card.Restore(v.p.Hp,v.p.Ki,v.p.MaxHp,v.p.MaxKi)!=(v.p.Hp,v.p.Ki))})).Select(v=>v.i).ToArray();
    }
    // 01:AF1C rows5E0/560/660/4E0/6E0 put physical slots3,1,0,2,4
    // from top to bottom. Keep underlying enemy indices in confirmed effects.
    private static int EnemyItemTargetRow(int slot) => slot switch
    {
        0 => 0x5E0, 1 => 0x560, 2 => 0x660, 3 => 0x4E0, 4 => 0x6E0,
        _ => throw new InvalidDataException("Invalid enemy item-target formation slot.")
    };

    public PcBattleItemResult UseBattleItem(int slot,int target)
    {
        int item=(uint)slot<State.Inventory.Count ? State.Inventory[slot].Id : -1;
        var result=UseBattleItemCore(slot,target);
        if(State.Battle is {} battle && CurrentModStep?.Boss?.Phases.Any(p=>p.When?.Kind=="Item used" && p.When.Value==item)==true)
            battle.ItemTrigger=item;
        return result;
    }
    private PcBattleItemResult UseBattleItemCore(int slot,int target)
    {
        if(target==-1&&CanUseBattleScouter(slot))return UseBattleScouter(slot);
        if(target==-1&&CanOpenBattleItems&&CanUseCardUtility(slot))return UseBattleCardUtility(slot);
        if(target==-1&&CanUseShenron(slot))return UseBattleShenron(slot);
        if(target==-1&&CanOpenBattleItems&&CanUseOolong(slot))return UseBattleOolong(slot);
        if(CanUseLaunchAlternate(slot)&&(target==-1||BattleItemTargets(slot).Contains(target)))return UseLaunchAlternate(slot);
        if(target==-1&&CanUseVegetaSupport(slot))return SummonVegeta(slot);
        if(target==-1&&CanUseMoon(slot))return QueueMoon(slot);
        if(target==-1&&CanUseGohanSupport(slot))return QueueGohanSupport(slot);
        // Invalid targets/items never partly consume stock or alter resources.
        if(!BattleItemTargets(slot).Contains(target))throw new ArgumentException("Choose an available card and eligible target.");
        var candidate=new PcSession(Content,JsonSerializer.Deserialize<PcSave>(Save())!);
        var item=State.Inventory[slot].Id;
        var result=candidate.ApplyBattleItem(slot,target);
        candidate.ApplyCardFlag(item);
        State=candidate.State;return result;
    }
    private PcBattleItemResult ApplyBattleItem(int slot,int target)
    {
        var item=State.Inventory[slot].Id;
        if(SupportedHandItem(item))return ApplyHandItem(slot,target);
        if(item==29)return BeginPiccoloCard(slot,target);
        if(item==18)
        {
            State.Battle!.YajirobeTarget=State.Battle.Enemies[target].FormationSlot;
            State.Inventory.RemoveAt(slot);return new(item,target,0,0,0,0);
        }
        if(item==7)
        {
            // 01:DFE3..E00A: increment the low seven status bits, then set
            // the stop marker. This wraps at 7F; it does not saturate like a skill.
            var enemy=State.Battle!.Enemies[target];
            enemy.Status=unchecked((byte)(((enemy.Status&0x7F)+1)|0x80));
            State.Inventory.RemoveAt(slot);
            return new(item,target,0,0,0,0);
        }
        var p=State.Party[target];var before=(p.Hp,p.Ki,p.Bp,p.Level);
        switch(item)
        {
            case 0:PrepareCriticalRecovery(p);p.Hp=p.MaxHp;break;
            case 1:p.Hp=Math.Min(p.MaxHp,(p.Hp+50)&65535);break;
            case 2:p.Hp=Math.Min(p.MaxHp,(p.Hp+25)&65535);break;
            case 3:p.Ki=p.MaxKi;break;
            case 4:p.Ki=Math.Min(p.MaxKi,(p.Ki+10)&65535);break;
            case 5:case 6:
                p.PowerCard=(byte)item;
                var power=(p.Bp+(p.Bp>>(item==5?2:1)))&0xFFFFFF;
                p.Bp=Content.ModStory!=null && p.Bp>=7000000?Math.Min(999999999,p.Bp+(p.Bp>>(item==5?2:1))):(power>>16)>=0x98?9999999:power;break;
            case 8:PrepareCriticalRecovery(p);p.Hp=p.MaxHp;p.Ki=p.MaxKi;break;
            case 9:ApplyLaunch(p);break;
            default: (p.Hp,p.Ki)=Data.ProjectCards[item].Restore(p.Hp,p.Ki,p.MaxHp,p.MaxKi);break;
        }
        State.Inventory.RemoveAt(slot);
        return new(item,target,p.Hp-before.Hp,p.Ki-before.Ki,p.Bp-before.Bp,p.Level-before.Level);
    }
    private void PrepareCriticalRecovery(PcFighter p)
    {
        // 01:DC8D..DD29 and the1E completion: battle-only Saiyan recovery,
        // one next curve row,then threshold/level and full Ki on completion.
        var identity=p.RosterIdentity??p.Curve;
        if(p.Hp>=6||identity is not(0 or 1 or 7))return;
        var cap=Data.Combat.LevelCaps[identity.Value];
        if(p.Level>=cap){p.Ki=p.MaxKi;return;}
        if((p.ToRecord(Data).SlotFlags&0x22)!=0||identity==0&&p.Kaioken is{Active:true})return;
        var row=Data.Curves.Single(c=>c.Id==identity).Levels.Single(l=>l.Level==p.Level+1);
        p.Bp=Content.ModStory!=null?Math.Min(999999999,p.Bp+row.Bp):(p.Bp+row.Bp)&0xFFFFFF;
        if(p.BattlePowerBackup is{} backup)p.BattlePowerBackup=Content.ModStory!=null?Math.Min(999999999,backup+row.Bp):(backup+row.Bp)&0xFFFFFF;
        p.MaxHp=p.FormHp(row.Hp);p.MaxKi=(p.MaxKi+row.Ki)&65535;p.Ki=p.MaxKi;
        p.Experience=row.Experience;p.Level=row.Level;p.BattleRage=checked((byte)row.Rage);
    }
    private static void ValidatePowerCard(PcFighter p)
    {
        if(p.PowerCard is not(null or 5 or 6)||p.PowerCard is not null&&p.BattlePowerBackup is null)
            throw new InvalidDataException("Invalid retained BP card.");
    }
}
