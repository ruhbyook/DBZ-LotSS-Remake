using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Actions;
namespace DbzLotss.RemakeRuntime;
public static class PcOptionalVegetaActions
{
    // 03:8DE3 reads player-side Ki/HP at the enemy's physical offset. These
    // consumed proposal bits are separate from Frieza's10C1 once flags.
    public static ActionListEntry Resolve(PcGameData data,BattleRecord actor,IReadOnlyList<BattleRecord> players,byte latch,ref byte flags,int formation=0)
        =>ResolveCore(data,actor,players,latch,ref flags,formation,null);
    public static ActionListEntry ResolveSelected(PcGameData data,BattleRecord actor,IReadOnlyList<BattleRecord> players,byte latch,ref byte flags,int formation,int listIndex)
        =>ResolveCore(data,actor,players,latch,ref flags,formation,listIndex);
    private static ActionListEntry ResolveCore(PcGameData data,BattleRecord actor,IReadOnlyList<BattleRecord> players,byte latch,ref byte flags,int formation,int? listIndex)
    {
        if(actor.CardId!=75)throw new ArgumentException("Optional Vegeta actor required.");
        var p=formation<players.Count?players[formation]:new BattleRecord();var proposal=-1;
        if(actor.Mode==5)
        {
            var proposed=false;
            if((flags&128)==0){flags|=128;if((p.MaxKi>>3)>=actor.CurrentKi)proposed=true;}
            if(!proposed&&(flags&64)==0){flags|=64;if((p.MaxKi>>1)>=actor.CurrentKi)proposed=true;}
            if(!proposed&&(flags&32)==0){flags|=32;if(((p.MaxHp&255)>>3)>=(p.CurrentHp&255))proposed=true;}
            if(!proposed&&(flags&16)==0){flags|=16;if(((p.MaxHp&255)>>1)>=(p.CurrentHp&255))proposed=true;}
            if(proposed)proposal=data.Actor(75).Skills.Single(s=>s.Selector==29).Slot;
        }
        byte once=0;return listIndex is{} slot?PcEnemyActions.ResolveSelected(data,actor,latch,ref once,formation,slot,proposalSlot:proposal):PcEnemyActions.ResolveWithState(data,actor,latch,ref once,formation,proposalSlot:proposal);
    }
}
