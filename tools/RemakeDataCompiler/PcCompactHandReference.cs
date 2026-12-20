using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
namespace DbzLotss.RemakeDataCompiler;

// Development-only original table/routine projection. No original CPU execution.
public static class PcCompactHandReference
{
    public sealed record Card(byte Attack,byte Defense,byte Style);
    public sealed record Hand(Card[] Cards,ushort AttackRandom,ushort DefenseRandom);
    public static Hand Draw(byte[] rom,ushort attack,ushort defense,ushort clock,int count=5)
    {
        var m=new EffectVmMemory(new byte[0x20000]);m.WriteWord(0x2F,attack);m.WriteWord(0x31,defense);m.WriteWord(0x51,clock);
        var draw=new OriginalFieldCardDraw(new OriginalEffectData(rom),m);var cards=new List<Card>();
        for(var i=0;i<count;i++){draw.Draw();cards.Add(new((byte)m.ReadByte(0x10),(byte)m.ReadByte(0x11),(byte)m.ReadByte(0x12)));}
        return new(cards.ToArray(),(ushort)m.ReadWord(0x2F),(ushort)m.ReadWord(0x31));
    }
}
