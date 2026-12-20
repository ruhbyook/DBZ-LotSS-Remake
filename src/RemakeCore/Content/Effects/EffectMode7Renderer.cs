// SPDX-License-Identifier: GPL-3.0-only
// Affine sampling follows the existing pinned bsnes-compatible snapshot path.
namespace DbzLotss.RemakeCore.Content.Effects;

public sealed record EffectMode7View(ushort A, ushort B, ushort C, ushort D,
    ushort CenterX, ushort CenterY, ushort ScrollX = 0, ushort ScrollY = 0,
    byte Repeat = 0, bool HorizontalFlip = false, bool VerticalFlip = false);

// The shared class-two cut-in selects BG1 plus OBJ without EXTBG or color math.
public static class EffectMode7Renderer
{
    public static byte[] Render(EffectVideoMemory video, EffectMode7View view,
        bool objects = true, byte objectSelection = 3, bool background = true,
        byte brightness = 15, byte mosaic = 0, int renderHeight = 224, byte[]? destination = null)
    {
        ArgumentNullException.ThrowIfNull(video);
        ArgumentNullException.ThrowIfNull(view);
        if (view.Repeat > 3 || brightness > 15) throw new ArgumentOutOfRangeException(nameof(view));
        if (renderHeight is < 1 or > 239) throw new ArgumentOutOfRangeException(nameof(renderHeight));
        var output = destination ?? new byte[256 * renderHeight * 4];
        if (output.Length != 256 * renderHeight * 4) throw new ArgumentException("Wrong frame size.", nameof(destination));
        var vram = video.Vram.Span;
        var palette = video.Cgram.Span;
        var a = (short)view.A;
        var b = (short)view.B;
        var c = (short)view.C;
        var d = (short)view.D;
        var centerX = Signed13(view.CenterX);
        var centerY = Signed13(view.CenterY);
        var dx = Clip(Signed13(view.ScrollX) - centerX);
        var dy = Clip(Signed13(view.ScrollY) - centerY);
        Span<byte> spritePixels = stackalloc byte[256 * 4];
        Span<byte> priorities = stackalloc byte[256];
        Span<byte> eligible = stackalloc byte[256];
        for (var row = 0; row < renderHeight; row++)
        {
            spritePixels.Clear();
            priorities.Clear();
            eligible.Clear();
            if (objects) EffectSpriteSnapshot.RenderRow(video, row + 1, objectSelection, spritePixels, priorities, eligible);
            var y = view.VerticalFlip ? 255 - (row + 1) : row + 1;
            var block = (mosaic & 1) != 0 ? (mosaic >> 4) + 1 : 1;
            if (block > 1) y -= y % block;
            var sx = ((a * dx) & ~63) + ((b * dy) & ~63) + ((b * y) & ~63) + (centerX << 8);
            var sy = ((c * dx) & ~63) + ((d * dy) & ~63) + ((d * y) & ~63) + (centerY << 8);
            for (var column = 0; column < 256; column++)
            {
                var sampledX = block > 1 ? column - column % block : column;
                var px = (sx + a * sampledX) >> 8;
                var py = (sy + c * sampledX) >> 8;
                var outside = ((px | py) & ~1023) != 0;
                var color = 0;
                if (background && (!outside || view.Repeat != 2))
                {
                    var tile = outside && view.Repeat == 3 ? 0 :
                        vram[((((py & 1023) >> 3) * 128 + ((px & 1023) >> 3)) << 1)];
                    color = vram[((tile * 64 + (py & 7) * 8 + (px & 7)) << 1) + 1];
                }
                var x = view.HorizontalFlip ? 255 - column : column;
                var target = (row * 256 + x) * 4;
                if (priorities[x] != 0 && (color == 0 || priorities[x] >= 6))
                    spritePixels.Slice(x * 4, 4).CopyTo(output.AsSpan(target, 4));
                else
                {
                    var rgb = palette[color * 2] | palette[color * 2 + 1] << 8;
                    output[target] = Expand(rgb);
                    output[target + 1] = Expand(rgb >> 5);
                    output[target + 2] = Expand(rgb >> 10);
                    output[target + 3] = 255;
                }
                if (brightness != 15)
                    for (var channel = 0; channel < 3; channel++)
                        output[target + channel] = (byte)(output[target + channel] * brightness / 15);
            }
        }
        return output;
    }

    private static int Signed13(int value) => (value & 0x1000) != 0 ? (value & 0x1FFF) - 0x2000 : value & 0x1FFF;
    private static int Clip(int value) => (value & 0x2000) != 0 ? value | ~0x3FF : value & 0x3FF;
    private static byte Expand(int value) => (byte)(((value & 31) << 3) | ((value & 31) >> 2));
}
