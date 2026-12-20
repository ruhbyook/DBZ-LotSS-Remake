using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;
public static class PcFieldEscapeReference
{
    public static void Check(byte[] rom)
    {
        var d=new OriginalEffectData(rom);
        void Pin(int address,byte[] bytes){for(var i=0;i<bytes.Length;i++)if(d.ReadByte(address+i)!=bytes[i])throw new InvalidDataException($"Unexpected Escape source at {address+i:X6}.");}
        if(d.ReadByte(0x01C584+22)!=64||d.ReadWord(0x06D109+0x48*2)!=0xDE8A||d.ReadWord(0x03B6A8+0x42*2)!=0xCA2D||d.ReadWord(0x03B6A8+0x59*2)!=0xCF71||d.ReadWord(0x06DFAE+13*2)!=0xE029)throw new InvalidDataException("Unexpected Escape dispatch.");
        Pin(0x01EBA1,[0x22,0x0E,0xFE,3,0x22,0xC1,0x8B,1,0x9E,0,1,0x9E,1,1,0x22,0x39,0xC6,1,0xA9,0x48,0x22,0xDE,0xF7,3]);
        Pin(0x06DE8A,[0x10,0x20,0x0B,0x20,0x93,0xDE,0x12,0x9A,0xDE,0x13,0xBC,1,0xC1,0x12,0x9C,0xDE,0x1B,9,6,8,0x17,13,6,0x88,0x10,0x10,0x1B,0x42,6,0x88,0x1B,10,0x10,8,0x1A,0,13,13,0x20,6,0x80,0x1B,0x59]);
        Pin(0x06E029,[1,6,48,255]);
        Pin(0x06ECF5,[0xAD,0xE7,1,0x30,6,0xAD,0xA0,1,0x8D,0xF0,1]);
        Pin(0x03CA51,[0xAD,0xA0,1,0xC9,8]);
    }
    public static bool Alternate(byte[] rom,int map)=>new OriginalEffectData(rom).ReadByte(0x02E41B+map)>=128;
    public static PcSpawn Goal(byte[] rom,int map,PcFieldTravel travel)
    {
        var d=new OriginalEffectData(rom);var m=new EffectVmMemory(new byte[0x20000]);
        m.WriteByte(0x1A0,map);m.WriteByte(0x1E5,travel.PreviousMap);m.WriteByte(0x1F0,travel.EntryMap);m.WriteWord(0x1C0,travel.X);m.WriteWord(0x1C2,travel.Y);
        // Direct data/control projection of03:CA55..CAE1 after the fade;
        // no CPU,reference gameplay owner or cartridge bus executes.
        var special=Enumerable.Range(0,6).Any(i=>m.ReadByte(0x1A0)==d.ReadByte(0x03CA55+i*4));
        if(special)
        {
            m.WriteByte(0x1A0,m.ReadByte(0x1F0));var branch=m.ReadByte(0x1F0)==d.ReadByte(0x03CA70);
            m.WriteWord(0x1AA,d.ReadWord(branch?0x03CA93:0x03CA77));m.WriteWord(0x1AC,d.ReadWord(branch?0x03CA99:0x03CA7D));
        }
        else
        {
            if(m.ReadByte(0x1A0)>=32&&m.ReadByte(0x1A0)<48)m.WriteByte(0x1A0,m.ReadByte(0x1E5));
            m.WriteWord(0x1AA,m.ReadWord(0x1C0));m.WriteWord(0x1AC,m.ReadWord(0x1C2));
        }
        return new(m.ReadByte(0x1A0),m.ReadWord(0x1AA)&~7,m.ReadWord(0x1AC)&~7,1);
    }
}
