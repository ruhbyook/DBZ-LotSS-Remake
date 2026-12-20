namespace DbzLotss.RemakeGame;

public readonly record struct OriginalFieldTile(byte Chunk, ushort Metatile, ushort Tile, byte Terrain);

/// <summary>Original map chunks, tile definitions and terrain attributes (00:8E26, 06:F089).</summary>
public sealed class OriginalFieldMap
{
    private readonly OriginalEffectData data;
    private readonly int layout, tileDefinitions, terrainTable;
    private readonly byte[] graphics;
    private readonly ushort[] palette = new ushort[96];

    public OriginalFieldMap(OriginalEffectData data, byte mapIndex, bool alternate = false)
    {
        ArgumentNullException.ThrowIfNull(data);
        if (mapIndex >= 64) throw new ArgumentOutOfRangeException(nameof(mapIndex));
        this.data = data; MapIndex = mapIndex; Alternate = alternate;
        var header = 0x060000 | data.ReadWord(0x06F2DE + mapIndex * 2);
        Width = data.ReadByte(header) * 256; Height = data.ReadByte(header + 1) * 256;
        if (Width == 0 || Height == 0) throw new InvalidDataException("Empty original field map.");
        layout = header + 2;
        Flags = mapIndex < 48 ? data.ReadByte(0x02E41B + mapIndex) : null;
        tileDefinitions = alternate ? 0x08FA00 : 0x09EFB0;
        terrainTable = alternate ? 0x06E575 : 0x06E035;
        // The map-specific block is uploaded at VRAM word 3000 by 00:8C28/8C5C.
        var scratch = new byte[0x8000]; var known = new bool[scratch.Length];
        graphics = OriginalGraphicsDecompressor.Decode(data.ReadByte, alternate ? 0x08BF20 : 0x088D4C, scratch, known);
        var paletteEntry = 0x06F876 + mapIndex * 3;
        var paletteAddress = data.ReadWord(paletteEntry) | (data.ReadByte(paletteEntry + 2) << 16);
        // 00:88AE copies 64 map colors into CGRAM 32..95, not at color zero.
        // 00:946F subsequently installs the shared 32-color palette at zero.
        for (var i = 0; i < 32; i++) palette[i] = (ushort)data.ReadWord(0x08DD44 + i * 2);
        for (var i = 0; i < 64; i++) palette[32 + i] = (ushort)data.ReadWord(paletteAddress + i * 2);
    }

    public byte MapIndex { get; }
    public bool Alternate { get; }
    public byte? Flags { get; }
    public int Width { get; }
    public int Height { get; }

    // The BG2 plane is a circular 64x32 tilemap at VRAM word $6000.
    internal byte[] BuildVideoTilemap(int cameraX, int cameraY)
    {
        var tileX = cameraX / 8; var tileY = cameraY / 8;
        var tiles = new byte[4096];
        for (var y = 0; y < 32; y++) for (var x = 0; x < 64; x++)
        {
            var worldX = (tileX + ((x - tileX) & 63)) * 8;
            var worldY = (tileY + ((y - tileY) & 31)) * 8;
            var tile = Sample(worldX, worldY)?.Tile ?? 0;
            var address = ((x & 31) + y * 32 + (x >= 32 ? 1024 : 0)) * 2;
            tiles[address] = (byte)tile; tiles[address + 1] = (byte)(tile >> 8);
        }
        return tiles;
    }

    public OriginalFieldTile? Sample(int x, int y)
    {
        // This pure API rejects out-of-map coordinates instead of exposing retained CPU scratch.
        if ((uint)x >= Width || (uint)y >= Height) return null;
        var chunk = data.ReadByte(layout + (y >> 8) * (Width >> 8) + (x >> 8));
        var block = data.ReadWord(0x06F1EE + chunk * 2) << 8;
        var cell = ((y & 0xF0) | ((x & 0xFF) >> 4)) * 2;
        var metatile = data.ReadWord(block + cell) & 0x3FDE;
        var quadrant = ((x & 8) >> 2) | ((y & 8) << 3);
        var tileAddress = tileDefinitions + metatile * 2 + quadrant;
        // Tile definition bytes are big-endian, unlike the chunk's metatile words.
        var tile = (data.ReadByte(tileAddress) << 8) | data.ReadByte(tileAddress + 1);
        var attribute = metatile + ((x & 8) >> 3) + ((y & 8) << 2);
        return new(chunk, (ushort)metatile, (ushort)tile, data.ReadByte(terrainTable + attribute));
    }

    /// <summary>Original BG tile layer and water palette cycle, without field objects or scene overlays.</summary>
    public byte[] RenderViewport(int x, int y, int width = 256, int height = 224, byte frameCounter = 0)
        => RenderLayer(x, y, width, height, frameCounter).Pixels;

    internal (byte[] Pixels, byte[] Priority) RenderLayer(int x, int y, int width, int height, byte frameCounter)
    {
        if (width is < 1 or > 4096 || height is < 1 or > 4096) throw new ArgumentOutOfRangeException(nameof(width));
        var colors = (ushort[])palette.Clone();
        // 06:EBC1 runs on entry at counter zero, then every eight frames. Its water colors
        // replace palette four, which is deliberately blank in the static map palette.
        if (!Alternate && Flags is { } flags && flags < 128)
        {
            var source = 0x0C0000 | data.ReadWord(0x06EC0A + ((frameCounter >> 2) & 6));
            source += (flags & 1) * 256;
            for (var i = 0; i < 16; i++) colors[64 + i] = (ushort)data.ReadWord(source + i * 2);
        }
        var pixels = new byte[checked(width * height * 4)];
        var priorities = new byte[checked(width * height)];
        for (var row = 0; row < height; row++)
        for (var column = 0; column < width; column++)
        {
            var worldX = x + column; var worldY = y + row;
            var sample = Sample(worldX, worldY);
            var color = 0;
            if (sample is { } value)
            {
                var tile = value.Tile;
                var tx = worldX & 7; var ty = worldY & 7;
                if ((tile & 0x4000) != 0) tx = 7 - tx;
                if ((tile & 0x8000) != 0) ty = 7 - ty;
                var offset = (tile & 0x3FF) * 32 + ty * 2;
                if (offset + 17 >= graphics.Length) throw new InvalidDataException($"Map {MapIndex:X2} references unloaded tile {tile & 0x3FF:X3}.");
                var bit = 7 - tx;
                var index = ((graphics[offset] >> bit) & 1) | (((graphics[offset + 1] >> bit) & 1) << 1) |
                    (((graphics[offset + 16] >> bit) & 1) << 2) | (((graphics[offset + 17] >> bit) & 1) << 3);
                color = index == 0 ? 0 : ((tile >> 10) & 7) * 16 + index;
                // BG1 low/high relative to the shared OBJ priorities (3, 6, 9, 12).
                if (index != 0) priorities[row * width + column] = (byte)((tile & 0x2000) != 0 ? 11 : 8);
            }
            if (color >= palette.Length) throw new InvalidDataException("Field tile references a non-field palette.");
            var rgb = colors[color]; var target = (row * width + column) * 4;
            for (var component = 0; component < 3; component++)
            {
                var channel = (rgb >> (component * 5)) & 31;
                pixels[target + component] = (byte)((channel << 3) | (channel >> 2));
            }
            pixels[target + 3] = 255;
        }
        return (pixels, priorities);
    }
}
