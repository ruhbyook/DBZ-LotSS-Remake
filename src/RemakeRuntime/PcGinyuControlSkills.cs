using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Damage;
namespace DbzLotss.RemakeRuntime;
// Source05:A291/A435 translated to ordinary battle records.
public static class PcGinyuControlSkills
{
    public static BattleResultState Prepare(int action,BattleResultState result)=>action==33&&(result.HitCount==0||result.Rank<2)?new(1,1,result.Damage24):result;
    public static void Apply(int action,byte latch,BattleRecord target,IEnumerable<BattleRecord> all)
    {
        if(action==34)StatusCounterMechanics.Apply(target,4,(byte)((latch&3)==0?2:1));
        else if(action==33)foreach(var record in all)record.Control|=0x70;
        else throw new ArgumentOutOfRangeException(nameof(action));
    }
}
