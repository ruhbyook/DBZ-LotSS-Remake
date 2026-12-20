using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
namespace DbzLotss.RemakeDataCompiler;
public static class PcSupportReference
{
    public sealed record Card(int Attack,int Defense,int Mode,int Control,int Action,int Metadata,int Scale,int Cursor,int AttackRandom,int DefenseRandom);
    public static Card Draw(byte[] rom,ushort attackRandom,ushort defenseRandom,byte styleSeed,int ki=58,int cursor=0,bool refresh=false)
    {
        var m=new EffectVmMemory(new byte[0x20000]);var source=new OriginalEffectData(rom);
        m.WriteWord(0x2F,attackRandom);m.WriteWord(0x31,defenseRandom);m.WriteByte(0x51,styleSeed);
        m.WriteByte(0xB00,192);m.WriteByte(0xB01,74);m.WriteWord(0xB05,ki);m.WriteByte(0xB13,cursor);m.WriteByte(0xB18,0xC0);m.WriteByte(0xB1B,3);
        if(refresh)new OriginalBattleCardRefresh(source,m).Refresh(0,0);
        else
        {
            new OriginalFieldCardDraw(source,m).Draw();m.WriteWord(0xB14,m.ReadWord(0x10));m.WriteByte(0xB16,m.ReadByte(0x12));m.WriteByte(0xB18,128);
            new OriginalBattleCardRefresh(source,m).Materialize(0,0);
        }
        return new(m.ReadByte(0xB14),m.ReadByte(0xB15),m.ReadByte(0xB16),m.ReadByte(0xB18),m.ReadByte(0xB12),m.ReadByte(0xB1D),m.ReadByte(0xB1E),m.ReadByte(0xB13),m.ReadWord(0x2F),m.ReadWord(0x31));
    }
}
