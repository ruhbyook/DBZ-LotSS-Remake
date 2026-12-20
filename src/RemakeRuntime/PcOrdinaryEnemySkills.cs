using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Damage;

namespace DbzLotss.RemakeRuntime;

public static class PcOrdinaryEnemySkills
{
    public readonly record struct KiDrainResult(BattleResultState Result,int Amount,bool Handled);
    // 05:A7E8/A99A uses the previous calculation's defense-card product.
    // The later max-Ki write is too late for this transfer. Resolve that game
    // arithmetic directly; no emulated hardware or shared register owner.
    public static KiDrainResult DrainKi(BattleRecord target,BattleResultState result,byte latch,int repeat)
    {
        if(result.HitCount==0||result.Rank<2)return new(result,0,false);
        ReadOnlySpan<byte> divisors=[10,11,12,13,14,16,18,20,3,4,5,6,7,8,9,10];
        var defenseCard=(DamageFormula.GetAdjustedDefenseCardValue(target.CardDefense,repeat)+4)&255;
        var product=defenseCard*(target.DefenseScale&255);
        var amount=Math.Min(target.CurrentKi,product/divisors[(latch&7)|(result.Rank==2?0:8)]);
        target.CurrentKi-=amount;
        // Original tests the low transfer byte, including multiples of256.
        return new((amount&255)==0?new(result.HitCount,1,result.Damage24):result,amount,true);
    }
}
