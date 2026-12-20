namespace DbzLotss.RemakeCore.Content.Effects;

// Converted Mode7 map/pixel data through the shared source layout decoder.
internal sealed class EffectSharedZoomGraphics(IEffectGraphicsData data, EffectVmMemory memory)
{
    internal void LoadMap(int identity = 4)
    {
        if ((uint)identity >= 64 && identity is not (>= 0x80 and <= 0x86)) throw new ArgumentOutOfRangeException(nameof(identity));
        var entry = data.ReadWord((identity < 128 ? 0x048FEF : 0x0490FD) + (identity & 63) * 2);
        var graphics = data.ReadWord(0x040000 + entry) | data.ReadByte(0x040002 + entry) << 16;
        new EffectGraphicsResourceLoader(data, memory).LoadPlanar(graphics, 0x9000);
        ConvertPlanar(); InitializeMap();
        if (identity < 128)
        {
            var layout = data.ReadWord(0x049049 + identity * 2);
            memory.WriteWord(0x73, layout); memory.WriteWord(0x75, 4); memory.WriteWord(0x76, 0); memory.WriteWord(0x78, 0x7F);
            DecodeLayout();
        }
        else
        {
            // 04:871E selects compressed 32-column maps for battle impacts.
            var mapEntry = data.ReadWord(0x049113 + (identity & 15) * 2);
            var map = data.ReadWord(0x040000 + mapEntry) | data.ReadByte(0x040002 + mapEntry) << 16;
            new EffectGraphicsResourceLoader(data, memory).LoadRaw(map);
            memory.WriteWord(0x73, 0x9000);
            memory.WriteByte(0x75, 0x7E);
            for (var row = 0; row < 32; row++)
            for (var column = 0; column < 32; column++)
                memory.WriteByte(0x10000 + row * 256 + column * 2,
                    memory.ReadByte(0x9000 + row * 64 + column * 2));
        }
        entry = data.ReadWord((identity < 128 ? 0x0490A3 : 0x049129) + (identity & 63) * 2);
        memory.WriteWord(0, entry); memory.WriteWord(2, 4);
        memory.WriteWord(0x73, data.ReadWord(0x040000 + entry)); memory.WriteWord(0x75, data.ReadWord(0x040002 + entry));
        var palette = memory.ReadLong(0x73);
        for (var i = 0; i < 32; i += 2) memory.WriteWord(0x200 + i, data.ReadWord(palette + i));
    }

    // 04:83B2: four planar bits become a packed color in the high byte of each VRAM word.
    internal void ConvertPlanar()
    {
        var start = memory.ReadWord(0x86); var length = memory.ReadWord(0x89);
        if (memory.ReadByte(0x88) != 0x7E || length == 0 || length > 0x2000 || length % 32 != 0 || start + length > 65536)
            throw new InvalidDataException("Invalid Mode-7 planar source.");
        memory.WriteWord(0x8D, start + length); memory.WriteWord(0x73, 15); memory.WriteWord(0x75, 16);
        var target = 0x10001;
        for (var tile = 0; tile < length; tile += 32)
        for (var row = 0; row < 8; row++)
        for (var bit = 7; bit >= 0; bit--)
        {
            var p = start + tile + row * 2;
            var color = (memory.ReadByte(p) >> bit & 1) | (memory.ReadByte(p + 1) >> bit & 1) << 1 |
                (memory.ReadByte(p + 16) >> bit & 1) << 2 | (memory.ReadByte(p + 17) >> bit & 1) << 3;
            memory.WriteByte(target, color); target += 2;
        }
        memory.WriteWord(0x91, 0); memory.WriteWord(0x93, 0); memory.WriteByte(0x8F, 255);
        memory.WriteWord(0x89, length * 2);
    }

    internal void InitializeMap()
    {
        memory.WriteWord(0x73, 0); memory.WriteByte(0x75, 0x7F);
        for (var i = 0; i < 0x7F80; i += 2) memory.WriteByte(0x10000 + i, 255);
        for (var i = 0x7F80; i < 0x8000; i += 2) memory.WriteWord(0x10000 + i, 255);
    }

    // 04:8282's literal/repeat/increment runs. This entry supports ROM layouts targeting 7F WRAM.
    internal void DecodeLayout()
    {
        if (memory.ReadByte(0x75) != 4 || memory.ReadLong(0x76) != 0x7F0000)
            throw new NotSupportedException("Unsupported Mode-7 layout source or destination.");
        memory.WriteWord(0x7B, 0); var destination = 0;
        int ReadWord() => data.ReadWord(memory.ReadLong(0x73));
        void Advance(int count) => memory.WriteWord(0x73, memory.ReadWord(0x73) + count);
        for (var commands = 0; commands < 4096; commands++)
        {
            var command = ReadWord();
            if (command < 32768) { destination = command; Advance(2); command = ReadWord(); }
            Advance(2); var count = command & 255; memory.WriteWord(0x79, count);
            var mode = command >> 8 & 3;
            if (mode == 3) return;
            var iterations = count == 0 ? 65536 : count;
            var value = ReadWord(); if (mode is 1 or 2) Advance(1);
            for (var i = 0; i < iterations; i++)
            {
                if (mode == 0) { value = ReadWord(); Advance(1); }
                memory.WriteByte(0x10000 + destination, value + memory.ReadWord(0x7B));
                destination = (destination + 2) & 65535;
                if (mode == 2) value = (value + 1) & 65535;
                memory.WriteWord(0x79, memory.ReadWord(0x79) - 1);
            }
        }
        throw new InvalidDataException("Unterminated Mode-7 layout.");
    }

}
