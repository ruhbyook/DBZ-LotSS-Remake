using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
namespace DbzLotss.RemakeDataCompiler;
public static class PcEscapeReference
{
    public static bool Attempt(byte[] rom,BattleRecord enemy,IReadOnlyList<BattleRecord> allies,IReadOnlyList<BattleRecord> foes,int round,byte latch,byte alias)
    {
        var data=new OriginalEffectData(rom);var m=new EffectVmMemory(new byte[0x20000]);
        m.WriteByte(0xC40,round);m.WriteByte(0x2F,latch);m.WriteByte(0x1909,alias);m.WriteWord(0xE03,enemy.CurrentHp);m.WriteWord(0xE05,enemy.CurrentKi);m.WriteWord(0xE0A,enemy.MaxHp);m.WriteWord(0xE07,(int)enemy.BaseBattlePower);m.WriteByte(0xE09,(int)(enemy.BaseBattlePower>>16));
        for(var i=0;i<allies.Count;i++){var at=0xB00+i*32;m.WriteByte(at,allies[i].SlotFlags);m.WriteByte(at+1,allies[i].CardId);m.WriteWord(at+7,(int)allies[i].BaseBattlePower);}
        var packed=data.ReadByte(0x0D83D9+enemy.CardId);var selector=((latch&64)!=0?packed>>4:packed)&15;
        switch(selector)
        {
            case 0:case 8:return false;
            case 1:return m.ReadByte(0xC40)>=3;
            case 2:case 3:
                var registers=new OriginalDivisionRegisters(0,65535);registers.CompleteMultiplication((byte)(selector==2?4:10));registers.CompleteMultiplication((byte)(m.ReadWord(0xE0A)>>8));
                return m.ReadWord(0xE03)<registers.Quotient&&(m.ReadByte(0x2F)&3)==0;
            case 4:return m.ReadWord(0xE05)==0;
            case 5:case 6:
                for(var at=0xB00;at<0xC20;at+=32)
                {
                    if((m.ReadByte(at)&64)==0||selector!=6&&(data.ReadByte(0x0D8200+m.ReadByte(at+1))&127)!=15)continue;
                    var low=m.ReadWord(at+7)-m.ReadWord(0xE07);
                    if(m.ReadByte(0x1909)-m.ReadByte(0xE09)-(low<0?1:0)<0)return false;
                    return (m.ReadByte(0x2F)&(selector==6?3:1))==0;
                }
                return false;
            case 7:return foes.Count(f=>f.CurrentHp>0)!=foes.Count(f=>(f.SlotFlags&64)!=0)&&(m.ReadByte(0x2F)&1)==0;
            default:throw new InvalidDataException("Unknown source escape selector.");
        }
    }
}
