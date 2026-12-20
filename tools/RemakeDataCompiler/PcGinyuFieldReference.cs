using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
namespace DbzLotss.RemakeDataCompiler;
// Offline pure source routines;not linked to the game executable.
public static class PcGinyuFieldReference
{
    public sealed record ControlResult(int Hits,int Rank,int Damage,int Hp,int Status,int Gate,int Message,byte[] PlayerControls,byte[] EnemyControls);
    public static ControlResult Control(byte[] rom,BattleRecord actor,BattleRecord target,int action,byte latch,int targetSlot=0)
    {
        var m=new EffectVmMemory(new byte[0x20000]);
        void Record(int at,BattleRecord r){m.WriteByte(at,r.SlotFlags);m.WriteByte(at+1,r.CardId);m.WriteByte(at+2,r.Level);m.WriteWord(at+3,r.CurrentHp);m.WriteWord(at+5,r.CurrentKi);m.WriteWord(at+7,(int)r.BaseBattlePower);m.WriteByte(at+9,(int)(r.BaseBattlePower>>16));m.WriteWord(at+10,r.MaxHp);m.WriteByte(at+14,r.PriorityValue);m.WriteByte(at+18,r.ActionId);m.WriteByte(at+20,r.CardAttack);m.WriteByte(at+21,r.CardDefense);m.WriteByte(at+22,r.Mode);m.WriteByte(at+23,r.DefenseScale);m.WriteByte(at+25,r.StatusCounter);m.WriteByte(at+27,r.FavoriteCardStyle);m.WriteByte(at+29,r.ActionMetadata);m.WriteByte(at+30,r.ActionScale);}
        Record(0x1440,actor);Record(0x1400,target);m.WriteByte(0x14C2,1);m.WriteWord(0x14C3,targetSlot*32);m.WriteWord(0x14C5,64);m.WriteByte(0x14DF,1);m.WriteByte(0xEA3,77);m.WriteByte(0xB7,action+31);m.WriteByte(0x2F,latch);m.WriteByte(0x152D+targetSlot,target.OriginalStatusGate);
        for(var i=0;i<9;i++)m.WriteByte(0xB18+i*32,128);for(var i=0;i<5;i++)m.WriteByte(0xE18+i*32,0);
        new OriginalBattleSkillSetup(new OriginalEffectData(rom),m).CalculateImmediateResult();
        var hits=m.ReadByte(0x14CC);var rank=m.ReadByte(0x14CD);var damage=m.ReadLong(0x14CF);
        var message=new OriginalBattleResultApplication(new OriginalEffectData(rom),m).Apply();
        return new(hits,rank,damage,m.ReadWord(0x1403),m.ReadByte(0x1419),m.ReadByte(0x152D+targetSlot),message,Enumerable.Range(0,9).Select(i=>(byte)m.ReadByte(0xB18+i*32)).ToArray(),Enumerable.Range(0,5).Select(i=>(byte)m.ReadByte(0xE18+i*32)).ToArray());
    }
}
