using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
namespace DbzLotss.RemakeDataCompiler;
public static class PcGroupReference
{
    private static void Record(EffectVmMemory m,int at,BattleRecord p)
    {
        m.WriteByte(at,p.SlotFlags);m.WriteByte(at+1,p.CardId);m.WriteByte(at+2,p.Level);m.WriteWord(at+3,p.CurrentHp);m.WriteWord(at+5,p.CurrentKi);
        m.WriteWord(at+7,(int)p.BaseBattlePower);m.WriteByte(at+9,(int)(p.BaseBattlePower>>16));m.WriteWord(at+10,p.MaxHp);m.WriteByte(at+14,p.PriorityValue);
        m.WriteByte(at+18,p.ActionId);m.WriteByte(at+20,p.CardAttack);m.WriteByte(at+21,p.CardDefense);m.WriteByte(at+22,p.Mode);m.WriteByte(at+23,p.DefenseScale);
        m.WriteByte(at+24,p.Control);m.WriteByte(at+25,p.StatusCounter);m.WriteByte(at+27,p.FavoriteCardStyle);m.WriteByte(at+29,p.ActionMetadata);m.WriteByte(at+30,p.ActionScale);
    }
    public static (bool Group,int Count,int Control) Setup(byte[] rom,BattleRecord actor,IReadOnlyList<BattleRecord> targets,bool enemy)
    {
        var m=new EffectVmMemory(new byte[0x20000]);var data=new OriginalEffectData(rom);m.WriteByte(0x14C2,enemy?1:0);Record(m,enemy?0x1440:0x1400,actor);
        for(var i=0;i<targets.Count;i++)Record(m,(enemy?0xB00:0xE00)+i*32,targets[i]);
        var count=new OriginalBattleRoster(data,m).CountEligible(0,enemy?0xB00:0xE00);
        new OriginalBattleSelectionMessage(data,m,(_,_)=>{}).Prepare();
        return((m.ReadByte(0x14C7)&4)!=0,count,m.ReadByte(enemy?0x1458:0x1418));
    }
    public static (int Ki,int Control,int[] PerTargetKi) CompleteGroup(byte[] rom,BattleRecord actor,int count,bool enemy)
    {
        var m=new EffectVmMemory(new byte[0x20000]);var source=new OriginalEffectData(rom);var actorBase=enemy?0xE00:0xB00;var targetBase=enemy?0xB00:0xE00;
        Record(m,actorBase,actor);m.WriteByte(0x14C2,enemy?1:0);m.WriteByte(0x14C7,4);
        for(var i=0;i<count;i++)Record(m,targetBase+i*32,new(){SlotFlags=192,CardId=9,Control=128,CurrentHp=1000,MaxHp=1000,Level=20});
        var ki=new List<int>();
        for(var i=0;i<count;i++)
        {
            for(var n=0;n<32;n++){m.WriteByte((enemy?0x1440:0x1400)+n,m.ReadByte(actorBase+n));m.WriteByte((enemy?0x1400:0x1440)+n,m.ReadByte(targetBase+i*32+n));}
            m.WriteWord(0x14C3,enemy?i*32:0);m.WriteWord(0x14C5,enemy?0:i*32);
            var completion=new OriginalBattleCompletion(source,m);completion.ApplyResourcesAndCopyBack();completion.PreparePostCopyBackProgress();completion.ApplyProgressAndRefresh();ki.Add(m.ReadWord(actorBase+5));
        }
        return(m.ReadWord(actorBase+5),m.ReadByte(actorBase+24),ki.ToArray());
    }
    public static int Follow(byte[] rom,BattleRecord actor,BattleRecord target,int action,BattleResultState result,byte latch,byte staged,bool enemy,bool grouped,bool restored=false)
    {
        if(grouped||actor.CurrentHp==0||(actor.SlotFlags&64)==0||target.CurrentHp==0||(target.SlotFlags&64)==0)return 0;
        var m=new EffectVmMemory(new byte[0x20000]);Record(m,enemy?0x1440:0x1400,actor);Record(m,enemy?0x1400:0x1440,target);
        m.WriteByte(0x14C2,enemy?1:0);m.WriteByte(0xB7,action+31);m.WriteByte(0x14CC,result.HitCount);m.WriteByte(0x14CD,result.Rank);m.WriteByte(0x2F,latch);m.WriteByte(0x14E8,staged);
        m.WriteByte(0x1527,!restored&&(action is 23 or 24 or 50||action==63&&actor.CardId==33)?32:0);m.WriteByte(0x1528,!restored&&action is 19 or 50 or 55?128:0);
        return new OriginalBattleHitCalculation(new OriginalEffectData(rom),m).CalculateFollowUp();
    }
}
