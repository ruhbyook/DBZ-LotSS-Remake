using DbzLotss.RemakeGame;
using DbzLotss.RemakeCore.Content.Effects;
using Cpu=DbzLotss.RemakeDataCompiler.TitleReference.OriginalFieldSourceCpu;
namespace DbzLotss.RemakeDataCompiler;

public static class PcGokuShipVisualReference
{
    public static byte[] Ship(OriginalEffectData source,int window,int farY)
    {
        var m=new EffectVmMemory(new byte[0x20000]);
        for(var i=0;i<128;i++)m.WriteByte(0x401+i*4,240);
        m.WriteByte(0x122C,window);m.WriteWord(0x124C,farY);
        Cpu.Run(source,m,0x04C8AF,maxInstructions:100000);
        var loader=new OriginalGraphicsResourceLoader(source,m);loader.LoadPlanar(0x13AE64,0x9000);
        var vram=new byte[65536];m.Bytes.Slice(0x9000,m.ReadWord(0x89)).CopyTo(vram);
        var palette=new byte[512];for(var i=0;i<64;i++)palette[256+i]=source.ReadByte(0x13E461+i);
        var oam=new byte[544];m.Bytes.Slice(0x400,512).CopyTo(oam);m.Bytes.Slice(0x600,32).CopyTo(oam.AsMemory(512));
        return OriginalSpriteLayerRenderer.Render(new OriginalVideoMemory(vram,palette,oam));
    }
    public static (int X,int Y,int Pose)[] Exit(OriginalEffectData source,int clock)
    {
        var m=new EffectVmMemory(new byte[0x20000]);m.WriteWord(0x1A2,336);m.WriteWord(0x1A4,896);
        var route=new OriginalPlayerRoute(source,m,4);var result=new List<(int,int,int)>();
        for(var frame=0;frame<83;frame++)
        {m.WriteByte(0x4F,clock+frame);route.Advance();result.Add((m.ReadWord(0x1A2),m.ReadWord(0x1A4),m.ReadByte(0x1E3)));}
        return result.ToArray();
    }
}
