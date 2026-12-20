using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Actions;
using DbzLotss.RemakeCore.Random;
namespace DbzLotss.RemakeRuntime;
public sealed class PcSpiritBombState
{
    public int Owner { get; set; }
    public byte Charge { get; set; }
}
public sealed class PcSpiritBombData
{
    public int[] SelectorIndices { get; set; }=[];
    public byte[] Metadata { get; set; }=[];
    public byte[] Scales { get; set; }=[];
}
public static class PcSpiritBombRules
{
    public static bool Apply(ref byte charge,int action)
    {
        if(action==54||(charge&64)!=0){charge=0;return true;}
        charge=unchecked((byte)(charge+1));return false;
    }
    //03:8D2D, including five physical stale/dead enemy BP records and byte Ki.
    public static int Proposal(PcGameData data,BattleRecord actor,IReadOnlyList<BattleRecord> enemies,byte latch,ref byte charge)
    {
        var action=53;
        if((charge&128)==0)
        {
            if(!enemies.Take(5).Any(e=>(e.BaseBattlePower&0xFFFFFF)>(actor.BaseBattlePower&0xFFFFFF)))return -1;
            charge=128;if(actor.CurrentKi>=data.Actions.Single(a=>a.Id==53).KiCost)return 53;
        }
        else
        {
            if((latch&1)==0||(charge&0x8F)>=0x85){charge|=64;if((latch&1)!=0)action=54;}
            var cost=(data.Actions.Single(a=>a.Id==action).KiCost+10)&255;if((actor.CurrentKi&255)>=cost)return action;
        }
        charge=0;return -1;
    }
    public static ActionListEntry Refresh(PcGameData data,BattleRecord actor,IReadOnlyList<BattleRecord> enemies,OriginalRandomState random,ref byte charge,ref byte rescan,bool automatic)
    {
        var card=random.GenerateBattlerCard(data.Actor(58).CardPolicy,data.CardProfiles,data.CardStyles);actor.CardAttack=card.Attack;actor.CardDefense=card.Defense;actor.Mode=card.Mode;
        actor.Control=(byte)((actor.Control&0xF0)|(card.Mode==7||card.Mode==actor.FavoriteCardStyle?8:0)|7);actor.SlotFlags&=0xEF;
        return Materialize(data,actor,enemies,random.AttackByte,ref charge,ref rescan,automatic);
    }
    public static ActionListEntry Materialize(PcGameData data,BattleRecord actor,IReadOnlyList<BattleRecord> enemies,byte latch,ref byte charge,ref byte rescan,bool automatic)
    {
        var selectors=data.Actor(58).Skills.Select(s=>s.Selector).ToArray();var slot=0;
        if(actor.Mode==5&&OriginalActionCursor.HasAffordableSkill(selectors,data.Combat.RawSelectorCosts,actor.CurrentKi))
        {var profile=data.Combat.SelectorProfiles[58];var chosen=OriginalActionCursor.Select(profile,data.Combat.SelectorSchedules[profile],actor.ActionCursor,selectors,data.Combat.RawSelectorCosts,actor.CurrentKi);actor.ActionCursor=chosen.NextCursor;slot=chosen.ListIndex;}
        var initial=data.ResolveAction(58,slot,actor.CardAttack,charge);var index=slot+ActionVariantExpander.Expand(selectors[slot],actor.CardAttack,charge).SideDataIndexDelta;var action=(int)initial.ActionId;
        if(initial.SelectorKey is >=0x38 and <=0x3E)rescan=(byte)(initial.SelectorKey|128);
        if(actor.Mode==5&&automatic)
        {
            var proposed=Proposal(data,actor,enemies,latch,ref charge);rescan=(byte)(rescan>=128?rescan&127:proposed<0?255:proposed);
            if(proposed>=0){action=proposed;index=data.SpiritBomb.SelectorIndices[rescan];if(index<0)throw new InvalidDataException("Unresolved original Spirit Bomb rescan key.");}
        }
        return new(initial.SelectorKey,checked((byte)action),data.Actions.Single(a=>a.Id==action).KiCost,data.SpiritBomb.Metadata[index],data.SpiritBomb.Scales[index]);
    }
}
public sealed partial class PcSession
{
    public const int KeepSpiritBomb=-2,ThrowSpiritBomb=-3;
    public static bool IsSpiritContinuation(int skill)=>skill is KeepSpiritBomb or ThrowSpiritBomb;
    public bool IsChargingSpiritBomb(int player)=>State.Battle?.SpiritBomb is{Charge:>=128} s&&s.Owner==player;
    private ActionListEntry SpiritAction(int player,int skill)
    {
        var state=State.Battle!.SpiritBomb!;var p=State.Party[player];
        return Data.ResolveAction(p.Id,6,p.Attack,state.Charge);
    }
    private ActionListEntry RefreshSpiritBomb(BattleRecord actor,BattleRecord[] enemies,OriginalRandomState random,int player)
    {
        var b=State.Battle!;var charge=b.SpiritBomb?.Charge??0;var body=PartyBodyOwner;var rescan=body?.RescanKey??b.SpiritRescanKey;var result=PcSpiritBombRules.Refresh(Data,actor,enemies,random,ref charge,ref rescan,automatic:false);b.SpiritRescanKey=rescan;if(body is not null)body.RescanKey=rescan;
        if(charge!=0)b.SpiritBomb=new(){Owner=player,Charge=charge};return result;
    }
    private bool ApplySpiritBomb(int index,BattleRecord actor,ActionListEntry action)
    {
        var b=State.Battle!;var charge=b.SpiritBomb?.Charge??0;var released=PcSpiritBombRules.Apply(ref charge,action.ActionId);
        b.SpiritBomb=charge==0?null:new(){Owner=index,Charge=charge};
        return released;
    }
    private static void ValidateSpiritBomb(PcSave s,PcBattleState b)
    {
        if(b.SpiritBomb is not{} c)return;
        if((uint)c.Owner>=s.Party.Count||s.Party[c.Owner].Hp==0||s.Party[c.Owner].Id!=58||(s.Party[c.Owner].RosterIdentity??s.Party[c.Owner].Curve)!=0||c.Charge==0||(c.Charge&0x30)!=0||(c.Charge&15)>5)throw new InvalidDataException("Invalid saved Spirit Bomb owner/charge.");
    }
}
