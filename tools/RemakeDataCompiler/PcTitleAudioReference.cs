using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;

// Offline observations only. No original CPU, ROM addresses or sound engine
// enters the playable build; unchanged decoded PCM supplies the title score.
public static class PcTitleAudioReference
{
 public static void Observe(string rom,string pack,string output)
 {
  if(File.Exists(output))throw new IOException("Preserve previous source trace.");
  var raw=File.ReadAllBytes(rom);var sha=Convert.ToHexString(SHA256.HashData(raw));
  if(sha!="F5226E5174E8EEE85FF4700A99BE8E35759F41419C97295C73DD33B3CD16010C")throw new InvalidDataException("Unexpected source.");
  var source=new OriginalEffectData(raw);
  if(source.ReadWord(0x9D97)!=0x80A9||source.ReadWord(0x9D99)!=0x038D||source.ReadByte(0x9D9B)!=0x13)throw new InvalidDataException("Title must upload program0.");
  using var content=new PcContent(pack,validateImagePixels:false,deferAnimations:true);
  var data=content.TitleSequence();var native=new PcTitleSequence(data);var engine=new PcTitleSequenceSource(source);
  var writes=new List<object>();var skips=new List<object>();int tick=0,checks=0;string phase="Cold";bool playing=false;
  void Check(bool value,string reason){checks++;if(!value)throw new InvalidDataException(reason);}
  engine.AudioWrite=(pc,address,value)=>{
   if(address!=0x2140)throw new InvalidDataException("Unqualified title sound write.");
   if(value==1)playing=true;else if(value==0x83)playing=false;else throw new InvalidDataException("Unqualified title command.");
   writes.Add(new{Phase=phase,Tick=tick,Pc=pc.ToString("X6"),Port=0,Command=value});
  };
  void Probe(PcTitleSequenceSource before,int absoluteFrame)
  {
   var probe=before.Copy();var sounds=new List<int>();probe.AudioWrite=(_,address,value)=>{if(address==0x2140)sounds.Add(value);};
   var n=new PcTitleSequence(data);for(int i=0;i<absoluteFrame;i++)n.Tick();var cue=n.MusicCue;
   probe.Advance(0x1000,stopAtStart:true);Check(probe.Cpu.ProgramCounter==0xA153,"Original skip dispatch failed.");
   n.Tick(true);Check(n.Phase==PcTitleSequencePhase.StartRebuild&&n.MusicCue==cue,"Skip lost the score.");
   int waits=0;for(int i=0;i<64;i++){var step=probe.Advance(0x1000,stopAtFlat:true);if(step.Interval){waits++;n.Tick(true);}if(step.Flat)break;}
   Check(probe.Cpu.ProgramCounter==0xA36D&&n.Phase==PcTitleSequencePhase.Flat&&waits==data.StartRebuildWaits,"Skip rebuild differs.");
   Check(sounds.Count==0&&n.MusicCue==cue,"Skip invented a soundtrack restart.");
   probe.Advance(0x1000,stopAtMenu:true);Check(probe.Cpu.ProgramCounter!=0xA9C1&&n.Tick(true)==PcTitleSequenceAction.None,"Held skip entered New Game.");
   probe.Advance(0,stopAtMenu:true);n.Tick(false);probe.Advance(0x1000,stopAtMenu:true);
   Check(probe.Cpu.ProgramCounter==0xA9C1&&n.Tick(true)==PcTitleSequenceAction.NewGame,"Released title primary dispatch differs.");
   skips.Add(new{Phase=phase,Frame=tick,RebuildFrames=waits,RetainedMusic=cue,NoAudioCommands=true});
  }
  for(int cycle=0;cycle<2;cycle++){
   phase=cycle==0?"Cold":"RepeatCold";tick=0;
   var enabled=data.Cold.Select((f,i)=>(f,i)).Where(v=>v.f.InputBoundary&&v.f.PrimaryEnabled).Select(v=>v.i).ToArray();
   var probes=new HashSet<int>(new[]{enabled.First(),enabled[enabled.Length/2],enabled.Last()});
   for(int i=0;i<4096;i++){
    if(cycle==0&&probes.Contains(i))Probe(engine,i);
    var step=engine.Advance(stopAtFlat:true);if(step.Flat)break;
    if(step.Interval){Check(native.Phase==PcTitleSequencePhase.Cold&&native.Frame==tick&&native.MusicCue==(playing?"battle":null),"Cold soundtrack clock differs.");native.Tick();tick++;}
   }
   Check(tick==data.Cold.Length&&engine.Cpu.ProgramCounter==0xA36D&&native.Phase==PcTitleSequencePhase.Flat,"Cold source boundary differs.");
   phase="Flat";tick=0;
   for(int i=0;i<1024;i++){var step=engine.Advance(stopAtFlatExit:true);if(step.Interval){native.Tick();tick++;Check(native.MusicCue=="battle","Flat title lost music.");}if(engine.Cpu.ProgramCounter==0xA394)break;}
   Check(tick==511&&native.Flat.FlatComponentFinished,"Flat timeout differs.");native.Tick();phase="Attract";tick=0;
   enabled=data.Attract.Select((f,i)=>(f,i)).Where(v=>v.f.InputBoundary&&v.f.PrimaryEnabled).Select(v=>v.i).ToArray();
   probes=new(new[]{enabled.First(),enabled[enabled.Length/2],enabled.Last()});
   for(int i=0;i<4096;i++){
    if(cycle==0&&probes.Contains(i))Probe(engine,data.Cold.Length+512+i);
    var step=engine.Advance(stopAtRestart:true);if(step.Restart)break;
    if(step.Interval){Check(native.Phase==PcTitleSequencePhase.Attract&&native.Frame==tick&&native.MusicCue==(playing?"battle":null),"Attract soundtrack clock differs.");native.Tick();tick++;}
   }
   Check(tick==data.Attract.Length&&engine.Cpu.ProgramCounter==0x9DA0&&native.Phase==PcTitleSequencePhase.Cold&&native.MusicCue is null&&!playing,"Repeat soundtrack stop differs.");
  }
  File.WriteAllText(output,JsonSerializer.Serialize(new{Passed=true,Checks=checks,SourceSha256=sha,Program=0,MusicCommand=1,ColdStartFrame=17,ColdFrames=data.Cold.Length,FlatIntervals=511,AttractFrames=data.Attract.Length,Cycles=2,Writes=writes,Skips=skips,OfflineOriginalCpuExecuted=true,RuntimeOriginalCpuRequired=false,AudioDeviceOpened=false},new JsonSerializerOptions{WriteIndented=true}));
 }
}
