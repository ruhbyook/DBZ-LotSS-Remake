using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

// Development-only extraction of OriginalOpeningMotion.AdvanceStoryZoom.
// The qualified original reference file stays unchanged.
internal static class OriginalStoryZoom
{
    internal static bool Advance(OriginalEffectData data,EffectVmMemory memory,Action<int,int> port)
    {
        int B(int a)=>memory.ReadByte(a); int W(int a)=>memory.ReadWord(a); void Word(int a,int v)=>memory.WriteWord(a,v); void Byte(int a,int v)=>memory.WriteByte(a,v);

        if (B(0x121C) != 4 || !(B(0x121B) == 0 && B(0x121E) == 2 || B(0x121B) == 0x85 && B(0x121E) == 4))
            throw new NotSupportedException("Unsupported class-four story zoom.");
        var clock = W(0x4F);
        if (clock < 16) return true;
        var scale = W(0x1202);
        if (scale != 0)
        {
            Word(0, 0x8D47); Word(2, 4);
            var row = data.ReadWord(0x048D47 + (W(0x121D) & 7) * 2); Word(0, row);
            if (data.ReadWord(0x040000 + row) >= scale && B(0x121D) < 7) Byte(0x121D, B(0x121D) + 1);
            Word(4, data.ReadByte(0x040002 + row));
            scale = (scale - W(4)) & 65535; Word(0x1202, scale); Word(0x1204, scale);
            if (scale < 32768) return true;
            Word(0x1202, 0); Word(0x1204, 0);
        }
        else if ((clock & 255) == 0x35 && (B(0x1303) & 15) != 0)
            OriginalSoundQueue.Enqueue(memory, 0x1F);
        if ((clock & 255) >= 0x60) return false;
        if ((clock & 7) != 0) return true;
        if ((clock & 8) == 0) port(0x212C, 1);
        else { port(0x212C, 0); port(0x2121, 0); port(0x2122, 255); port(0x2122, 127); }
        return true;

    }
}
