using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

/// <summary>00:87F9 field resource lists, retained decompression and partial VRAM uploads.</summary>
public sealed class OriginalFieldGraphics
{
    private readonly OriginalEffectData data;
    private readonly byte[] scratch = new byte[32768], vram = new byte[65536];
    private readonly bool[] known = new bool[32768];

    public OriginalFieldGraphics(OriginalEffectData data, bool alternate, byte[]? retainedVram = null)
    {
        this.data = data;
        if (retainedVram is not null)
        {
            if (retainedVram.Length != vram.Length) throw new InvalidDataException("Invalid retained field VRAM.");
            retainedVram.CopyTo(vram, 0);
        }
        // Field entry loads the map block before the character/object resource groups.
        var mapTiles = OriginalGraphicsDecompressor.Decode(data.ReadByte, alternate ? 0x08BF20 : 0x088D4C, scratch, known);
        if (mapTiles.Length > vram.Length - 0x6000) throw new InvalidDataException("Invalid field map graphics upload range.");
        mapTiles.CopyTo(vram, 0x6000); // 00:8C28/8C5C uploads this block at VRAM word $3000.
        var font = OriginalGraphicsDecompressor.Decode(data.ReadByte, 0x088000, scratch, known);
        OriginalGraphicsResourceLoader.ApplyFontReplacement(data, 0x088000, font);
        if (font.Length > 0x2000) throw new InvalidDataException("Invalid field font graphics upload range.");
        font.CopyTo(vram, 0x4000); // Field setup uploads the font at VRAM word $2000.
    }

    public ReadOnlyMemory<byte> Vram => vram;
    internal void RestoreVram(byte[] bytes)
    {
        if (bytes is not { Length: 65536 }) throw new InvalidDataException("Invalid saved field graphics.");
        bytes.CopyTo(vram, 0);
    }

    internal void LoadFieldTilemaps(OriginalFieldMap map, EffectVmMemory memory)
    {
        map.BuildVideoTilemap(memory.ReadWord(0x33), memory.ReadWord(0x35)).CopyTo(vram, 0xC000);
        if (memory.Bytes.Length < 0x4800) return; // Compact field fixtures have no tilemap scratch pages.
        memory.Bytes.Span.Slice(0x4000, 0x800).CopyTo(vram.AsSpan(0xD000));
        memory.Bytes.Span.Slice(0x3000, 0x800).CopyTo(vram.AsSpan(0x5800));
    }

    public void LoadGroup(byte group)
    {
        if (group >= 24) throw new InvalidDataException("Invalid original field graphics group.");
        var list = 0x020000 | data.ReadWord(0x028302 + group * 2);
        for (var i = 0; i < 256; i++)
        {
            var id = data.ReadByte(list + i); if (id == 255) return;
            if (id >= 43) throw new InvalidDataException("Invalid original field graphics resource.");
            var entry = 0x0283C4 + id * 4;
            var source = 0x0F0000 | data.ReadWord(entry);
            var destination = data.ReadWord(entry + 2) * 2;
            var decoded = OriginalGraphicsDecompressor.Decode(data.ReadByte, source, scratch, known);
            var offset = 0; var length = decoded.Length;
            if (id >= 38)
            {
                var partial = 0x028470 + (id - 38) * 4;
                length = data.ReadWord(partial); offset = data.ReadWord(partial + 2);
            }
            if (offset + length > decoded.Length || destination + length > vram.Length)
                throw new InvalidDataException("Invalid original field graphics upload range.");
            decoded.AsSpan(offset, length).CopyTo(vram.AsSpan(destination));
        }
        throw new InvalidDataException("Unterminated original field graphics group.");
    }

    // 00:8921 installs the player's eight OBJ palettes, then replaces four with object palettes.
    public void LoadPalettes(EffectVmMemory memory)
    {
        CopyPalette(memory, (byte)memory.ReadByte(0x1D2), 256);
        CopyPalette(memory, (byte)memory.ReadByte(0x1D3), 128);
    }

    // 00:8954 copies one 32-byte palette at the caller's OBJ-palette byte offset.
    internal void LoadPaletteGroup(EffectVmMemory memory, byte group, int offset)
    {
        if (group >= 24 || offset < 0 || offset > 224 || (offset & 31) != 0)
            throw new InvalidDataException("Invalid field palette group or slot.");
        var table = 0x06F945 + group * 3;
        memory.WriteWord(0, table); memory.WriteByte(2, 6);
        memory.WriteWord(0x10, data.ReadWord(table)); memory.WriteByte(0x12, data.ReadByte(table + 2));
        for (var i = 30; i >= 0; i -= 2)
            memory.WriteWord(0x300 + offset + i, data.ReadWord(memory.ReadLong(0x10) + i));
        memory.WriteByte(0x715, memory.ReadByte(0x715) + 1);
    }

    private void CopyPalette(EffectVmMemory memory, byte group, int length)
    {
        if (group >= 24) throw new InvalidDataException("Invalid original field palette group.");
        var table = 0x06F945 + group * 3;
        var pointer = data.ReadWord(table) | (data.ReadByte(table + 2) << 16);
        for (var i = 0; i < length; i++) memory.WriteByte(0x300 + i, data.ReadByte(pointer + i));
    }
}
