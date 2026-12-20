using System.Text.Json;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
using Cpu=DbzLotss.RemakeDataCompiler.TitleReference.OriginalFieldSourceCpu;
namespace DbzLotss.RemakeDataCompiler;
public static class PcNamekShipReference
{
 public static object Observe(string rom,string output,string? content=null)
 {
  Directory.CreateDirectory(output);var source=new OriginalEffectData(File.ReadAllBytes(rom));var m=new EffectVmMemory(new byte[0x20000]);var v=new OriginalVideoMemory();var bus=new OriginalFieldSourceBus(source,m,v);var r=new byte[64];
  void Port(int a,int b){bus.Port(a,b);if(a>=0x2100&&a<0x2140)r[a-0x2100]=(byte)b;}
  void Run(int pc)=>Cpu.Run(source,m,pc,maxInstructions:2000000,ppuWrite:Port,serviceCall:bus.Resource,executeResourceLists:true,executePaletteResources:true,captureNmiRegister:true,ioRead:a=>a==0x2140?0x84:a==0x213D?180:null);
  m.WriteByte(0x121F,9);m.WriteByte(0x1228,12);m.WriteByte(0x29,15);m.WriteByte(0x1229,1);Run(0x04B906);m.WriteByte(0x122C,48);
  File.WriteAllBytes(Path.Combine(output,"initial-wram.bin"),m.Bytes.ToArray());File.WriteAllBytes(Path.Combine(output,"initial-vram.bin"),v.Vram.ToArray());File.WriteAllBytes(Path.Combine(output,"initial-cgram.bin"),v.Cgram.ToArray());File.WriteAllBytes(Path.Combine(output,"initial-registers.bin"),r);
  m.WriteWord(0x10002,m.ReadWord(0x282));var notes=new List<object>();using var pack=content is null?null:new PcContent(content);var game=pack is null?null:PcSession.New(pack,skipOpening:true);if(game is not null){game.State.Map=5;game.State.Story=new(){Stage=PcStoryStage.NamekJourney,Namek=new(){Motion=new()},Scene=new(){Kind=PcEarlySceneKind.NamekShipDeparture,Step=2}};}var mismatches=new List<object>();var motionChecks=0;var spriteChecks=0;
  for(var f=0;f<480;f++){
   m.WriteWord(0x4F,f);m.WriteWord(0x55,0);Run(0x04D60B);Run(0x04BA94);
   var end=m.ReadWord(0x55);for(var i=end;i<512;i+=4)m.WriteByte(0x401+i,240);
   bus.Resource(0x008324);
   var view=new OriginalVideoMemory(v.Vram.ToArray(),m.Bytes.Slice(0x200,512).ToArray(),m.Bytes.Slice(0x400,544).ToArray());
   var layers=Enumerable.Range(0,3).Select(i=>new OriginalMode0Layer(r[7+i],(byte)(r[11+i/2]>>((i%2)*4)&7),(ushort)m.ReadWord(i==0?0x1210:i==1?0x124A:0x124E),(ushort)m.ReadWord(i==0?0x1214:i==1?0x124C:0x1250))).ToArray();
   if(f==300){File.WriteAllBytes(Path.Combine(output,"space-near.rgba"),OriginalTiledBackgroundRenderer.Render(view,layers,1,r[1],false,mode1:true));File.WriteAllBytes(Path.Combine(output,"space-far.rgba"),OriginalTiledBackgroundRenderer.Render(view,layers,2,r[1],false,mode1:true));}
   var pixels=OriginalTiledBackgroundRenderer.Render(view,layers,(byte)(r[0x2C]&19),r[1],true,mode1:(r[5]&7)==1);
   if(game is not null){var d=game.State.Story!.Namek!.Motion!;d.Advance(false,f);if(d.Stage!=m.ReadByte(0x1221)||d.Window!=m.ReadByte(0x122C)||d.FarX!=m.ReadWord(0x124A)||d.FarY!=m.ReadWord(0x124C)||d.NearX!=m.ReadWord(0x1210)||d.NearY!=m.ReadWord(0x1214))throw new InvalidDataException($"Original ship motion differs at frame{f}.");motionChecks++;var expectedObjects=OriginalTiledBackgroundRenderer.Render(view,layers,16,r[1],false,mode1:true);if(!expectedObjects.SequenceEqual(PcNamekJourneyRenderer.RenderShip(game)))throw new InvalidDataException($"Original ship/shadow pixels differ at frame{f}.");spriteChecks++;var native=PcNamekJourneyRenderer.Render(game);var different=0;for(var i=0;i<pixels.Length;i+=4)if(!pixels.AsSpan(i,4).SequenceEqual(native.AsSpan(i,4)))different++;if(different>0)mismatches.Add(new{Frame=f,Pixels=different});if(f%32==0)File.WriteAllBytes(Path.Combine(output,$"native-{f:D3}.rgba"),native);}

   if(f==0)File.WriteAllBytes(Path.Combine(output,"ship.rgba"),OriginalTiledBackgroundRenderer.Render(view,layers,16,r[1],false,mode1:true));
   File.WriteAllBytes(Path.Combine(output,$"frame-{f:D3}.rgba"),pixels);notes.Add(new{Frame=f,Stage=m.ReadByte(0x1221),Window=m.ReadByte(0x122C),FarX=m.ReadWord(0x124A),FarY=m.ReadWord(0x124C),NearX=m.ReadWord(0x1210),NearY=m.ReadWord(0x1214),Registers=r.ToArray()});
   if(m.ReadByte(0x1220)!=0)break;
  }
  File.WriteAllText(Path.Combine(output,"frames.json"),JsonSerializer.Serialize(notes));var result=new{Passed=game is not null&&motionChecks==417&&spriteChecks==417,Scope="Original motion and OBJ ship/shadow pixels. Full backdrop differences are diagnostic; original palette,window and queued-upload composition is not fully reconstructed by this observer.",Frames=notes.Count,OriginalMotionFrames=motionChecks,ExactShipAndShadowFrames=spriteChecks,ExactRasterFrames=motionChecks-mismatches.Count,Mismatches=mismatches};File.WriteAllText(Path.Combine(output,"comparison.json"),JsonSerializer.Serialize(result));return result;
 }
}
