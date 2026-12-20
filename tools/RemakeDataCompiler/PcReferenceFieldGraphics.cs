using DbzLotss.RemakeGame;
using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeDataCompiler
{
    public static class PcReferenceFieldGraphics
    {
        public static bool Compare(byte[] rom,int player,int objects,bool interior)
        {
            var data=new OriginalEffectData(rom);var memory=new EffectVmMemory(new byte[0x20000]);
            memory.WriteByte(0x1D2,player);memory.WriteByte(0x1D3,objects);
            var original=new OriginalFieldGraphics(data,interior);original.LoadGroup((byte)player);original.LoadGroup((byte)objects);original.LoadPalettes(memory);
            var decoded=new PcFieldArtConverter(data).Resources(player,objects,interior);
            return original.Vram.Span[..0x4000].SequenceEqual(decoded.Vram.AsSpan(0,0x4000))&&
                memory.Bytes.Span.Slice(0x300,256).SequenceEqual(decoded.Palette);
        }
    }
}
