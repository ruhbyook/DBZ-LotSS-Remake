using System.Text.Json;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
using Cpu=DbzLotss.RemakeDataCompiler.TitleReference.OriginalFieldSourceCpu;
namespace DbzLotss.RemakeDataCompiler;
public static class PcVegetaBpReference
{
    public static object Run(string rom,string output)
    {
        Directory.CreateDirectory(output);var source=new OriginalEffectData(File.ReadAllBytes(rom));var checks=0;var rows=0;var earth=0;
        void Check(bool ok,string why){checks++;if(!ok)throw new InvalidDataException(why);}
        foreach(var bp in new[]{0,9999,10000,24000,27000,65535,65536,100000,1000000,6500000,0xFFFFFF})
        {
            var m=new EffectVmMemory(new byte[0x20000]);m.WriteWord(0x20,0x32C);m.WriteWord(0x22,0);m.WriteWord(0xB07,bp);m.WriteByte(0xB09,bp>>16);
            Cpu.Run(source,m,0x01C02F,maxInstructions:200000);
            var words=Enumerable.Range(0,7).Select(i=>(ushort)m.ReadWord(0x332C+i*2)).ToArray();var glyphs=PcBattleUiNumbers.PackedGlyphs(bp,6,false);
            Check(words.Take(glyphs.Length).SequenceEqual(glyphs.Select(g=>(ushort)(0x2400|g)))&&words.Skip(glyphs.Length).All(w=>w==0),"24-bit native BP glyphs differ from original item target routine.");
            File.WriteAllText(Path.Combine(output,$"bp-{bp}.json"),JsonSerializer.Serialize(words));rows++;
        }
        Check((source.ReadWord(0x02B214+15*14+4)|(source.ReadByte(0x02B214+15*14+6)<<16))==27000,"Earth Vegeta source template.");
        Check(source.ReadWord(0x01EAC1)==250&&source.ReadWord(0x01EAD3)==24000,"Support constructor fixed HP and BP.");
        foreach(var gokuBp in new[]{416,8000,18000,27000,100000,1000000})foreach(var seed in new[]{0,1,17,65535})
        {
            var m=new EffectVmMemory(new byte[0x20000]);m.WriteByte(0xEA0,1);m.WriteByte(0xE00,64);m.WriteByte(0xE01,15);m.WriteByte(0xB00,192);m.WriteWord(0xB07,gokuBp);m.WriteByte(0xB09,gokuBp>>16);m.WriteWord(0x2F,seed);
            Cpu.Run(source,m,0x01F719,maxInstructions:200000);
            Check(m.ReadLong(0xE07)==27000&&m.ReadLong(0xB07)==gokuBp,"Earth Vegeta BP changes with Goku or source RNG.");earth++;
        }
        var result=new{Passed=true,Checks=checks,SourceMenuCases=rows,EarthSourceSetups=earth,EarthBp=27000,SupportBp=24000,ScalesWithGoku=false,CpuExecuted=true,NoGameWindow=true,NoAudioDevice=true};
        File.WriteAllText(Path.Combine(output,"source.json"),JsonSerializer.Serialize(result));return result;
    }
}
