using System.Text.Json;
using System.Reflection;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;
public static class PcVillageAudioReference
{
 public static object Observe(string rom,string root,string output)
 {
  Directory.CreateDirectory(output);var data=new OriginalEffectData(File.ReadAllBytes(rom));var result=new List<object>();
  foreach(var spec in new[]{("first","namek-village-battle-source",487),("second","namek-village-second-battle-source",243)}){
   var folder=Path.Combine(root,spec.Item2);var initial=File.ReadAllBytes(Path.Combine(folder,"source-entry.wram"));var m=new EffectVmMemory(initial);var video=new OriginalVideoMemory(File.ReadAllBytes(Path.Combine(folder,"source-entry.vram")),File.ReadAllBytes(Path.Combine(folder,"source-entry.cgram")),File.ReadAllBytes(Path.Combine(folder,"source-entry.oam"))){HdmaEnable=24};video.SetVramAddress(0,128);
   var frame=new OriginalRetainedBattleFrame(data,data.CreateBattleGraphics(),m,video,new OriginalDivisionRegisters(0));var cues=new List<PcMotionCue>();var requests=new List<PcMotionCue>{new(0,128)};var index=0;
   const BindingFlags flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
   object Field(object value,string name)=>value.GetType().GetField(name,flags)!.GetValue(value)!;
   foreach(var dispatcher in new[]{Field(frame,"dispatch"),Field(Field(frame,"drawing"),"stateDispatch")}){
    var actors=Field(dispatcher,"actors");foreach(var slot in new[]{0x1400,0x1440,0x1460,0x1480}){
     var actor=actors.GetType().GetMethod("Actor")!.Invoke(actors,[slot])!;var property=actor.GetType().GetProperty("SoundEffectDispatcher")!;var original=(Action<int>)property.GetValue(actor)!;property.SetValue(actor,(Action<int>)(command=>{requests.Add(new(index,command));original(command);}));
    }
   }
   var messages=Field(frame,"messages");var sound=messages.GetType().GetField("sound",flags)!;var originalSound=(Action<byte>)sound.GetValue(messages)!;sound.SetValue(messages,(Action<byte>)(command=>{requests.Add(new(index,command));originalSound(command);}));
   for(var f=0;f<spec.Item3;f++){
    index=f;var begin=frame.Begin(0,0,_=>true);if(begin.Result!=OriginalRetainedFrameResult.WaitingForScanline)throw new InvalidDataException("Village reference was not ready.");var end=frame.ObserveScanline(180);if(end.Result!=OriginalRetainedFrameResult.Completed)throw new InvalidDataException("Village reference frame failed.");
    foreach(var write in begin.RegisterWrites.Concat(end.RegisterWrites).Where(w=>w.Address==0x2141&&w.Value!=0))cues.Add(new(f,write.Value));
   }
   var expected=File.ReadAllBytes(Path.Combine(folder,"source-terminal.wram"));var exact=expected.SequenceEqual(m.Bytes.Span.ToArray());if(!exact)throw new InvalidDataException("Original village terminal state differs.");
   var native=spec.Item1=="first"?PcVillageAudio.First:PcVillageAudio.Second;if(!native.SequenceEqual(requests))throw new InvalidDataException("Village sound enqueues differ from the original.");
   result.Add(new{Scene=spec.Item1,Frames=spec.Item3,InitialProgram=initial[0x1303],InitialMusic=initial[0x1306],RetainedMusic=initial[0x1307],Cues=cues,Requests=requests,TerminalMemoryExact=exact});
  }
  File.WriteAllText(Path.Combine(output,"source-audio.json"),JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true}));return result;
 }
}
