using System.Text.Json;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using Cpu=DbzLotss.RemakeDataCompiler.TitleReference.OriginalFieldSourceCpu;
namespace DbzLotss.RemakeDataCompiler;
public static class PcSurvivorSourceReference
{
    public static object Run(string rom,string output)
    {
        Directory.CreateDirectory(output);var source=new OriginalEffectData(File.ReadAllBytes(rom));var checks=0;
        void Check(bool ok,string why){checks++;if(!ok)throw new InvalidDataException(why);}
        var rebuilt=false;
        foreach(var recruited in new[]{false,true})
        {
            var m=new EffectVmMemory(new byte[0x20000]);m.WriteByte(0x1A0,9);m.WriteByte(0x173,0x18);if(recruited)m.WriteByte(0x172,0x80);
            m.WriteByte(0xB00,192);m.WriteByte(0xB01,9);if(recruited){m.WriteByte(0xB20,192);m.WriteByte(0xB21,35);m.WriteByte(0xB3C,9);m.WriteByte(0xB40,192);m.WriteByte(0xB41,36);m.WriteByte(0xB5C,10);}
            Cpu.Run(source,m,0x0393FA,maxInstructions:200000);
            foreach(var id in new[]{62,63})
            {
                var records=Enumerable.Range(0,16).Select(i=>0x1180+i*7);var at=records.Single(a=>m.ReadByte(a)>=128&&m.ReadByte(a+1)==id);
                Check((m.ReadByte(at)&63)==40,"Original survivor type on first Namek map.");
                Check((m.ReadWord(at+2),m.ReadWord(at+4))==(id==62?(2432,576):(2444,584)),"Original recruitment island coordinates.");
            }
            if(recruited)rebuilt=true;
        }
        var party=new EffectVmMemory(new byte[0x20000]);party.WriteByte(0x1BB,6);party.WriteByte(0xC40,6);
        for(var i=0;i<6;i++){party.WriteByte(0xB00+i*32,192);party.WriteByte(0xB01+i*32,9+i);party.WriteByte(0xB1C+i*32,i+1);party.WriteWord(0xB03+i*32,100);}
        Cpu.Run(source,party,0x03BC75,maxInstructions:200000);
        for(var i=0;i<2;i++)
        {
            var at=0xB00+(6+i)*32;var id=35+i;var row=0x02B214+id*14;
            Check(party.ReadByte(at+1)==id&&party.ReadByte(at+28)==9+i,"Original routine recruits Tsumuri/Maima.");
            Check(party.ReadWord(at+3)==source.ReadWord(row+2)&&party.ReadLong(at+7)==(source.ReadWord(row+4)|(source.ReadByte(row+6)<<16)),"Original recruit stats.");
        }
        var result=new{Passed=true,Checks=checks,Map=9,RecruitIdentities=new[]{35,36},SourceRebuildsWoundedCopies=rebuilt,CpuExecuted=true,NoGameWindow=true,NoAudioDevice=true};
        File.WriteAllText(Path.Combine(output,"source.json"),JsonSerializer.Serialize(result));return result;
    }
}
