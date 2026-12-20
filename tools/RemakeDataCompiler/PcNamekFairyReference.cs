using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
namespace DbzLotss.RemakeDataCompiler;
// Offline pure source comparisons. This assembly is not a player dependency.
public static class PcNamekFairyReference
{
    public static void Heal(EffectVmMemory memory)=>new OriginalHealingService(memory).RestoreParty();
    public static void Reload(byte[] rom,EffectVmMemory memory)
    {var source=new OriginalEffectData(rom);new OriginalFieldBattleCleanup(source,memory).Execute();OriginalInventory.RefreshContextAttributes(source,memory);}
    public static byte[] Fade(byte[] rom,bool outward,int frame,int pose,int type=46,int resource=23)
    {
        var source=new OriginalEffectData(rom);var memory=new EffectVmMemory(new byte[0x20000]);
        var graphics=new OriginalFieldGraphics(source,false);graphics.LoadGroup(1);graphics.LoadGroup(12);memory.WriteByte(0x1D2,1);memory.WriteByte(0x1D3,12);graphics.LoadPalettes(memory);
        var palette=memory.Bytes.Span.Slice(0x300,256).ToArray();var entry=0x0283C4+resource*4;
        new OriginalGraphicsResourceLoader(source,memory).LoadPlanar(0x0F0000|source.ReadWord(entry),0x9000);
        var length=memory.ReadWord(0x89);var actor=source.ReadWord(0x059B89);memory.WriteByte(actor+0x29,(outward?0x8F:15)-frame);
        memory.WriteWord(0x15E9,0);memory.WriteWord(0x803,0x9000);memory.WriteByte(0x805,0x7E);memory.WriteWord(0x806,length);
        new OriginalActorFade(source,memory).ExecuteFieldTick();
        var vram=graphics.Vram.ToArray();memory.Bytes.Span.Slice(0x9000,length).CopyTo(vram.AsSpan(source.ReadWord(entry+2)*2));
        var table=0x020000|source.ReadWord(0x02806C+type*2);
        return new PcFieldArtConverter(source).Layout(0x020000|source.ReadWord(table+pose*2),vram,palette,1).Pixels;
    }
}
