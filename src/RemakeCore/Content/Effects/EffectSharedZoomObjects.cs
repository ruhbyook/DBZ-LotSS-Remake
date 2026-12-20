namespace DbzLotss.RemakeCore.Content.Effects;

// 04:8F1E and 13:EB47 assemble the cinematic's four original sprite layouts.
internal sealed class EffectSharedZoomObjects(IEffectGraphicsData data, EffectVmMemory memory)
{
    internal int AppendFrame()
    {
        var cursor = memory.ReadWord(0x55);
        if ((cursor & 3) != 0 || cursor > 512)
            throw new InvalidDataException("Invalid opening OAM allocation cursor.");
        if (memory.ReadByte(0x12DC) < 128) memory.WriteByte(0x1256, memory.ReadByte(0x1256) + 1);
        if (memory.ReadByte(0x1256) >= 12) memory.WriteByte(0x1256, 0);
        var table = memory.ReadByte(0x121B) < 128 ? 0x048F62 : 0x048F92;
        var frame = memory.ReadWord(0x1256) & 15;
        memory.WriteWord(0, frame * 4);
        var writer = new EffectSpriteLayoutWriter(data, memory);
        for (var part = 0; part < 4; part++)
        {
            var entry = 0x13EB9F + data.ReadByte(table + frame * 4 + part) * 8;
            memory.WriteWord(0, data.ReadWord(entry)); memory.WriteByte(2, data.ReadByte(entry + 2));
            memory.WriteWord(0x0A, data.ReadWord(entry + 3) + memory.ReadWord(0x1259));
            memory.WriteWord(0x0C, data.ReadWord(entry + 5) + memory.ReadWord(0x1257));
            var flags = data.ReadByte(entry + 7); memory.WriteByte(3, flags);
            memory.WriteByte(0x10, flags & 1); memory.WriteByte(0x12, 0);
            writer.AppendFieldLayout();
            memory.WriteWord(0x1257, 0); memory.WriteWord(0x1259, 0);
        }
        return (memory.ReadWord(0x55) - cursor) / 4;
    }
}
