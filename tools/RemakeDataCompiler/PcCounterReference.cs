using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
namespace DbzLotss.RemakeDataCompiler;
public static class PcCounterReference
{
    private static void Record(EffectVmMemory m,int at,BattleRecord p)
    {
        m.WriteByte(at,p.SlotFlags);m.WriteByte(at+1,p.CardId);m.WriteByte(at+2,p.Level);m.WriteWord(at+3,p.CurrentHp);m.WriteWord(at+5,p.CurrentKi);
        m.WriteWord(at+7,(int)p.BaseBattlePower);m.WriteByte(at+9,(int)(p.BaseBattlePower>>16));m.WriteWord(at+10,p.MaxHp);m.WriteByte(at+14,p.PriorityValue);
        m.WriteByte(at+18,p.ActionId);m.WriteByte(at+20,p.CardAttack);m.WriteByte(at+21,p.CardDefense);m.WriteByte(at+22,p.Mode);m.WriteByte(at+23,p.DefenseScale);
        m.WriteByte(at+24,p.Control);m.WriteByte(at+25,p.StatusCounter);m.WriteByte(at+27,p.FavoriteCardStyle);m.WriteByte(at+29,p.ActionMetadata);m.WriteByte(at+30,p.ActionScale);
    }
    public static byte PhysicalEffect(byte[] rom,BattleRecord actor,BattleRecord defender,bool enemy)
    {
        var m=new EffectVmMemory(new byte[0x20000]);Record(m,enemy?0x1440:0x1400,actor);Record(m,enemy?0x1400:0x1440,defender);m.WriteByte(0x14C2,enemy?1:0);
        new PcCounterEffectProjection(new OriginalEffectData(rom),m).SelectEffect();return(byte)m.ReadByte(0xB7);
    }
    public static bool Gate(byte[] rom,BattleRecord actor,BattleRecord defender,BattleResultState result,byte effect,byte latch,byte mode,byte flow,byte staged)
    {
        if(actor.CurrentHp==0||(actor.SlotFlags&64)==0||defender.CurrentHp==0||(defender.SlotFlags&64)==0)return false;
        var m=new EffectVmMemory(new byte[0x20000]);Record(m,(mode&1)==0?0x1400:0x1440,actor);Record(m,(mode&1)==0?0x1440:0x1400,defender);
        m.WriteByte(0x14C2,mode);m.WriteByte(0x14C7,flow);m.WriteByte(0x14CC,result.HitCount);m.WriteByte(0x14CD,result.Rank);m.WriteByte(0xB7,effect);m.WriteByte(0x2F,latch);m.WriteByte(0x14E8,staged);
        return new OriginalBattleHitCalculation(new OriginalEffectData(rom),m).TryCounterattack();
    }
    public static BattleResultState Damage(byte[] rom,BattleRecord actor,BattleRecord target,byte modifier,byte gohanState,bool enemy,int encounter,byte staged,int repeat)
    {
        var m=new EffectVmMemory(new byte[0x20000]);Record(m,enemy?0x1440:0x1400,actor);Record(m,enemy?0x1400:0x1440,target);
        m.WriteByte(0x14C2,(enemy?1:0)|2);m.WriteByte(0x14D3,modifier);m.WriteByte(0x14DF,repeat);m.WriteByte(0x14EA,gohanState);m.WriteByte(0xEA3,encounter);m.WriteByte(0x14E8,staged);m.WriteByte(0x14CC,1);
        new OriginalBattleDamageCalculation(new OriginalEffectData(rom),m).Calculate();
        return new(1,Math.Max(1,m.ReadByte(0x14CD)),m.ReadLong(0x14CF));
    }
}
