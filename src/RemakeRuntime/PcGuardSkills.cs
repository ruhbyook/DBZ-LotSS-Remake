using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeCore.Random;
namespace DbzLotss.RemakeRuntime;

public static class PcGuardSkills
{
    public static int BoostDefense(IReadOnlyList<BattleRecord> enemies,OriginalRandomState random,IReadOnlyList<int> formation)
    {
        if(!enemies.Any(e=>(e.SlotFlags&64)!=0))throw new InvalidOperationException("No ready defense recipient.");
        for(var tries=0;tries<65536;tries++)
        {
            var slot=random.AdvanceAttack()&7;var index=Enumerable.Range(0,enemies.Count).FirstOrDefault(i=>formation[i]==slot,-1);
            if(slot>=5||index<0||(enemies[index].SlotFlags&64)==0)continue;
            enemies[index].Defense=enemies[index].DefenseScale=Math.Min(255,enemies[index].Defense+20);return index;
        }
        throw new InvalidDataException("Defense recipient selection did not terminate.");
    }
    public static void BoostPower(BattleRecord actor)=>actor.BaseBattlePower=Math.Min(0xFFFFFF,actor.BaseBattlePower+(actor.BaseBattlePower>>(actor.CardId==47?2:1)));
    public static int DrainHp(BattleRecord actor,BattleRecord target,BattleResultState result)
    {
        if(result.HitCount==0||result.Rank<2)return 0;var amount=target.CurrentHp>>2;target.CurrentHp-=amount;actor.CurrentHp=(actor.CurrentHp+amount)&65535;return amount;
    }
}
public sealed partial class PcSession
{
    private DbzLotss.RemakeCore.Battle.Actions.ActionListEntry ResolveStatefulEnemy(BattleRecord actor,BattleRecord[] players,OriginalRandomState random,int formation)
    {
        if(actor.CardId==75){var flags=State.Battle!.EnemyAdaptiveFlags;var action=PcOptionalVegetaActions.Resolve(Data,actor,players,random.AttackByte,ref flags,formation);State.Battle.EnemyAdaptiveFlags=flags;return action;}
        var once=State.Battle!.EnemyOnceFlags;var result=actor.CardId==56?PcFinalEnemyActions.Resolve(Data,actor,players,random,ref once,formation):PcEnemyActions.ResolveWithState(Data,actor,random.AttackByte,ref once,formation,players.Any(p=>p.SlotFlags>=192&&(p.SlotFlags&2)!=0));State.Battle.EnemyOnceFlags=once;return result;
    }
}
