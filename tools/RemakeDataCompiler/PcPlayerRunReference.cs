using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
namespace DbzLotss.RemakeDataCompiler;

public static class PcPlayerRunReference
{
    private static void Pin(OriginalEffectData data,int address,byte[] bytes)
    {for(var i=0;i<bytes.Length;i++)if(data.ReadByte(address+i)!=bytes[i])throw new InvalidDataException($"Unexpected Run source at {address+i:X6}.");}
    public static void Check(byte[] rom)
    {
        var d=new OriginalEffectData(rom);
        Pin(d,0x01AD04,[0xAD,0x41,0x0C,0x29,0x40,0xD0,0x10,0xAD,0x41,0x0C,0x29,0x20,0xD0,0x16,0x22,0xBA,0x80,3]);
        Pin(d,0x0082C7,[0x22,0xA3,0x82,0,0xA5,0x2F,0x29,0x7F,0xC9,0x65,0xB0,0xF4,0x6B]);
        Pin(d,0x0198AA,[0xAD,0x41,0x0C,0x10,0x0D,0x22,0xAD,0xBE,1,0x22,0x92,0xC4,1,0x22,0xDF,0x98,1,0x6B]);
        Pin(d,0x01C492,[0xA2,0,0,0xDE,0x43,1,0xD0,5,0xA9,1,0x9D,0x43,1,0xDE,0x44,1,0xD0,5,0xA9,1,0x9D,0x44,1]);
        Pin(d,0x0380CC,[0xA5,0x65,0x38,0xE5,0x69,0xA5,0x63,0xE5,0x67,0xB0,5]);
        Pin(d,0x038123,[0xA5,0x65,0x38,0xE5,0x12,0xA5,0x63,0xE5,0x10,0x6B]);
        Pin(d,0x03BA71,[0xA9,0x20,0x8D,0xA2,0x0E,0xA9,0x40,0x8D,0x41,0x0C,0x6B]);
    }
    public static int Threshold(byte[] rom,IReadOnlyList<BattleRecord> players,IReadOnlyList<BattleRecord> enemies)
    {
        var d=new OriginalEffectData(rom);var m=new EffectVmMemory(new byte[0x20000]);
        int Average(IEnumerable<BattleRecord> bodies,int count)
        {
            var sum=bodies.Sum(p=>p.BaseBattlePower);m.WriteWord(0,(int)sum);m.WriteByte(2,(int)(sum>>16));m.WriteWord(3,count);
            new OriginalBattleArithmetic(m).Divide24By16();return m.ReadLong(0);
        }
        var player=Average(players.Where(p=>(p.SlotFlags&0xC0)==0xC0),players.Count(p=>(p.SlotFlags&0xC0)==0xC0));
        var enemy=Average(enemies.Where(p=>(p.SlotFlags&64)!=0),enemies.Count);
        m.WriteWord(0x63,player);m.WriteWord(0x65,player>>16);
        bool Below(int right)
        {
            m.WriteWord(0x10,right);m.WriteWord(0x12,right>>16);
            var highBorrow=m.ReadWord(0x65)<m.ReadWord(0x12)?1:0;
            return m.ReadWord(0x63)-m.ReadWord(0x10)-highBorrow<0;
        }
        if(Below(enemy))return d.ReadWord(0x0380D8);
        if(Below(enemy*2))return d.ReadWord(0x0380E7);
        if(Below(enemy*4))return d.ReadWord(0x0380FA);
        return d.ReadWord(0x0380FF);
    }
    public static (ushort Seed,int Roll) Roll(byte[] rom,ushort seed)
    {
        var d=new OriginalEffectData(rom);var add=d.ReadWord(0x0082AE);
        do{seed=unchecked((ushort)(seed*5+add));}while((seed&d.ReadByte(0x0082CE))>=d.ReadByte(0x0082D0));
        return(seed,seed&127);
    }
}
