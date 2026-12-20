using System.Text.Json;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using Cpu=DbzLotss.RemakeDataCompiler.TitleReference.OriginalFieldSourceCpu;
namespace DbzLotss.RemakeDataCompiler;
public static class PcSaiyanArrivalSource
{
 public static object Observe(string rom,string output)
 {
  if(Directory.Exists(output))throw new IOException("Choose fresh source arrival output.");Directory.CreateDirectory(output);var source=new OriginalEffectData(File.ReadAllBytes(rom));var m=new EffectVmMemory(new byte[0x20000]);var v=new OriginalVideoMemory();var bus=new OriginalFieldSourceBus(source,m,v);var registers=new byte[64];var scrolls=new ushort[8];byte latch=0;var matrix=new ushort[8];byte matrixLatch=0;bool handoff=false;int fixedRgb=0;
  void Port(int a,int b){bus.Port(a,b);if(a==0x2132){for(var c=0;c<3;c++)if((b&(32<<c))!=0)fixedRgb=(fixedRgb&~(31<<(c*5)))|((b&31)<<(c*5));}if(a>=0x2100&&a<0x2140)registers[a-0x2100]=(byte)b;if(a>=0x210D&&a<=0x2114){scrolls[a-0x210D]=(ushort)(b<<8|latch);latch=(byte)b;}
   if(a is 0x210D or 0x210E or >=0x211B and <=0x2120){var i=a<0x211B?a-0x210D+6:a-0x211B;matrix[i]=(ushort)(b<<8|matrixLatch);matrixLatch=(byte)b;}
  }
  int lastPc=0;void Run(int pc){try{Cpu.Run(source,m,pc,maxInstructions:2000000,ppuWrite:Port,serviceCall:bus.Resource,executeResourceLists:true,executePaletteResources:true,captureNmiRegister:true,ioRead:a=>a==0x2140?0x84:a==0x213D?180:null,onInstruction:(pc,a,x,y,p)=>lastPc=pc,shouldStop:pc=>{if(pc!=0x03EB54)return false;handoff=true;return true;});}catch(Exception ex){throw new InvalidDataException($"Arrival source at {lastPc:X6},phase{m.ReadByte(0x1220)},message{m.ReadByte(0x71B):X2}: {ex.Message};ptr{m.ReadLong(0):X6},61={m.ReadByte(0x61)},script={m.ReadWord(0x723):X4},family={m.ReadByte(0x733)},offset={m.ReadByte(0x71D)}",ex);}}
  m.WriteByte(0x24,7);m.WriteByte(0x25,7);m.WriteByte(0x27,7);m.WriteByte(0x121F,6);m.WriteByte(0x1228,9);m.WriteByte(0x1229,1);m.WriteByte(0x1D2,2);m.WriteByte(0x1D3,9);m.WriteByte(0x1A0,7);m.WriteByte(0x1DB,3);m.WriteByte(0x29,15);m.WriteByte(0x1D0,2);m.WriteByte(0xB00,192);m.WriteByte(0xB01,57);m.WriteByte(0xB02,9);m.WriteWord(0xB03,150);m.WriteWord(0xB0A,150);m.WriteByte(0x1BB,1);
  new OriginalBattleVisualScript(source,m).InitializeFieldTable();Run(0x04AA32);var frames=new List<object>();var gates=0;var gateAge=0;var beforeGate=false;
  for(var tick=0;tick<8000;tick++){
   bool gate=m.ReadByte(0x71B) is 0x82 or 0x83;
   if(gate&&!beforeGate){gates++;gateAge=0;}if(gate)gateAge++;var idleLength=m.ReadByte(0x1220)==3?1024:64;var confirm=gate&&gateAge==idleLength*2+1;
   m.WriteByte(0x29,m.ReadByte(0x29)&127);Port(0x2100,m.ReadByte(0x29));m.WriteWord(0x57,1);bus.Resource(0x008324);
   foreach(var(a,b) in new[]{(0x210F,0x33),(0x2110,0x35),(0x210D,0x37),(0x210E,0x39)}){Port(a,m.ReadByte(b));Port(a,m.ReadByte(b+1));}
   new OriginalFrameServices(source,m).SampleControllers(confirm?(ushort)128:(ushort)0,0);m.WriteWord(0x55,0);for(var i=0;i<5;i++)m.WriteByte(0x1223+i,source.ReadByte(0x009A72+i));for(var i=0;i<3;i++)m.WriteByte(0x1224+i,source.ReadByte(0x009A77+6*3+i));Run(0x009736);OriginalHide();
   var music=m.ReadByte(0x1306);foreach(var w in new OriginalFrameServices(source,m).ExecuteSoundCommands(_=>true))Port(w.Register,w.Value);
   m.WriteWord(0x4F,m.ReadWord(0x4F)+1);m.WriteWord(0x51,m.ReadWord(0x51)+1);m.WriteWord(0x57,0);
   byte[] pixels;
   var mode=registers[5]&7;
   if(mode==7){
    if(v.HdmaEnable is not(0 or 0x3C)||(registers[0x2E]&registers[0x2C]&17)!=0)throw new NotSupportedException("Unknown arrival Mode7 raster/window profile.");
    var values=matrix.ToArray();var ml=matrixLatch;
    var dma=new OriginalDmaTransfers(a=>a>=0x7E0000&&a<0x800000?(byte)m.ReadByte(a-0x7E0000):source.ReadByte(a),(port,value)=>{
     if(port is not(0x210D or 0x210E or >=0x211B and <=0x2120))throw new NotSupportedException($"Unknown arrival matrix port {port:X4}");
     var i=port<0x211B?port-0x210D+6:port-0x211B;values[i]=(ushort)(value<<8|ml);ml=value;
    },_=>{});
    var cfg=bus.CaptureDma();for(var i=0;i<cfg.Length;i++)dma.WriteRegister((ushort)(0x4300+i),cfg[i]);dma.WriteRegister(0x420C,v.HdmaEnable);dma.ResetHdmaFrame();dma.InitializeHdma();
    OriginalMode7View View(int y){dma.RunHdmaLine();return new(values[0],values[1],values[2],values[3],values[4],values[5],values[6],values[7],(byte)(registers[0x1A]>>6),(registers[0x1A]&1)!=0,(registers[0x1A]&2)!=0);}
    pixels=OriginalMode7Renderer.RenderRaster(v,View,(registers[0x2C]&16)!=0,registers[1],(registers[0x2C]&1)!=0,renderHeight:239,registers:registers,fixedRgb:fixedRgb);
   }else{
    if(mode is not(0 or 1))throw new NotSupportedException($"Unknown arrival tiled mode{mode},HDMA{v.HdmaEnable:X2},TMW{registers[0x2E]:X2},tick{tick}.");
    var layers=Enumerable.Range(0,mode==0?4:3).Select(i=>new OriginalMode0Layer(registers[7+i],(byte)(registers[11+i/2]>>((i%2)*4)&7),scrolls[i*2],scrolls[i*2+1],(registers[5]&(16<<i))!=0)).ToArray();
   byte[] Image(byte enabled)=>OriginalTiledBackgroundRenderer.Render(v,layers,enabled,registers[1],true,mode1:(registers[5]&7)==1,bg3Priority:(registers[5]&8)!=0,renderHeight:239,mosaic:registers[6]);
   var mask=registers[0x2C];pixels=Image(mask);
   if(v.HdmaEnable!=0||(registers[0x2E]&mask)!=0){
    if(v.HdmaEnable is not(0 or 16))throw new NotSupportedException("Unknown arrival tiled raster channels.");
    byte left=registers[0x26],right=registers[0x27];
    var dma=new OriginalDmaTransfers(a=>a>=0x7E0000&&a<0x800000?(byte)m.ReadByte(a-0x7E0000):source.ReadByte(a),(port,value)=>{if(port==0x2126)left=value;else if(port==0x2127)right=value;else throw new NotSupportedException($"Unknown arrival raster register {port:X4}.");},_=>{});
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

   }
   var bright=registers[0]>=128?0:registers[0]&15;for(var i=0;i<pixels.Length;i++)if((i&3)!=3)pixels[i]=(byte)(pixels[i]*bright/15);
   File.WriteAllBytes(Path.Combine(output,$"frame-{tick:D4}.rgba"),pixels);frames.Add(new{Tick=tick,Gate=gate,GateAge=gateAge,Confirm=confirm,Music=music,Phase=m.ReadByte(0x1220),Subphase=m.ReadByte(0x1221),Message=m.ReadByte(0x71B),MessageId=m.ReadWord(0x72C),Mode=registers[5],Screen=registers[0x2C],Hdma=v.HdmaEnable,WindowMask=registers[0x2E],Mosaic=registers[6],ColorMath=registers[0x31],ColorSelection=registers[0x30],FixedRgb=fixedRgb,Scene=m.ReadByte(0x24),Timer=m.ReadByte(0x122C)});
   beforeGate=gate&&!confirm;if(handoff||m.ReadByte(0x24)!=7)break;
  }
  File.WriteAllText(Path.Combine(output,"frames.json"),JsonSerializer.Serialize(frames,new JsonSerializerOptions{WriteIndented=true}));return new{Passed=m.ReadByte(0x24)==6&&m.ReadByte(0x1220)==3&&m.ReadByte(0x1221)==64,NativeFieldRequest=m.ReadByte(0x24)==6,EarthPreparationExecuted=handoff,Frames=frames.Count,Gates=gates,NextScene=m.ReadByte(0x24),NextCaption=m.ReadByte(0x1228)};
  void OriginalHide(){var end=m.ReadWord(0x55);for(var i=end;i<512;i+=4)m.WriteByte(0x401+i,0xF0);}
 }
}
