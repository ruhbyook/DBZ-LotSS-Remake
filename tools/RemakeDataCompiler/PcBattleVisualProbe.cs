using System.Text.Json;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;
public static class PcBattleVisualProbe
{
    public static void Run(string rom,string content,string output)
    {
        if(File.Exists(output))throw new IOException("Choose fresh probe output.");
        using var pack=new PcContent(content);var bank=pack.Data.BattleArtwork!.Motion!;var source=new OriginalEffectData(File.ReadAllBytes(rom));var graphics=new OriginalBattleGraphics(File.ReadAllBytes(rom));
        var samples=new List<object>();var masks=new HashSet<int>();var pulse=new HashSet<int>();var ports=new HashSet<int>();var bg=0;var fades=0;var pulses=0;var flash=0;var frames=0;
        foreach(var t in bank.Tracks)
        {
            var currentBg=0;var currentFade=0;var currentPulse=0;var currentFlash=0;
            PcPhysicalMotionReference.Build(source,t.Effect,t.Air,t.Enemy,t.Result,t.Flags,t.Strong,graphics,(frame,m,v,front,actors,back)=>
            {
                frames++;if((m.ReadByte(0xB0)&2)!=0){bg++;currentBg++;}if(m.ReadByte(0x153D)!=0){flash++;currentFlash++;}
                for(var lane=0;lane<2;lane++){var control=m.ReadByte(0x153B+lane);if(control!=0){pulses++;currentPulse++;pulse.Add(control);}}
            },(frame,lane,d)=>{if(d.Fade.Mask is{} mask){masks.Add(mask);fades++;currentFade++;}},(frame,writes)=>{foreach(var w in writes)ports.Add(w.Register);});
            if(currentBg+currentFade+currentPulse+currentFlash>0)samples.Add(new{Context=t,Bg=currentBg,Fade=currentFade,Pulse=currentPulse,Flash=currentFlash});
        }
        File.WriteAllText(output,JsonSerializer.Serialize(new{Contexts=bank.Tracks.Length,Frames=frames,BgFrames=bg,FadeTicks=fades,PulseTicks=pulses,FlashFrames=flash,Masks=masks.Order(),PulseControls=pulse.Order(),Ports=ports.Order().Select(p=>p.ToString("X4")),Samples=samples,CpuExecuted=false},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine($"Original physical visuals:{bg} BG2 frames,{fades} fade ticks,{pulses} pulse ticks,{flash} flash frames;{masks.Count} fade masks. No CPU/window/audio.");
    }
}
