using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

// 05:9A4A -> 05:9A65 -> 00:8732. This is a blanking-boundary upload, not a PPU timing model.
internal sealed class OriginalBattleBackgroundUpload
{
    private readonly EffectVmMemory memory;
    private readonly OriginalVideoMemory video;

    internal OriginalBattleBackgroundUpload(EffectVmMemory memory, OriginalVideoMemory video)
    {
        ArgumentNullException.ThrowIfNull(memory);
        ArgumentNullException.ThrowIfNull(video);
        if (memory.Bytes.Length != 0x20000) throw new ArgumentException("Battle background upload requires full WRAM.", nameof(memory));
        this.memory = memory; this.video = video;
    }

    internal IReadOnlyList<OriginalPpuWrite> Upload()
    {
        var writes = new List<OriginalPpuWrite>(0x7006);
        Copy(0x8000, 0x4000, 0x4000);
        Copy(0xC000, 0x3000, 0x6800);
        return writes;

        void Copy(int source, int length, ushort destination)
        {
            memory.WriteWord(0, source); memory.WriteWord(4, length); memory.WriteWord(6, destination); memory.WriteByte(2, 0x7F);
            writes.Add(new(0x2115, 0x80)); writes.Add(new(0x2116, (byte)destination)); writes.Add(new(0x2117, (byte)(destination >> 8)));
            video.SetVramAddress(destination, 0x80);
            for (var i = 0; i < length; i++)
            {
                var value = (byte)memory.ReadByte(0x10000 + source + i);
                var high = (i & 1) != 0; writes.Add(new(high ? 0x2119 : 0x2118, value));
                video.WriteVramPort(high, value);
                // The narrow TYA loop copies one page before advancing the original source pointer.
                if ((i & 255) == 255) { memory.WriteWord(0, memory.ReadWord(0) + 256); memory.WriteByte(5, memory.ReadByte(5) - 1); }
            }
        }
    }
}
