using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;

// Offline original-source observers; never linked into the standalone player.
public static class PcTrainingHandReference
{
    public static PcCard[] Compact(byte[] rom, IReadOnlyList<PcCard> hand, int selected)
    {
        var memory=new EffectVmMemory(new byte[0x20000]);
        for(var i=0;i<5;i++) {
            memory.WriteByte(0x140+i*6,i<hand.Count?0:128);
            if(i>=hand.Count)continue;
            memory.WriteWord(0x141+i*6,0x5D4+i*8);
            memory.WriteByte(0x143+i*6,hand[i].Attack);memory.WriteByte(0x144+i*6,hand[i].Defense);memory.WriteByte(0x145+i*6,hand[i].Style);
        }
        memory.WriteByte(0x140+selected*6,128);
        new OriginalPlanningCardAnimation(new OriginalEffectData(rom),memory).CompactOrRefill();
        return Enumerable.Range(0,5).Where(i=>memory.ReadByte(0x140+i*6)<128).Select(i=>new PcCard((byte)memory.ReadByte(0x143+i*6),(byte)memory.ReadByte(0x144+i*6),(byte)memory.ReadByte(0x145+i*6))).ToArray();
    }
    public static ushort[] Gauge(byte[] rom,int hp,int maximum)
    {
        var m=new EffectVmMemory(new byte[0x20000]);m.WriteWord(0xE03,hp);m.WriteWord(0xE0A,maximum);m.WriteWord(0x20,0xA6);
        new OriginalBattleSelectionHud(new OriginalEffectData(rom),m).DrawGauge(0xE00);
        return Enumerable.Range(0,1024).Select(i=>(ushort)m.ReadWord(0x3000+i*2)).ToArray();
    }
    public static int ResultScript(byte[] rom,int message,bool enemy,int rank)
    {
        var memory=new EffectVmMemory(new byte[0x20000]);memory.WriteByte(0x1D6,128);memory.WriteByte(0x14C2,enemy?1:0);memory.WriteByte(0x14CD,rank);memory.WriteByte(0x1441,85);
        return new OriginalBattleResultMessage(new OriginalEffectData(rom),memory).Select(message);
    }
    public static byte[] AdvanceMessage(byte[] rom,byte[] snapshot,byte confirm,byte cancel)
    {
        var memory=new EffectVmMemory(snapshot);memory.WriteByte(0x47,confirm);memory.WriteByte(0x48,cancel);
        new PcCaptionMessageReference(new OriginalEffectData(rom),memory,null,null,true).ExecuteTick();
        memory.WriteWord(0x4F,memory.ReadWord(0x4F)+1);memory.WriteWord(0x51,memory.ReadWord(0x51)+1);return memory.Bytes.ToArray();
    }
}
