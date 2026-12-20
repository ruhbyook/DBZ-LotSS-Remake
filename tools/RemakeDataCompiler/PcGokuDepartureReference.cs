using DbzLotss.RemakeRuntime;
using System.Text.Json;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using Cpu=DbzLotss.RemakeDataCompiler.TitleReference.OriginalFieldSourceCpu;
namespace DbzLotss.RemakeDataCompiler;

// Offline bounded source initializer and complete Mode1/window comparison.
// This type is never included in the independent PC game's dependency graph.
public static class PcGokuDepartureReference
{
    internal sealed class Scene
    {
        internal readonly OriginalEffectData Source;
        internal readonly EffectVmMemory Memory=new(new byte[0x20000]);
        internal readonly OriginalVideoMemory Video=new();
        internal readonly byte[] Registers=new byte[64];
        private readonly OriginalFieldSourceBus bus;
        internal Scene(OriginalEffectData source)
        {
            Source=source;bus=new(source,Memory,Video);
            Memory.WriteByte(0x121F,21);Memory.WriteByte(0x1228,255);
            Memory.WriteByte(0x29,15);Memory.WriteByte(0x1229,1);
            Run(0x04D546);Run(0x048000);Run(0x04D602);
        }
        private void Port(int address,int value)
        {bus.Port(address,value);if(address is >=0x2100 and <0x2140)Registers[address-0x2100]=(byte)value;}
        private void Run(int pc)=>Cpu.Run(Source,Memory,pc,maxInstructions:2000000,ppuWrite:Port,serviceCall:bus.Resource,
            executeResourceLists:true,executePaletteResources:true,captureNmiRegister:true,
            ioRead:a=>a==0x2140?0x84:a==0x213D?180:null);
        internal void Advance(int frame)
        {
            Memory.WriteWord(0x4F,frame);Memory.WriteWord(0x55,0);
            Run(0x048000);Run(0x04D60B);Run(0x04D602);
            for(var at=Memory.ReadWord(0x55);at<512;at+=4)Memory.WriteByte(0x401+at,240);
            bus.Resource(0x008324);
        }
        internal byte[] GroundPixels()
        {
            var view=new OriginalVideoMemory(Video.Vram.Span,Memory.Bytes.Span.Slice(0x200,512),Memory.Bytes.Span.Slice(0x400,544));
            var result=new byte[512*256*4];
            foreach(var start in new[]{0,224})
            {
                var layers=Enumerable.Range(0,3).Select(i=>new OriginalMode0Layer(Registers[7+i],
                    (byte)(Registers[11+i/2]>>((i%2)*4)&7),0,(ushort)(i==1?(start-1)&65535:0))).ToArray();
                var pixels=OriginalTiledBackgroundRenderer.Render(view,layers,2,Registers[1],false,mode1:true,bg3Priority:true);
                for(var y=0;y<Math.Min(224,256-start);y++)pixels.AsSpan(y*256*4,256*4).CopyTo(result.AsSpan((y+start)*512*4,256*4));
            }
            return result;
        }
        internal void StartFlight()
        {Memory.WriteByte(0x122C,48);Memory.WriteByte(0x1221,0);Memory.WriteWord(0x10002,Memory.ReadWord(0x282));}
        internal void BlendSpace()=>Run(0x04BAF9);
        internal (byte[] Pixels,byte[] Priority) SpacePlane(int selected)
        {
            if(selected is <0 or >1||(Registers[7+selected]&3)!=0)throw new InvalidDataException("Unexpected Goku star map dimensions.");
            var view=new OriginalVideoMemory(Video.Vram.Span,Memory.Bytes.Span.Slice(0x200,512),Memory.Bytes.Span.Slice(0x400,544));
            var result=new byte[256*256*4];var priority=new byte[256*256];
            foreach(var start in new[]{0,224})
            {
                var layers=Enumerable.Range(0,3).Select(i=>new OriginalMode0Layer(Registers[7+i],
                    (byte)(Registers[11+i/2]>>((i%2)*4)&7),0,(ushort)(i==selected?(start-1)&65535:0))).ToArray();
                var pixels=OriginalTiledBackgroundRenderer.Render(view,layers,(byte)(1<<selected),Registers[1],false,mode1:true,bg3Priority:true);
                pixels.AsSpan(0,Math.Min(224,256-start)*256*4).CopyTo(result.AsSpan(start*256*4));
            }
            for(var y=0;y<256;y++)for(var x=0;x<256;x++)
            {
                var index=y*256+x;if(result[index*4+3]==0)continue;
                var at=(Registers[7+selected]>>2)*2048+(y/8*32+x/8)*2;
                var word=Video.Vram.Span[at]|Video.Vram.Span[at+1]<<8;
                priority[index]=(byte)(selected==0?((word&0x2000)!=0?8:5):((word&0x2000)!=0?7:4));
            }
            return(result,priority);
        }
        internal void BlendGround()
        {
            // D63F retains the sky colour; C91E approaches it one step per
            // late-ascent picture. The original blue channel clamps directly.
            if(!blendStarted){Memory.WriteWord(0x10002,Memory.ReadWord(0x282));blendStarted=true;}
            Run(0x04C91E);
        }
        private bool blendStarted;
        internal byte[] OverlayPriority()
        {
            var pixels=Render(true);var priority=new byte[256*224];
            var view=new OriginalVideoMemory(Video.Vram.Span,Memory.Bytes.Span.Slice(0x200,512),Memory.Bytes.Span.Slice(0x400,544));
            var layers=Enumerable.Range(0,3).Select(i=>new OriginalMode0Layer(Registers[7+i],(byte)(Registers[11+i/2]>>((i%2)*4)&7))).ToArray();
            var opaque=OriginalTiledBackgroundRenderer.Render(view,layers,4,Registers[1],false,mode1:true,bg3Priority:true);
            for(var y=0;y<224;y++)for(var x=0;x<256;x++)
            {
                var i=y*256+x;if(pixels[i*4+3]==0||opaque[i*4+3]==0)continue;
                var at=((Registers[9]>>2)*2048)+(((y+1)/8*32+x/8)*2);
                var word=Video.Vram.Span[at]|Video.Vram.Span[at+1]<<8;priority[i]=(byte)((word&0x2000)!=0?10:1);
            }
            return priority;
        }
        internal byte[] Render(bool overlay=false)
        {
            var m=Memory;var r=Registers;
            var layers=Enumerable.Range(0,3).Select(i=>new OriginalMode0Layer(r[7+i],
                (byte)(r[11+i/2]>>((i%2)*4)&7),(ushort)m.ReadWord(i==0?0x1210:i==1?0x124A:0x124E),
                (ushort)m.ReadWord(i==0?0x1214:i==1?0x124C:0x1250),(r[5]&(16<<i))!=0)).ToArray();
            var view=new OriginalVideoMemory(Video.Vram.Span,m.Bytes.Span.Slice(0x200,512),m.Bytes.Span.Slice(0x400,544));
            byte left=r[0x26],right=r[0x27];
            var dma=new OriginalDmaTransfers(address=>(byte)m.ReadByte(address-0x7E0000),(address,value)=>
            {if(address==0x2126)left=value;else if(address==0x2127)right=value;else throw new InvalidDataException("Unexpected Goku window port.");},_=>{});
            var config=bus.CaptureDma();for(var i=0;i<config.Length;i++)dma.WriteRegister((ushort)(0x4300+i),config[i]);
            dma.WriteRegister(0x420C,Video.HdmaEnable);dma.ResetHdmaFrame();dma.InitializeHdma();
            var variants=new Dictionary<byte,byte[]>();var composed=new byte[256*224*4];
            for(var y=0;y<224;y++)
            {
                dma.RunHdmaLine();
                for(var x=0;x<256;x++)
                {
                    var mask=overlay?(byte)4:(byte)(r[0x2C]&23);
                    for(var layer=0;layer<3;layer++)
                    {
                        var selection=(byte)((r[0x23+layer/2]>>((layer&1)*4))&15);
                        if((r[0x2E]&(1<<layer))!=0&&OriginalLayerWindow.Masked(x,selection,0,left,right))mask&=(byte)~(1<<layer);
                    }
                    if(overlay&&(mask&4)==0)continue;
                    if(!variants.TryGetValue(mask,out var pixels))
                        variants[mask]=pixels=OriginalTiledBackgroundRenderer.Render(view,layers,mask,r[1],true,mode1:true,bg3Priority:(r[5]&8)!=0);
                    pixels.AsSpan((y*256+x)*4,4).CopyTo(composed.AsSpan((y*256+x)*4,4));
                }
            }
            return composed;
        }
    }
    public static void Observe(string rom,string output)
    {
        Directory.CreateDirectory(output);var s=new Scene(new(File.ReadAllBytes(rom)));
        File.WriteAllBytes(Path.Combine(output,"frame-overlay.rgba"),s.Render(true));
        File.WriteAllBytes(Path.Combine(output,"source.rgba"),s.Render());
        File.WriteAllBytes(Path.Combine(output,"wram.bin"),s.Memory.Bytes.ToArray());
        File.WriteAllText(Path.Combine(output,"state.json"),JsonSerializer.Serialize(new{Registers=s.Registers,Window=s.Memory.ReadByte(0x122C)}));
    }
    public static object VerifyFrames(string rom,PcContent content,string output)
    {
        Directory.CreateDirectory(output);var source=new Scene(new(File.ReadAllBytes(rom)));
        source.Memory.WriteByte(0x122C,48);source.Memory.WriteByte(0x1221,0);
        source.Memory.WriteWord(0x10002,source.Memory.ReadWord(0x282));
        var game=PcSession.New(content,skipOpening:true);game.State.TestAssisted=true;
        var motion=new PcShipMotionState();game.State.Story=new(){Stage=PcStoryStage.NamekGokuShip,
            GokuShip=new(){Phase=PcGokuShipPhase.CinematicLaunch,Motion=motion}};
        var initialCgram=source.Memory.Bytes.Span.Slice(0x200,512).ToArray();
        long pixels=0;var frames=0;var pictures=0;
        for(var frame=0;frame<417;frame++)
        {
            source.Advance(frame);motion.Advance(false,frame);
            if(motion.Stage!=source.Memory.ReadByte(0x1221)||motion.Window!=source.Memory.ReadByte(0x122C)||
               motion.FarX!=source.Memory.ReadWord(0x124A)||motion.FarY!=source.Memory.ReadWord(0x124C)||
               motion.NearX!=source.Memory.ReadWord(0x1210)||motion.NearY!=source.Memory.ReadWord(0x1214))
                throw new InvalidDataException($"Source Goku scroll differs at{frame}.");
            var actual=PcGokuShipRenderer.Render(game);var expected=source.Render();
            if(!actual.SequenceEqual(expected))
            {
                File.WriteAllBytes(Path.Combine(output,$"different-{frame}-actual.rgba"),actual);
                File.WriteAllBytes(Path.Combine(output,$"different-{frame}-source.rgba"),expected);
                File.WriteAllBytes(Path.Combine(output,"different-initial-cgram.bin"),initialCgram);
                File.WriteAllBytes(Path.Combine(output,"different-cgram.bin"),source.Memory.Bytes.Span.Slice(0x200,512).ToArray());
                File.WriteAllBytes(Path.Combine(output,"different-vram.bin"),source.Video.Vram.ToArray());
                var viewImage=content.Image(content.Data.GokuShip.ViewportImage!);var ground=content.Image(content.Data.GokuShip.DepartureGround);
                var q=146*256+109;var world=((146+1+motion.FarY)%256)*512+(109+motion.FarX)%512;
                var shadow=content.Image(content.Data.GokuShip.ShadowImage!);
                File.WriteAllText(Path.Combine(output,"different-state.json"),JsonSerializer.Serialize(new{motion.Stage,motion.Window,motion.FarY,motion.FarX,
                    ViewAlpha=content.Pixels(viewImage.Id)[q*4+3],ViewPriority=viewImage.Priority?[q],GroundPriority=ground.Priority?[world],
                    ShadowPriorities=shadow.Priority?.Distinct().ToArray(),Oam=source.Memory.Bytes.Span.Slice(0x400,source.Memory.ReadWord(0x55)).ToArray(),
                    WindowTable=source.Memory.Bytes.Span.Slice(0x7000,32).ToArray()}));
                var differences=Enumerable.Range(0,256*224).Count(i=>!actual.AsSpan(i*4,4).SequenceEqual(expected.AsSpan(i*4,4)));
                throw new InvalidDataException($"Goku scene frame{frame} differs at{differences} pixels.");
            }
            pixels+=256*224;frames++;
            if(frame is 0 or 31 or 95 or 96 or 160 or 256 or 416)
            {File.WriteAllBytes(Path.Combine(output,$"matched-{frame}.rgba"),actual);pictures++;}
        }
        return new{Passed=true,Frames=frames,SourcePixels=pixels,Pictures=pictures,CompleteSceneFrames=true,
            TestAssisted=true,EarnedCampaignEvidence=false,ReferenceCpuExecuted=true,RuntimeCpuExecuted=false};
    }

}
