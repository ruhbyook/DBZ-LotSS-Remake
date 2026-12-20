// SPDX-License-Identifier: GPL-3.0-only
// Adapted from anomie/byuu's bsnes Mode-7 algorithm, BizHawk revision
// 5524c45c319609563a13dc949260b9b6d1eee48b, ppu-compatibility/render/mode7.cpp.
namespace DbzLotss.RemakeGame;

public sealed record OriginalMode7View(ushort A, ushort B, ushort C, ushort D, ushort CenterX, ushort CenterY,
    ushort ScrollX = 0, ushort ScrollY = 0, byte Repeat = 0, bool HorizontalFlip = false, bool VerticalFlip = false);

/// <summary>Standard Mode7 BG1/OBJ composition,including BG1 mosaic. EXTBG is separate.</summary>
public static class OriginalMode7Renderer
{
    public static byte[] Render(OriginalVideoMemory video, OriginalMode7View view, bool objects = false, byte objectSelection = 0, bool background = true)
    {
        ArgumentNullException.ThrowIfNull(video); ArgumentNullException.ThrowIfNull(view);
        if (view.Repeat > 3) throw new ArgumentOutOfRangeException(nameof(view));
        return RenderRaster(video, _ => view, objects, objectSelection, background);
    }

    internal static byte[] RenderRaster(OriginalVideoMemory video, Func<int, OriginalMode7View> viewAtRow,
        bool objects = false, byte objectSelection = 0, bool background = true, int renderHeight = 224,byte[]? registers=null,byte[][]? compositionRows=null,int? fixedRgb=null)
    {
        ArgumentNullException.ThrowIfNull(video); ArgumentNullException.ThrowIfNull(viewAtRow);
        if (renderHeight is not (224 or 239)) throw new ArgumentOutOfRangeException(nameof(renderHeight));
        var r=registers??new byte[64];
        if(registers is null){r[1]=objectSelection;r[0x2C]=(byte)((background?1:0)|(objects?16:0));}
        var pixels=new byte[256*renderHeight*4];var compositor=new OriginalMode7LineCompositor(video,r[1],renderHeight);
        for (var row = 0; row < renderHeight; row++)
        {
            var view = viewAtRow(row);
            if (view.Repeat > 3) throw new ArgumentOutOfRangeException(nameof(viewAtRow));
            compositor.Draw(row,view,r,r[0x2C],compositionRows?[row],fixedRgb,pixels);
        }
        return pixels;
    }

    internal static void SampleLine(ReadOnlySpan<byte> vram, OriginalMode7View view, int row, Span<byte> colors,byte mosaic=0)
    {
        int a = (short)view.A, b = (short)view.B, c = (short)view.C, d = (short)view.D;
        var cx = Signed13(view.CenterX); var cy = Signed13(view.CenterY);
        var dx = Clip(Signed13(view.ScrollX) - cx); var dy = Clip(Signed13(view.ScrollY) - cy);
        var y = view.VerticalFlip ? 255 - (row + 1) : row + 1;
        // Mode7 quantizes screen coordinates before the affine transform.
        // Its vertical table starts at line0,including after vertical flip.
        var block=(mosaic&1)!=0?(mosaic>>4)+1:1;
        if(block>1)y-=y%block;
        var sx = ((a * dx) & ~63) + ((b * dy) & ~63) + ((b * y) & ~63) + (cx << 8);
        var sy = ((c * dx) & ~63) + ((d * dy) & ~63) + ((d * y) & ~63) + (cy << 8);
        for (var x = 0; x < 256; x++)
        {
            var sampledX=block>1?x-x%block:x;
            var px = (sx + a * sampledX) >> 8; var py = (sy + c * sampledX) >> 8;
            var outside = ((px | py) & ~1023) != 0;
            var color = 0;
            if (!outside || view.Repeat != 2)
            {
                var tile = outside && view.Repeat == 3 ? 0 : vram[((((py & 1023) >> 3) * 128 + ((px & 1023) >> 3)) << 1)];
                color = vram[((tile * 64 + (py & 7) * 8 + (px & 7)) << 1) + 1];
            }
            var column = view.HorizontalFlip ? 255 - x : x;
            colors[column] = (byte)color;
        }
    }
    private static int Signed13(int n) => (n & 0x1000) != 0 ? (n & 0x1FFF) - 0x2000 : n & 0x1FFF;
    private static int Clip(int n) => (n & 0x2000) != 0 ? n | ~0x3FF : n & 0x3FF;
    private static byte Expand(int n) => (byte)((n << 3) | (n >> 2));
}
