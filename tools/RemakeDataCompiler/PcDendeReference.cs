using DbzLotss.RemakeGame;
using DbzLotss.RemakeCore.Content.Effects;
namespace DbzLotss.RemakeDataCompiler;
// Developer-only independent OAM writer/planar raster comparison. No CPU.
public static class PcDendeReference
{
    public static byte[] Raster(byte[] rom,int group,int pose,bool mirror=false,bool actor=false,int? streak=null,int family=1)
    {
        var source=new OriginalEffectData(rom);var m=new EffectVmMemory(new byte[0x20000]);var gfx=new OriginalFieldGraphics(source,false);gfx.LoadGroup((byte)family);gfx.LoadGroup((byte)group);m.WriteByte(0x1D2,family);m.WriteByte(0x1D3,group);gfx.LoadPalettes(m);
        var table=0x020000|source.ReadWord(actor?0x02806C+41*2:0x028000+family*2);var flags=mirror?64:0;
        if(streak is{} f){pose=source.ReadByte(0x0183B8+f);flags=source.ReadByte(0x0183A4+f);}
        m.WriteWord(0,source.ReadWord(table+pose*2));m.WriteByte(2,2);m.WriteByte(3,flags);m.WriteWord(0x0C,128);m.WriteWord(0x0A,112);var writer=new OriginalSpriteLayoutWriter(source,m);
        if(actor){m.WriteByte(0x10,1);writer.AppendFieldLayout();}else{m.WriteByte(9,0);m.WriteByte(0x0E,240);writer.Append(cameraRelative:true);}
        return PcZarbonReference.OamPixels(m,gfx.Vram.Span,out _);
    }
}
