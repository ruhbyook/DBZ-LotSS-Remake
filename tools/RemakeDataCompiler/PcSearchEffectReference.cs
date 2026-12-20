using DbzLotss.RemakeGame;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Power;
namespace DbzLotss.RemakeDataCompiler;
public sealed class PcSearchEffectReference(byte[] rom)
{
    private readonly OriginalEffectData source=new(rom);
    public void Pin()
    {
        void Bytes(int a,byte[] b){for(var i=0;i<b.Length;i++)if(source.ReadByte(a+i)!=b[i])throw new InvalidDataException("Unexpected Search effect source.");}
        Bytes(0x01D9E9,[0xA9,0,0xEB,0xAF,0x62,0x22,0x7E,0xAA,0xA9,0,0x9D,0,1,0x9D,1,1,0x22,0x39,0xC6,1,0xA9,14]);
        Bytes(0x06DE7C,[0x1B,0x40,0x16,1,0x1B,0x41,5,0x27,1,0x16,0x1B,0x40,0x16,1]);
        Bytes(0x06DEDD,[0x1B,0x48,5,0x2C,1,0x2E,0x46,1]);
        Bytes(0x03C900,[0xA0,0,0,0xB9,0,0x0B,0x10,0x38,0xB9,0x1C,0x0B,0xC9,12,0xF0,0x31]);
        // The hole event bypasses the chest header conversion. Cleanup writes
        // fixed scratch1084,not the header returned by03:977C in X.
        Bytes(0x01D54C,[0xA2,0x68,6,0x8E,0x28,7]);
        Bytes(0x01DA29,[0x22,0x7C,0x97,3,0xA9,0x4A,0x4C,0x1E,0xDA]);
        Bytes(0x03BDEE,[0x9C,0x84,0x10,0x6B]);
        Bytes(0x03BDD2,[0xEE,0x49,0x16,0xAD,0x49,0x16,0xC9,0x80]);
    }
    public (int Hp,byte Flags) Damage(int hp,byte flags,int roster,int amount)
    {
        if((sbyte)flags>=0||roster==source.ReadByte(0x03C90C))return(hp,flags);
        var difference=(hp-amount)&65535;
        if((difference&32768)==0&&difference>=source.ReadWord(0x03C91B))return(difference,flags);
        return roster>=source.ReadByte(0x03C925)?(source.ReadWord(0x03C92B),flags):(0,(byte)source.ReadByte(0x03C932));
    }
    public bool Defeated(int map,IReadOnlyList<BattleRecord> rows)
    {
        int Scan(int kind)
        {var count=0;foreach(var row in rows){if(row.SlotFlags<128)continue;if((CardBattlePower.GetOriginalCardAttribute(row.CardId)&127)==kind)return(row.SlotFlags&64)^64;if((row.SlotFlags&64)!=0)count++;}return count==0?255:0;}
        return source.ReadByte(0x05A15F+(map&31)) switch{1=>Scan(0)!=0||Scan(1)!=0,3=>Scan(9)!=0,_=>throw new InvalidDataException("Source Search defeat mode not projected.")};
    }
}
