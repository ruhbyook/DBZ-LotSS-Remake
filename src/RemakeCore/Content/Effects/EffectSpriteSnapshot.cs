// SPDX-License-Identifier: GPL-3.0-only
namespace DbzLotss.RemakeCore.Content.Effects;

// Untimed OBJ selection and fetch order from the existing snapshot path.
// This reads private buffers without advancing ports or publishing PPU status.
internal static class EffectSpriteSnapshot
{
    private readonly record struct Sprite(int X, int Y, int Width, int Height, byte Character, byte Attributes);

    internal static void RenderRow(EffectVideoMemory video, int line, byte selection,
        Span<byte> pixels, Span<byte> priorities, Span<byte> mathEligible)
    {
        var oam = video.Oam.Span;
        Span<Sprite> sprites = stackalloc Sprite[32];
        var count = 0;
        for (var offset = 0; offset < 128; offset++)
        {
            var index = (video.OamPorts.FirstSprite + offset) & 127;
            var high = oam[512 + index / 4] >> ((index % 4) * 2);
            var x = oam[index * 4] | ((high & 1) << 8);
            var y = (oam[index * 4 + 1] + 1) & 255;
            var (width, height) = Dimensions(selection >> 5, (high & 2) != 0);
            if (x > 256 && x + width - 1 < 512) continue;
            if (!(line >= y && line < y + height) && !(y + height >= 256 && line < ((y + height) & 255))) continue;
            if (count == 32) break;
            sprites[count++] = new(x, y, width, height, oam[index * 4 + 2], oam[index * 4 + 3]);
        }
        var tileCount = 0;
        var vram = video.Vram.Span;
        var palette = video.Cgram.Span;
        for (var index = count - 1; index >= 0; index--)
        {
            var sprite = sprites[index];
            var y = (line - sprite.Y) & 255;
            var verticalFlip = (sprite.Attributes & 128) != 0;
            var horizontalFlip = (sprite.Attributes & 64) != 0;
            if (verticalFlip)
                y = sprite.Width == sprite.Height ? sprite.Height - 1 - y :
                    y < sprite.Width ? sprite.Width - 1 - y : sprite.Width * 3 - 1 - y;
            y &= 255;
            var baseAddress = (selection & 3) << 14;
            if ((sprite.Attributes & 1) != 0) baseAddress += 8192 + (((selection >> 3) & 3) << 13);
            var tileRow = (((sprite.Character >> 4) + (y >> 3)) & 15) << 4;
            var columns = sprite.Width / 8;
            for (var column = 0; column < columns; column++)
            {
                var x = (sprite.X + column * 8) & 511;
                if (sprite.X != 256 && x >= 256 && x + 7 < 512) continue;
                if (++tileCount > 34) break;
                var tileColumn = horizontalFlip ? columns - 1 - column : column;
                var tile = ((baseAddress >> 5) + tileRow + ((sprite.Character + tileColumn) & 15)) & 2047;
                var address = tile * 32 + (y & 7) * 2;
                var paletteBase = 128 + (((sprite.Attributes >> 1) & 7) << 4);
                for (var pixel = 0; pixel < 8; pixel++)
                {
                    var outputX = (x + pixel) & 511;
                    if (outputX >= 256) continue;
                    var bit = horizontalFlip ? pixel : 7 - pixel;
                    var color = ((vram[address] >> bit) & 1) | (((vram[address + 1] >> bit) & 1) << 1) |
                        (((vram[address + 16] >> bit) & 1) << 2) | (((vram[address + 17] >> bit) & 1) << 3);
                    if (color == 0) continue;
                    var colorOffset = (paletteBase + color) * 2;
                    var bgr = palette[colorOffset] | palette[colorOffset + 1] << 8;
                    var output = outputX * 4;
                    pixels[output] = Expand(bgr);
                    pixels[output + 1] = Expand(bgr >> 5);
                    pixels[output + 2] = Expand(bgr >> 10);
                    pixels[output + 3] = 255;
                    priorities[outputX] = (byte)(3 + ((sprite.Attributes >> 4) & 3) * 3);
                    mathEligible[outputX] = (byte)(paletteBase >= 192 ? 1 : 0);
                }
            }
        }
    }

    private static (int Width, int Height) Dimensions(int mode, bool large) => mode switch
    {
        0 => large ? (16, 16) : (8, 8),
        1 => large ? (32, 32) : (8, 8),
        2 => large ? (64, 64) : (8, 8),
        3 => large ? (32, 32) : (16, 16),
        4 => large ? (64, 64) : (16, 16),
        5 => large ? (64, 64) : (32, 32),
        6 => large ? (32, 64) : (16, 32),
        7 => large ? (32, 32) : (16, 32),
        _ => throw new ArgumentOutOfRangeException(nameof(mode))
    };

    private static byte Expand(int color) => (byte)(((color & 31) << 3) | ((color & 31) >> 2));
}
