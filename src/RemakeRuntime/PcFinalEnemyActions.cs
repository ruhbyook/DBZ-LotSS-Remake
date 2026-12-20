using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Actions;
using DbzLotss.RemakeCore.Random;
namespace DbzLotss.RemakeRuntime;

// 03:8CA1. Physical party order wins over later candidates. Random rejection
// advances the full original attack generator, not merely its low-byte latch.
public static class PcFinalEnemyActions
{
    public static ActionListEntry Resolve(PcGameData data,BattleRecord actor,IReadOnlyList<BattleRecord> players,OriginalRandomState random,ref byte once,int formation=0)
        => ResolveCore(data, actor, players, random, ref once, formation, null);

    public static ActionListEntry ResolveSelected(PcGameData data, BattleRecord actor,
        IReadOnlyList<BattleRecord> players, OriginalRandomState random, ref byte once,
        int formation, int listIndex)
        => ResolveCore(data, actor, players, random, ref once, formation, listIndex);

    private static ActionListEntry ResolveCore(PcGameData data, BattleRecord actor,
        IReadOnlyList<BattleRecord> players, OriginalRandomState random, ref byte once,
        int formation, int? listIndex)
    {
        if(actor.CardId!=56)throw new ArgumentException("Final Frieza actor required.");
        var selector=-1;
        if(actor.Mode==5)
        {
            foreach(var p in players)
            {
                if(p.SlotFlags<192)continue;
                if((p.SlotFlags&2)!=0){selector=50;break;}
                if(p.OriginalRosterIndex==0&&p.FavoriteCardStyle==6&&(once&128)==0){once=128;selector=44;break;}
            }
            if(selector<0)
            {
                for(var tries=0;tries<65536;tries++)
                {var index=random.AdvanceAttack()&7;if(index<5){selector=new[]{57,48,35,49,50}[index];break;}}
                if(selector<0)throw new InvalidDataException("Final Frieza random selection did not terminate.");
            }
        }
        var proposal=selector<0?-1:data.Actor(56).Skills.Single(s=>s.Selector==selector).Slot;
        return listIndex is{} selected
            ? PcEnemyActions.ResolveSelected(data,actor,random.AttackByte,ref once,formation,selected,proposalSlot:proposal)
            : PcEnemyActions.ResolveWithState(data,actor,random.AttackByte,ref once,formation,proposalSlot:proposal);
    }
}
