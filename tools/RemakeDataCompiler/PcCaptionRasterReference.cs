// SPDX-License-Identifier: GPL-3.0-only
// Offline direct 2bpp/raster comparison,not part of the PC player.
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
namespace DbzLotss.RemakeDataCompiler;
public sealed class PcCaptionRasterReference
{
    public EffectVmMemory Memory { get; }=new(new byte[0x20000]);
    private readonly byte[] font;private readonly byte[][] palettes=new byte[239][];private readonly PcCaptionMessageReference messages;
    private byte[] displayed=new byte[2048];private bool pending;private int suspended;
    public PcCaptionRasterReference(byte[] rom)
    {
        var source=new OriginalEffectData(rom);Memory.WriteByte(0x1D0,2);Memory.WriteByte(0x25,7);var setup=new OriginalOpeningHdma(source,Memory).Initialize();
        var temporary=new EffectVmMemory(new byte[0x20000]);new OriginalGraphicsResourceLoader(source,temporary).LoadPlanar(0x088000,0x9000);font=temporary.Bytes.Slice(0x9000,temporary.ReadWord(0x89)).ToArray();
        var palette=new byte[512];for(var i=0;i<64;i++)palette[i]=source.ReadByte(0x08DD44+i);var colorAddress=0;var low=0;var high=false;var mode=7;var main=17;
        void Port(int a,byte v){switch(a){case 0x2105:mode=v;break;case 0x212C:main=v;break;case 0x2121:colorAddress=v*2;high=false;break;case 0x2122:if(!high)low=v;else{palette[colorAddress&510]=(byte)low;palette[colorAddress|1]=(byte)(v&127);}colorAddress=(colorAddress+1)&511;high=!high;break;default:throw new InvalidDataException("Unmapped caption reference port.");}}
        var dma=new OriginalDmaTransfers(a=>(byte)Memory.ReadByte(a-0x7E0000),Port,_=>{});foreach(var w in setup)if(!dma.WriteRegister((ushort)w.Register,w.Value))Port(w.Register,w.Value);dma.WriteRegister(0x420C,240);dma.ResetHdmaFrame();dma.InitializeHdma();
        for(var row=0;row<239;row++){dma.RunHdmaLine();if(mode!=(row<159?7:9)||main!=(row<159?17:20))throw new InvalidDataException("Reference caption row range.");palettes[row]=palette.ToArray();}
        var script=new OriginalBattleVisualScript(source,Memory);script.InitializeFieldTable();script.Start(47);messages=new(source,Memory);
    }
    public void Tick(int clock,bool confirm,bool frozen=false)
    {
        if(pending)displayed=Memory.Bytes.Slice(0x3000,2048).ToArray();pending=false;
        Memory.WriteWord(0x4F,clock);Memory.WriteByte(0x47,confirm?128:0);Memory.WriteByte(0x48,0);Memory.WriteByte(0x800,0);
        if(frozen){if(suspended==0){suspended=Memory.ReadByte(0x71B);Memory.WriteByte(0x71B,0);}return;}
        if(suspended!=0){Memory.WriteByte(0x71B,suspended);suspended=0;}
        messages.ExecuteTick();pending=messages.LastHudUpload is not null;
    }
    public byte[] Render(int backdrop)
    {
        var result=new byte[256*239*4];for(var y=159;y<239;y++)for(var x=0;x<256;x++)
        {
            var bx=x&255;var by=(y+1)&255;var cell=((by>>3)*32+(bx>>3))*2;var word=displayed[cell]|displayed[cell+1]<<8;var line=(by&7)^((word&32768)!=0?7:0);var bit=(bx&7)^((word&16384)!=0?0:7);var a=(word&1023)*16+line*2;
            var color=(font[a]>>bit&1)|(font[a+1]>>bit&1)<<1;if(color!=0)color+=(word>>10&7)*4;var p=palettes[y];var rgb=color==0?backdrop:p[color*2]|p[color*2+1]<<8;var at=(y*256+x)*4;for(var c=0;c<3;c++){var v=(rgb>>(c*5))&31;result[at+c]=(byte)(v<<3|v>>2);}result[at+3]=255;
        }
        return result;
    }
}
