using OriginalFieldSourceCpu = DbzLotss.RemakeDataCompiler.TitleReference.OriginalFieldSourceCpu;
using OriginalFieldSourceCpuState = DbzLotss.RemakeDataCompiler.TitleReference.OriginalFieldSourceCpuState;
using System.Security.Cryptography;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;

// Developer-only source oracle. It emits resolved textures, matrices, clocks
// and sample boundaries, never instructions, CPU state or WRAM into the pack.
internal sealed class PcTitleSequenceSource
{
    internal readonly OriginalEffectData Source;
    internal readonly EffectVmMemory Memory;
    internal readonly OriginalVideoMemory Video;
    internal OriginalFieldSourceCpuState Cpu;
    private readonly OriginalFieldSourceBus bus;
    private readonly Registers registers;
    private int reads;private bool padRead;private readonly List<int> projects=[];
    internal PcTitleSequenceSource(OriginalEffectData source)
    {
        Source=source;Memory=new(new byte[0x20000]);Video=new();Memory.WriteByte(0x24,0x87);Memory.WriteByte(0x29,0x8F);
        Cpu=new(0x9DA0,0,0,0,0x20,0,[0x809F],0,0,0,0,0);bus=new(source,Memory,Video);registers=new();
    }
    private PcTitleSequenceSource(PcTitleSequenceSource previous)
    {
        Source=previous.Source;Memory=new(previous.Memory.Bytes.Span);Video=new(previous.Video.Vram.Span,previous.Video.Cgram.Span,previous.Video.Oam.Span){HdmaEnable=previous.Video.HdmaEnable};Video.SetVramAddress(previous.Video.VramWordAddress,previous.Video.VramControl);Video.OamPorts.Restore(previous.Video.OamPorts.State);
        Cpu=previous.Cpu with{Stack=previous.Cpu.Stack.ToArray()};bus=new(Source,Memory,Video,previous.bus.CaptureDma(),previous.bus.CgramAddress);registers=previous.registers.Copy();
    }
    internal PcTitleSequenceSource Copy()=>new(this);
    internal Action<int,int,int>? AudioWrite;
    internal sealed record Step(bool Interval,bool Input,int[] Projects,bool Flat,bool Restart);
    internal Step Advance(ushort held=0,bool stopAtFlat=false,bool stopAtRestart=false,bool stopAtStart=false,bool stopAtFlatExit=false,bool stopAtMenu=false)
    {
        reads=0;padRead=false;projects.Clear();bus.Writes.Clear();var instructionPc=Cpu.ProgramCounter;
        OriginalFieldSourceCpu.Run(Source,Memory,Cpu.ProgramCounter,initialState:Cpu,captureState:value=>Cpu=value,maxInstructions:2000000,
            captureNmiRegister:true,captureCpuIoRegisters:true,arithmeticOverflow:true,zeroDirectPageStack:true,captureMode7Arithmetic:true,
            serviceCall:target=>target==0x04844A||bus.Resource(target),
            onWramWrite:(pc,address,value)=>{if(address is >=0x1300 and <0x1320)AudioWrite?.Invoke(pc,address,value);},
            ppuWrite:(address,value)=>{if(address is >=0x2140 and <=0x2143)AudioWrite?.Invoke(instructionPc,address,value);bus.Port(address,value);registers.Port(address,(byte)value,Memory);},
            onInstruction:(pc,_,_,_,_)=>{instructionPc=pc;if(pc==0x00ABB5)projects.Add(Memory.ReadWord(0x73));},
            ioRead:address=>address==0x4212?(reads++&1)==0?0:128:address==0x4218?ReadPad():address==0x421A?0:address==0x2140?0x83:null,
            shouldStop:pc=>stopAtFlat&&pc==0xA36D&&Memory.ReadWord(0x73)==512 || stopAtRestart&&pc==0x9DA0 || stopAtStart&&pc==0xA153 || stopAtFlatExit&&pc==0xA394&&Memory.ReadWord(0x73)==1 || stopAtMenu&&pc==0xA9C1 || reads>=2&&pc==0xA956);
        if(reads is not(0 or 2 or 3))throw new InvalidDataException("Title oracle crossed more than one source interval.");
        return new(reads!=0,padRead,projects.ToArray(),Cpu.ProgramCounter==0xA36D&&Memory.ReadWord(0x73)==512,Cpu.ProgramCounter==0x9DA0);
        int ReadPad(){padRead=true;return held;}
    }
    internal PcTitleSequenceFrame Frame(Step step,bool cold,Func<byte[],int> vram,Func<byte[],int> palette,Func<byte[],int> objects,Func<byte[],int> mode1)
    {
        var r=registers.Bytes;var displayScrolls=registers.Scrolls;var mode=(byte)(r[5]&7);var level=r[0]>=128?(byte)0:(byte)(r[0]&15);
        // Blank DMA intervals can precede their final mode setup; no unknown
        // mode is ever rendered while blank, so retain a resolved Mode7 row.
        if(level==0&&mode is not(0 or 1 or 7))mode=7;
        if(mode is not(0 or 1 or 7))throw new NotSupportedException("Unqualified title display mode "+mode);
        var layers=Enumerable.Range(0,4).Select(i=>new EffectMode0Layer(r[7+i],(byte)(r[11+i/2]>>((i%2)*4)&7),displayScrolls[i*2],displayScrolls[i*2+1],(r[5]&(16<<i))!=0)).ToArray();
        var screen=(byte)(r[0x2C]&(mode==7?17:mode==1?23:31));
        var f=new PcTitleSequenceFrame{Vram=vram(Video.Vram.ToArray()),Palette=palette(Video.Cgram.ToArray()),Objects=objects(Video.Oam.ToArray()),Mode=mode,Screen=screen,ObjectSelection=r[1],Brightness=level,Layers=layers,View=registers.View,
            InputBoundary=step.Input,PrimaryEnabled=Memory.ReadByte(0xD91)<128,SourceCounter=Memory.ReadWord(0x73),ParticleProjects=step.Projects,NativeParticles=cold&&mode==7&&(screen&16)!=0};
        if(mode==7&&Video.HdmaEnable==3)
        {
            var visible=registers.DisplayedMemory??Memory;f.ScaleRows=Enumerable.Range(0,239).Select(i=>(ushort)visible.ReadWord(0x9000+i*2)).ToArray();
        }
        else if(mode==7&&Video.HdmaEnable!=0&&level!=0)throw new NotSupportedException("Unqualified title perspective owner.");
        // AD9E changes Mode0 math only after the displayed actor frame;
        // mirror the typed SceneFirstFrame oracle's next-frame handoff.
        var mathRegisters=mode==0?registers.DisplayedRegisters??r:r;
        var math=(byte)(mathRegisters[0x31]&63);var amount=mathRegisters[0x32]&31;
        if(mode!=7&&math!=0&&amount!=0)
        {
            if((mathRegisters[0x31]&64)!=0||(mathRegisters[0x32]&224)!=224)throw new NotSupportedException("Unqualified title fixed colour.");
            if((mathRegisters[0x31]&128)!=0){f.FixedSubtract=amount;f.FixedSubtractLayers=math;}else{f.FixedAdd=amount;f.FixedAddLayers=math;}
        }
        var image=Reference(f);if(mode==1)f.Mode1Transition=mode1(image);f.ExpectedPixelsSha256=Convert.ToHexString(SHA256.HashData(image));return f;
    }
    private byte[] Reference(PcTitleSequenceFrame f)
    {
        if(f.Brightness==0){var black=new byte[256*239*4];for(int i=3;i<black.Length;i+=4)black[i]=255;return black;}
        byte[] pixels;
        if(f.Mode==7)
        {
            OriginalMode7View View(int row){var v=f.View;return new(f.ScaleRows?[row]??v.A,v.B,v.C,f.ScaleRows?[row]??v.D,v.CenterX,v.CenterY,v.ScrollX,v.ScrollY,v.Repeat,v.HorizontalFlip,v.VerticalFlip);}
            pixels=OriginalMode7Renderer.RenderRaster(Video,View,(f.Screen&16)!=0,f.ObjectSelection,(f.Screen&1)!=0,renderHeight:239);
        }
        else
        {
            var layers=f.Layers.Take(f.Mode==1?3:4).Select(l=>new OriginalMode0Layer(l.Screen,l.TileBase,l.ScrollX,l.ScrollY,l.LargeTiles)).ToArray();
            pixels=OriginalTiledBackgroundRenderer.Render(Video,layers,f.Screen,f.ObjectSelection,true,mode1:f.Mode==1,bg3Priority:(registers.Bytes[5]&8)!=0,mosaic:registers.Bytes[6],renderHeight:239,
                fixedSubtract:f.FixedSubtract,fixedSubtractLayers:f.FixedSubtractLayers,fixedAdd:f.FixedAdd,fixedAddLayers:f.FixedAddLayers);
        }
        if(f.Brightness!=15)for(int i=0;i<pixels.Length;i++)if((i&3)!=3)pixels[i]=(byte)(pixels[i]*f.Brightness/15);return pixels;
    }
    private sealed class Registers
    {
        internal byte[] Bytes=new byte[64];internal ushort[] Scrolls=new ushort[8];internal EffectMode7View View=new(256,0,0,256,128,120);
        private byte mode7Latch,scrollLatch;internal EffectVmMemory? DisplayedMemory;internal byte[]? DisplayedRegisters;internal ushort[]? DisplayedScrolls;
        internal Registers Copy()=>new(){Bytes=Bytes.ToArray(),Scrolls=Scrolls.ToArray(),View=View,mode7Latch=mode7Latch,scrollLatch=scrollLatch,DisplayedMemory=DisplayedMemory is null?null:new(DisplayedMemory.Bytes.Span),DisplayedRegisters=DisplayedRegisters?.ToArray(),DisplayedScrolls=DisplayedScrolls?.ToArray()};
        internal void Port(int address,byte value,EffectVmMemory memory)
        {
            if(address is >=0x2100 and <0x2140)Bytes[address-0x2100]=value;
            if(address==0x2100&&value<128){DisplayedMemory=new(memory.Bytes.Span);DisplayedRegisters=Bytes.ToArray();DisplayedScrolls=Scrolls.ToArray();}
            if(address is >=0x210D and <=0x2114){int i=address-0x210D;Scrolls[i]=(ushort)(value<<8|(i%2==0?(scrollLatch&~7)|(Scrolls[i]>>8&7):scrollLatch));scrollLatch=value;}
            // 00:A90D/A90F writes M7SEL80: outside-map pixels are transparent,
            // not wrapped. Preserve both flip bits if a source write changes.
            if(address==0x211A){View=View with{Repeat=(byte)(value>>6),HorizontalFlip=(value&1)!=0,VerticalFlip=(value&2)!=0};return;}
            if(address is not(0x210D or 0x210E or >=0x211B and <=0x2120))return;
            var word=(ushort)(mode7Latch|value<<8);mode7Latch=value;
            View=address switch{0x210D=>View with{ScrollX=word},0x210E=>View with{ScrollY=word},0x211B=>View with{A=word},0x211C=>View with{B=word},0x211D=>View with{C=word},0x211E=>View with{D=word},0x211F=>View with{CenterX=word},0x2120=>View with{CenterY=word},_=>View};
        }
    }
}
