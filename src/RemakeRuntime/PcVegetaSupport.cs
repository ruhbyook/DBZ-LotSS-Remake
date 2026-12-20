using System.Text.Json;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Actions;
using DbzLotss.RemakeCore.Random;

namespace DbzLotss.RemakeRuntime;

public static class PcVegetaSupport
{
    // 03:8242 queues a compact field card,not an assigned hand card.
    public static ActionListEntry Begin(PcGameData data,BattleRecord actor,OriginalRandomState random,byte styleSeed)
    {
        var card=random.GenerateCompactCard(data.HandProfile,styleSeed);
        actor.CardAttack=card.Attack;actor.CardDefense=card.Defense;actor.Mode=card.Mode;actor.Control=0x80;
        return data.ResolveAction(74,0,actor.CardAttack);
    }
    // Subsequent05:A056 refreshes use the actor policy and ordinary player
    // cursor; the enemy resolver is not called with the manual-player gate clear.
    public static ActionListEntry Refresh(PcGameData data,BattleRecord actor,OriginalRandomState random)
    {
        var card=random.GenerateBattlerCard(data.Actor(74).CardPolicy,data.CardProfiles,data.CardStyles);
        actor.CardAttack=card.Attack;actor.CardDefense=card.Defense;actor.Mode=card.Mode;
        actor.Control=(byte)((actor.Control&0xF0)|7|(actor.Mode==7||actor.Mode==actor.FavoriteCardStyle?8:0));
        actor.SlotFlags&=0xEF;
        var slot=0;var selectors=data.Actor(74).Skills.Select(s=>s.Selector).ToArray();
        if(actor.Mode==5&&OriginalActionCursor.HasAffordableSkill(selectors,data.Combat.RawSelectorCosts,actor.CurrentKi))
        {
            var profile=data.Combat.SelectorProfiles[74];
            var choice=OriginalActionCursor.Select(profile,data.Combat.SelectorSchedules[profile],actor.ActionCursor,selectors,data.Combat.RawSelectorCosts,actor.CurrentKi);
            slot=choice.ListIndex;actor.ActionCursor=choice.NextCursor;
        }
        var action=data.ResolveAction(74,slot,actor.CardAttack);
        if(action.ActionId is 0x12 or 0x1C or 0x23 or 0x27)actor.Control|=8;
        return action;
    }
}

public sealed partial class PcSession
{
    public bool CanUseVegetaSupport(int slot)=>CanOpenBattleItems&&(uint)slot<State.Inventory.Count&&State.Inventory[slot].Id==19&&!State.Battle!.VegetaSupportUsed;
    private PcBattleItemResult SummonVegeta(int slot)
    {
        if(!CanUseVegetaSupport(slot))throw new ArgumentException("Vegeta support is unavailable.");
        var copy=new PcSession(Content,JsonSerializer.Deserialize<PcSave>(Save())!);var battle=copy.State.Battle!;
        var index=Math.Min(8,copy.State.Party.Count);
        // Source scans occupied bit80 through the first eight slots,then uses9.
        battle.SupportDisplacedChild=index==8&&copy.State.Party.Count==9&&copy.State.Party[8].Curve==12&&State.Map==9&&QuestFlag(3);
        if(index==8&&copy.State.Party.Count==9&&(copy.State.Party[8].RosterIdentity??copy.State.Party[8].Curve)==0&&
            battle.Encounter==86&&copy.State.Story?.FinalFrieza is{Phase:PcFinalFriezaPhase.Battle,Transformed:true} final)
            final.SupportDisplacedGoku=true;
        var helper=new PcFighter{Id=74,Curve=7,RosterIdentity=7,Level=17,Hp=250,MaxHp=250,Ki=58,MaxKi=58,Bp=24000,
            BattlePowerBackup=24000,BattleDefense=30,BattleFavorite=3};
        if(index<copy.State.Party.Count)copy.State.Party[index]=helper;else copy.State.Party.Add(helper);
        battle.VegetaSupportUsed=true;battle.Round++;battle.PhysicalVisuals=null;battle.SkillVisuals=null;battle.NativeSkills=null;battle.NativeActionCompletions=null;battle.SuperSaiyanVisuals=null;battle.Hud=null;battle.Events=[new(index,false,index,0,0,false,false,PcBattleEventKind.SupportArrival)];battle.EventCursor=0;
        copy.State.Inventory.RemoveAt(slot);State=copy.State;return new(19,index,0,0,0,0);
    }
    private void RemoveVegetaSupport(PcBattleState battle)
    {
        // 06:E8D2 removes current actor74. Solo81 additionally discards its
        // live physical roster at03:FD64 before restoring the waiting party.
        var soloRestore=battle.Encounter==81&&State.Story?.GinyuSolo is not null;
        State.Party.RemoveAll(p=>p.Id==74||soloRestore&&p.BodyChangeOrigin==74);
        if(battle.SupportDisplacedChild)State.Party.Add(new(){Id=84,Curve=12,RosterIdentity=12,Level=0,Hp=51,MaxHp=51,Ki=6,MaxKi=6,Bp=0});
    }
    private static void ValidateVegetaSupport(PcSave state)
    {
        var battle=state.Battle??state.Story?.Frieza?.Combat?.SuspendedBattle;var solo=battle?.Encounter==81&&state.Story?.GinyuSolo is not null;var helpers=state.Party.Where(p=>p.Id==74||solo&&p.BodyChangeOrigin==74).ToArray();
        if(battle is null){if(helpers.Length!=0)throw new InvalidDataException("Temporary Vegeta outside battle.");return;}
        if(helpers.Length!=(battle.VegetaSupportUsed?1:0)||helpers.Any(p=>p.Curve!=7||p.RosterIdentity!=7||p.Level<17)||
            battle.SupportDisplacedChild&&(!battle.VegetaSupportUsed||state.Map!=9||state.Party.Count!=9||state.Party.Any(p=>p.Curve==12)||!state.StoryFlags.Contains("quest:3")))
            throw new InvalidDataException("Invalid retained Vegeta support.");
    }
}
