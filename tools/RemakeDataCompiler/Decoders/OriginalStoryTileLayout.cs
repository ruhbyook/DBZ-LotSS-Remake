using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

// 04:8351's literal/repeated word layout streams, without the alternate attribute-mask entry.
internal sealed class OriginalStoryTileLayout(OriginalEffectData data, EffectVmMemory memory)
{
    internal void Load(int pointer, int destination)
    {
        if (memory.Bytes.Length != 0x20000 || pointer is < 0x048000 or > 0x04FFFF || destination is not (0x4000 or 0x8000))
            throw new NotSupportedException("Unsupported story tile-layout source or destination.");
        var cursor = pointer & 65535; var writes = new List<(int Address, int Value)>();
        int Word() => data.ReadWord(0x040000 | cursor);
        void Advance(int count)
        {
            if (cursor + count > 65535) throw new InvalidDataException("Story tile-layout stream crosses its ROM bank.");
            cursor += count;
        }
        // Decode before applying: malformed public assets cannot partially replace the current scene.
        for (var command = 0; command < 4096; command++)
        {
            var offset = Word();
            if (offset >= 32768)
            {
                memory.WriteWord(0x10, destination); memory.WriteByte(0x12, 0x7E);
                memory.WriteWord(0x13, cursor); memory.WriteByte(0x15, 4);
                memory.WriteByte(0x17, 0); memory.WriteByte(0x18, 0);
                foreach (var write in writes) memory.WriteWord(write.Address, write.Value);
                return;
            }
            Advance(2); var header = Word(); var repeat = (header & 128) != 0;
            var count = repeat ? ((header & 127) << 8) | (header >> 8) : header & 255;
            Advance(repeat ? 2 : 1);
            if (count == 0 || destination + offset + count * 2 > 65536 || writes.Count + count > 65536)
                throw new InvalidDataException("Unbounded story tile-layout run.");
            for (var i = 0; i < count; i++)
            {
                writes.Add((destination + offset + i * 2, Word()));
                if (!repeat) Advance(2);
            }
            if (repeat) Advance(2);
        }
        throw new InvalidDataException("Unterminated story tile-layout stream.");
    }
}
