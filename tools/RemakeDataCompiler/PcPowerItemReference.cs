using System.Text.Json;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
using Cpu=DbzLotss.RemakeDataCompiler.TitleReference.OriginalFieldSourceCpu;
namespace DbzLotss.RemakeDataCompiler;
public static class PcPowerItemReference
{
    public static object Run(string rom,string output)
    {
        Directory.CreateDirectory(output);var source=new OriginalEffectData(File.ReadAllBytes(rom));var checks=0;var vectors=0;var frames=0;
        void Check(bool ok,string why){checks++;if(!ok)throw new InvalidDataException(why);}
        foreach(var goal in new[]{0,1,1023,1024,5119,5120,9983,9984,49919,49920,65535,65536,131071,131072,524287,524288,983039,983040,4980735,4980736,9999999,0xFFFFFF})
        foreach(var current in new[]{0,Math.Max(0,goal-1),Math.Max(0,goal-1000),goal,65535,0xFFFFFE})
        {
            var m=new EffectVmMemory(new byte[0x20000]);m.WriteWord(0xB07,current);m.WriteByte(0xB09,current>>16);m.WriteWord(0x744,goal);m.WriteByte(0x746,goal>>16);m.WriteByte(0x4F,1);
            Cpu.Run(source,m,0x01E547,initialY:0,maxInstructions:100000);
            Check(m.ReadLong(0xB07)==PcPowerItemCount.Step(current,goal),"BP step differs from original01:E547.");vectors++;
        }
        foreach(var item in new[]{5,6})
        {
            const int before=6318;var m=new EffectVmMemory(new byte[0x20000]);m.WriteByte(0xB00,192);m.WriteWord(0xB07,before);m.WriteByte(0xD7C,item);m.WriteWord(0x748,0);
            Cpu.Run(source,m,0x01DF13,maxInstructions:100000);var goal=m.ReadLong(0x744);var values=new List<int>();var sounds=new List<int>();
            Check(goal==(item==5?7897:9477),"Original25/50-percent target.");
            var complete=false;
            while(!complete)
            {
                var clock=values.Count;m.WriteWord(0x4F,clock);m.WriteByte(0x61,1);
                Cpu.Run(source,m,0x01E547,initialY:0,maxInstructions:100000,onReturn:c=>complete=c,onInstruction:(pc,a,x,y,p)=>{if(pc==0x0485B6){Check((a&255)==0x23,"Original count sound.");sounds.Add(clock);}});
                values.Add(m.ReadLong(0xB07));Check(values.Count<1000,"Original counter stalled.");
            }
            Check(sounds.SequenceEqual(Enumerable.Range(0,values.Count).Where(n=>(n&7)==0)),"Original counter sound cadence.");frames+=values.Count;
            File.WriteAllText(Path.Combine(output,$"item-{item}.json"),JsonSerializer.Serialize(new{Item=item,Before=before,Goal=goal,Values=values,Sounds=sounds}));
        }
        var result=new{Passed=true,Checks=checks,StepVectors=vectors,SourceFrames=frames,KaioFrames=18,GuruFrames=36,CpuExecuted=true,NoGameWindow=true,NoAudioDevice=true};
        File.WriteAllText(Path.Combine(output,"source.json"),JsonSerializer.Serialize(result));return result;
    }
}
