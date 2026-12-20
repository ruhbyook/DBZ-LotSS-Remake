namespace DbzLotss.RemakeGame;

/// <summary>Composes an untimed OBJ-layer snapshot through the existing scanline evaluator.</summary>
public static class OriginalSpriteLayerRenderer
{
    public static byte[] Render(OriginalVideoMemory source, byte objectSelection = 0)
        => RenderWithPriority(source, objectSelection).Pixels;

    internal static (byte[] Pixels, byte[] Priority) RenderWithPriority(OriginalVideoMemory source, byte objectSelection = 0,
        int renderHeight = 224, byte[]? fixedMathEligible = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (renderHeight is not (224 or 239)) throw new ArgumentOutOfRangeException(nameof(renderHeight));
        if (fixedMathEligible is not null && fixedMathEligible.Length != 256 * renderHeight)
            throw new ArgumentException("Color-math ownership must cover each output pixel.", nameof(fixedMathEligible));
        // Rendering a snapshot must not advance the live PPU or change its OAM port latches.
        var video = new OriginalVideoMemory(source.Vram.Span, source.Cgram.Span, source.Oam.Span);
        video.OamPorts.Restore(source.OamPorts.State);
        var sprites = video.Sprites;
        sprites.WritePort(0x2100, 15);
        sprites.WritePort(0x2101, objectSelection);
        if (renderHeight == 239) sprites.WritePort(0x2133, 4);
        var pixels = new byte[256 * renderHeight * 4];
        var priority = new byte[256 * renderHeight];
        var vram = video.Vram.Span;
        var palette = video.Cgram.Span;
        Span<OriginalSpriteTileValue> tiles = stackalloc OriginalSpriteTileValue[34];
        for (var line = 0; line <= renderHeight; line++)
        {
            sprites.BeginScanline(line);
            var tileCount = sprites.AdvanceSnapshotTilesTo(1152, tiles);
            // Tile fetch order is back to front. Transparent pixels never replace an earlier sprite.
            foreach (var tile in tiles[..tileCount])
            for (var column = 0; column < 8; column++)
            {
                var x = (tile.X + column) & 511;
                if (x >= 256) continue;
                var bit = tile.HorizontalFlip ? column : 7 - column;
                var address = tile.Tile * 32 + (tile.Y & 7) * 2;
                var color = ((vram[address] >> bit) & 1) | (((vram[address + 1] >> bit) & 1) << 1)
                    | (((vram[address + 16] >> bit) & 1) << 2) | (((vram[address + 17] >> bit) & 1) << 3);
                if (color == 0) continue;
                var paletteOffset = (tile.Palette + color) * 2;
                var bgr = palette[paletteOffset] | (palette[paletteOffset + 1] << 8);
                var offset = ((line - 1) * 256 + x) * 4;
                pixels[offset] = Expand(bgr & 31);
                pixels[offset + 1] = Expand((bgr >> 5) & 31);
                pixels[offset + 2] = Expand((bgr >> 10) & 31);
                pixels[offset + 3] = 255;
                priority[offset / 4] = (byte)(3 + tile.Priority * 3);
                if (fixedMathEligible is not null)
                    fixedMathEligible[offset / 4] = (byte)(tile.Palette >= 192 ? 1 : 0);
            }
        }
        return (pixels, priority);
    }

    private static byte Expand(int value) => (byte)((value << 3) | (value >> 2));
}
