using DbzLotss.RemakeGame;
using DbzLotss.RemakeCore.Content.Effects;
namespace DbzLotss.RemakeDataCompiler;
public static class PcNailReference
{
    public static int PlanningCounter(int round)
    {var m=new EffectVmMemory(new byte[0x20000]);for(var i=1;i<round;i++)new OriginalBattleMenuRestoration(m).Restore();return m.ReadByte(0xC40);}
    public static byte[] Actor(byte[] rom,int type,int pose)
    {
        var source=new OriginalEffectData(rom);var m=new EffectVmMemory(new byte[0x20000]);var g=new OriginalFieldGraphics(source,false);g.LoadGroup(1);g.LoadGroup(12);m.WriteByte(0x1D2,1);m.WriteByte(0x1D3,12);g.LoadPalettes(m);
        var table=0x020000|source.ReadWord(0x02806C+type*2);m.WriteWord(0,source.ReadWord(table+pose*2));m.WriteByte(2,2);m.WriteByte(0x10,1);m.WriteWord(0x0C,128);m.WriteWord(0x0A,112);new OriginalSpriteLayoutWriter(source,m).AppendFieldLayout();return PcZarbonReference.OamPixels(m,g.Vram.Span,out _);
    }
}
