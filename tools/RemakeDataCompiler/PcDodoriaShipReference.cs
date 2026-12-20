using System.Text.Json;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using Cpu=DbzLotss.RemakeDataCompiler.TitleReference.OriginalFieldSourceCpu;
namespace DbzLotss.RemakeDataCompiler;
public static class PcDodoriaShipReference
{
    public static object Run(string rom,string output)
    {
        Directory.CreateDirectory(output);var source=new OriginalEffectData(File.ReadAllBytes(rom));var checks=0;
        void Check(bool ok,string why){checks++;if(!ok)throw new InvalidDataException(why);}
        var m=new EffectVmMemory(new byte[0x20000]);m.WriteByte(0x1084,0xD8);m.WriteByte(0x164B,0x48);
        Cpu.Run(source,m,0x03BD54);
        foreach(var point in new[]{(0x1678,344,884),(0x167F,344,904),(0x1686,328,890),(0x168D,324,902)})
            Check(m.ReadByte(point.Item1)==0xB5&&m.ReadWord(point.Item1+2)==point.Item2&&m.ReadWord(point.Item1+4)==point.Item3,"Original four ship explosions.");
        for(var frame=0;frame<128;frame++)
        {
            m.WriteWord(0x4F,frame+37);Cpu.Run(source,m,0x03BD54);
            Check(m.ReadByte(0x1084)==(frame==127?0:0xD8),"Original removes ship only after explosion128.");
            Check((m.ReadByte(0x167E)&3)==(((frame+37)>>1)&3)&&(m.ReadByte(0x1685)&3)==((frame>>1)&3),"Original uses field clock for outer explosions and local clock for inner explosions.");
        }
        var draw=new EffectVmMemory(new byte[0x20000]);draw.WriteByte(0x1671,0xB5);draw.WriteByte(0x1677,0x80);draw.WriteWord(0x1673,344);draw.WriteWord(0x1675,884);draw.WriteWord(0x33,208);draw.WriteWord(0x35,800);
        Cpu.Run(source,draw,0x03B588,maxInstructions:200000);
        Check(draw.ReadWord(0x55)>0&&(draw.ReadByte(0x403)&1)!=0,"Original explosion OAM uses tile bank1.");
        Check(source.ReadByte(0x06D565)==0x0B&&source.ReadByte(0x06D566)==28&&source.ReadWord(0x06D567)==0xD573,"Original script15 branches on prior meeting flag28.");
        Check(source.ReadByte(0x06D569)==5&&source.ReadWord(0x06D56A)==0xD0,"Friendly branch gives native D0 reward dialogue without donation.");
        Check(source.ReadByte(0x06D573)==12&&source.ReadByte(0x06D574)==30&&source.ReadByte(0x06D575)==5&&source.ReadWord(0x06D576)==0xC2,"Wounded branch reaches recovery-card question separately.");
        var result=new{Passed=true,Checks=checks,CpuExecuted=true,ShipRemovedAfter128=true,FriendlyRecruitmentNeedsNoCard=true,NoGameWindow=true,NoAudioDevice=true};
        File.WriteAllText(Path.Combine(output,"source.json"),JsonSerializer.Serialize(result));return result;
    }
}
