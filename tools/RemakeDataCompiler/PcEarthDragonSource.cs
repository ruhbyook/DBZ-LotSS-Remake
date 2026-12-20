using System.Text.Json;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using Cpu=DbzLotss.RemakeDataCompiler.TitleReference.OriginalFieldSourceCpu;
namespace DbzLotss.RemakeDataCompiler;
public static class PcEarthDragonSource
{
 public static object Observe(string rom,string output)
 {
  Directory.CreateDirectory(output);var source=new OriginalEffectData(File.ReadAllBytes(rom));var m=new EffectVmMemory(new byte[0x20000]);var v=new OriginalVideoMemory();var bus=new OriginalFieldSourceBus(source,m,v);var registers=new byte[64];var scrolls=new ushort[8];byte latch=0;
  void Port(int a,int b){bus.Port(a,b);if(a>=0x2100&&a<0x2140)registers[a-0x2100]=(byte)b;if(a>=0x210D&&a<=0x2114){scrolls[a-0x210D]=(ushort)(b<<8|latch);latch=(byte)b;}}
  int lastPc=0;void Run(int pc){try{Cpu.Run(source,m,pc,maxInstructions:2000000,ppuWrite:Port,serviceCall:bus.Resource,executeResourceLists:true,executePaletteResources:true,captureNmiRegister:true,ioRead:a=>a==0x2140?0x84:a==0x213D?180:null,onInstruction:(pc,a,x,y,p)=>lastPc=pc);}catch(Exception ex){throw new InvalidDataException($"Dragon source at {lastPc:X6},phase{m.ReadByte(0x1220)},message{m.ReadByte(0x71B):X2}: {ex.Message};ptr{m.ReadLong(0):X6},61={m.ReadByte(0x61)},script={m.ReadWord(0x723):X4},family={m.ReadByte(0x733)},offset={m.ReadByte(0x71D)}",ex);}}
  m.WriteByte(0x24,7);m.WriteByte(0x25,7);m.WriteByte(0x27,7);m.WriteByte(0x121F,8);m.WriteByte(0x1228,7);m.WriteByte(0x1229,1);m.WriteByte(0x1D2,2);m.WriteByte(0x1D3,9);m.WriteByte(0x1A0,7);m.WriteByte(0x1DB,3);m.WriteByte(0x29,15);m.WriteByte(0x1D0,2);
  new OriginalBattleVisualScript(source,m).InitializeFieldTable();Run(0x04B2A2);var frames=new List<object>();var gates=0;var gateAge=0;var beforeGate=false;
  for(var tick=0;tick<3000;tick++){
   bool gate=m.ReadByte(0x71B) is 0x82 or 0x83;
   if(gate&&!beforeGate){gates++;gateAge=0;}if(gate)gateAge++;var confirm=gate&&gateAge==65;
   m.WriteByte(0x29,m.ReadByte(0x29)&127);Port(0x2100,m.ReadByte(0x29));m.WriteWord(0x57,1);bus.Resource(0x008324);
   foreach(var(a,b) in new[]{(0x210F,0x33),(0x2110,0x35),(0x210D,0x37),(0x210E,0x39)}){Port(a,m.ReadByte(b));Port(a,m.ReadByte(b+1));}
   new OriginalFrameServices(source,m).SampleControllers(confirm?(ushort)128:(ushort)0,0);m.WriteWord(0x55,0);for(var i=0;i<5;i++)m.WriteByte(0x1223+i,source.ReadByte(0x009A72+i));for(var i=0;i<3;i++)m.WriteByte(0x1224+i,source.ReadByte(0x009A77+8*3+i));Run(0x009736);OriginalHide();
   var music=m.ReadByte(0x1306);foreach(var w in new OriginalFrameServices(source,m).ExecuteSoundCommands(_=>true))Port(w.Register,w.Value);
   m.WriteWord(0x4F,m.ReadWord(0x4F)+1);m.WriteWord(0x51,m.ReadWord(0x51)+1);m.WriteWord(0x57,0);
   var layers=Enumerable.Range(0,4).Select(i=>new OriginalMode0Layer(registers[7+i],(byte)(registers[11+i/2]>>((i%2)*4)&7),scrolls[i*2],scrolls[i*2+1])).ToArray();
   byte[] Image(byte enabled)=>OriginalTiledBackgroundRenderer.Render(v,layers.Take(3).ToArray(),enabled,registers[1],true,mode1:(registers[5]&7)==1,bg3Priority:(registers[5]&8)!=0,renderHeight:239);
   var mask=registers[0x2C];var pixels=Image(mask);
   if(v.HdmaEnable!=0||(registers[0x2E]&mask)!=0){
    if(v.HdmaEnable is not(0 or 16))throw new NotSupportedException("Unmapped dragon raster channels.");
    byte left=registers[0x26],right=registers[0x27];
    var dma=new OriginalDmaTransfers(a=>a>=0x7E0000&&a<0x800000?(byte)m.ReadByte(a-0x7E0000):source.ReadByte(a),(port,value)=>{if(port==0x2126)left=value;else if(port==0x2127)right=value;else throw new NotSupportedException($"Unknown dragon raster register {port:X4}.");},_=>{});
    var config=bus.CaptureDma();for(var i=0;i<config.Length;i++)dma.WriteRegister((ushort)(0x4300+i),config[i]);dma.WriteRegister(0x420C,v.HdmaEnable);dma.ResetHdmaFrame();dma.InitializeHdma();
    var images=new Dictionary<byte,byte[]>{{mask,pixels}};var composed=new byte[pixels.Length];
    for(var y=0;y<239;y++){dma.RunHdmaLine();for(var x=0;x<256;x++){
     var enabled=mask;for(var layer=0;layer<5;layer++){
      if((enabled&registers[0x2E]&(1<<layer))==0)continue;
      var selection=(byte)(registers[0x23+layer/2]>>((layer%2)*4)&15);var logic=(byte)(registers[layer==4?0x2B:0x2A]>>(layer==4?0:layer*2)&3);
      if(OriginalLayerWindow.Masked(x,selection,logic,left,right,registers[0x28],registers[0x29]))enabled&=(byte)~(1<<layer);
     }
     if(!images.TryGetValue(enabled,out var picture))images[enabled]=picture=Image(enabled);var at=(y*256+x)*4;picture.AsSpan(at,4).CopyTo(composed.AsSpan(at,4));
    }}pixels=composed;
   }
   var bright=registers[0]>=128?0:registers[0]&15;for(var i=0;i<pixels.Length;i++)if((i&3)!=3)pixels[i]=(byte)(pixels[i]*bright/15);
   File.WriteAllBytes(Path.Combine(output,$"frame-{tick:D4}.rgba"),pixels);frames.Add(new{Tick=tick,Gate=gate,GateAge=gateAge,Confirm=confirm,Music=music,Phase=m.ReadByte(0x1220),Subphase=m.ReadByte(0x1221),Message=m.ReadByte(0x71B),Mode=registers[5],Screen=registers[0x2C],Hdma=v.HdmaEnable,WindowMask=registers[0x2E],Scene=m.ReadByte(0x24),Timer=m.ReadByte(0x122C)});
   beforeGate=gate&&!confirm;if(m.ReadByte(0x24)!=7)break;
  }
  File.WriteAllText(Path.Combine(output,"frames.json"),JsonSerializer.Serialize(frames,new JsonSerializerOptions{WriteIndented=true}));return new{Passed=m.ReadByte(0x24)==8&&m.ReadByte(0x1228)==9,Frames=frames.Count,Gates=gates,NextScene=m.ReadByte(0x24),NextCaption=m.ReadByte(0x1228)};
  void OriginalHide(){var end=m.ReadWord(0x55);for(var i=end;i<512;i+=4)m.WriteByte(0x401+i,0xF0);}
 }
}
