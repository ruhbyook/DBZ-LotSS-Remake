using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;

public static class PcHealingTankReference
{
    public static (byte[] Pixels,byte[] Priority) Layers(byte[] rom,int family,int lidY)
    {
        var data=new OriginalEffectData(rom);var m=new EffectVmMemory(new byte[0x20000]);
        m.WriteByte(0x1D2,family);m.WriteByte(0x1D3,21);
        var graphics=new OriginalFieldGraphics(data,true);graphics.LoadGroup((byte)family);graphics.LoadGroup(21);graphics.LoadPalettes(m);
        var writer=new OriginalSpriteLayoutWriter(data,m);
        for(var part=0;part<2;part++)
        {
            m.WriteWord(0,data.ReadWord(0x02802E+(part==0?27:30)*2));m.WriteByte(2,2);
            m.WriteWord(0x0C,128);m.WriteWord(0x0A,part==0?lidY:84);m.WriteByte(0x10,1);writer.AppendFieldLayout();
        }
        for(var offset=m.ReadWord(0x55);offset<512;offset+=4)m.WriteByte(0x401+offset,240);
        var video=new OriginalVideoMemory(graphics.Vram.Span,m.Bytes.Span.Slice(0x200,512),m.Bytes.Span.Slice(0x400,544));
        var rendered=OriginalSpriteLayerRenderer.RenderWithPriority(video);return(rendered.Pixels,rendered.Priority);
    }
    public static (int Hp,int Ki)[] Restore(PcGameData data,IReadOnlyList<PcFighter> party)
    {
        var m=new EffectVmMemory(new byte[0x20000]);
        for(var i=0;i<party.Count;i++)
        {var p=party[i];var a=0xB00+i*32;m.WriteByte(a,p.ToRecord(data).SlotFlags);m.WriteWord(a+3,p.Hp);m.WriteWord(a+5,p.Ki);m.WriteWord(a+10,p.MaxHp);m.WriteWord(a+12,p.MaxKi);}
        new OriginalHealingService(m).RestoreParty();
        return Enumerable.Range(0,party.Count).Select(i=>(m.ReadWord(0xB03+i*32),m.ReadWord(0xB05+i*32))).ToArray();
    }
}
