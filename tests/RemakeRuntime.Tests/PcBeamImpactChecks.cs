using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
internal static class PcBeamImpactChecks
{
    internal static string Run(byte[] rom)
    {
        var source=new OriginalEffectData(rom);var expected=Convert.FromHexString("EE4615AD4615C9BC90079C46159C5815604A4A29011869818D58159C5B159C5D1520B2B6A20200B93400C905F00AA20400C907F003A20000BFFBED058D5A15BFFCED058D5C15606068404C30B8");
        if(!Enumerable.Range(0,expected.Length).Select(i=>source.ReadByte(0x05EDB4+i)).SequenceEqual(expected))throw new InvalidOperationException("IDA-qualified small-body impact instructions/table changed");
        var m=new EffectVmMemory(new byte[0x20000]);var impact=new OriginalImpactAnimation(source,m);var count=0;
        foreach(var side in new[]{0,1})for(var family=0;family<33;family++)for(var phase=128;phase<256;phase++)
        {
            m.WriteByte(0x1540,0x2E);m.WriteByte(0x1546,phase);m.WriteByte(0x14C2,side);m.WriteByte(0x1434,side==0?family:31);m.WriteByte(0x1474,side==1?family:31);
            for(var a=0x1558;a<=0x155F;a++)m.WriteByte(a,0xA5);var tick=impact.ExecuteTick();var next=(phase+1)&255;var terminal=next>=0xBC;
            var y=family==5?0x40:family==7?0x30:0x60;var x=family==5?0x4C:family==7?0xB8:0x68;
            if(tick.Handler!=0xEDB4||tick.PpuWrites.Count!=0||m.ReadByte(0x1546)!=(terminal?0:next)||m.ReadByte(0x1558)!=(terminal?0:0x81+((next>>2)&1))||
                m.ReadByte(0x1559)!=0xA5||m.ReadByte(0x155E)!=0xA5||m.ReadByte(0x155F)!=0xA5||
                m.ReadByte(0x155A)!=(terminal?0xA5:y)||m.ReadByte(0x155B)!=(terminal?0xA5:0)||m.ReadByte(0x155C)!=(terminal?0xA5:x)||m.ReadByte(0x155D)!=(terminal?0xA5:0))throw new InvalidOperationException("Small-body impact disagrees with IDA-qualified8-bit handler semantics");count++;
        }
        return $"Small-body Kamehameha impact:{count} IDA-byte-qualified side/family/phase vectors,coordinate high-byte clearing,retained bytes,termination andbyte wrap pass. No CPU,window,audio device orplayer writes.";
    }
}
