// SPDX-License-Identifier: GPL-3.0-only
// Mode-0 tile addressing/priority adapted from byuu's bsnes compatibility PPU,
// retained by BizHawk 5524c45c319609563a13dc949260b9b6d1eee48b: render/bg.cpp and render.cpp.
namespace DbzLotss.RemakeGame;

public sealed record OriginalMode0Layer(byte Screen, byte TileBase, ushort ScrollX = 0, ushort ScrollY = 0, bool LargeTiles = false);

/// <summary>Untimed Mode-0 background/OBJ composition with optional fixed-color math.</summary>
public static class OriginalMode0Renderer
{
    public static byte[] Render(OriginalVideoMemory video, IReadOnlyList<OriginalMode0Layer> backgrounds,
        byte enabledLayers = 31, byte objectSelection = 0, bool opaqueBackdrop = false,
        int fixedSubtract = 0, byte fixedSubtractLayers = 0,
        int fixedAdd = 0, byte fixedAddLayers = 0)
        => OriginalTiledBackgroundRenderer.Render(video, backgrounds, enabledLayers, objectSelection,
            opaqueBackdrop, fixedSubtract: fixedSubtract, fixedSubtractLayers: fixedSubtractLayers,
            fixedAdd: fixedAdd, fixedAddLayers: fixedAddLayers);
}

internal static class OriginalTiledBackgroundRenderer
{
    internal static byte[] Render(OriginalVideoMemory video, IReadOnlyList<OriginalMode0Layer> backgrounds,
        byte enabledLayers, byte objectSelection, bool opaqueBackdrop, bool mode1 = false, bool bg3Priority = false,
        byte mosaic = 0, int renderHeight = 224, int bg2FixedSubtract = 0,
        int fixedSubtract = 0, byte fixedSubtractLayers = 0,
        int fixedAdd = 0, byte fixedAddLayers = 0, int bg2FixedAdd=0,bool bg2FixedAddHalf=false,
        int? fixedRgb=null,byte fixedRgbLayers=0,bool fixedRgbSubtract=false,bool fixedRgbHalf=false,bool clipMain=false,byte[]? subscreen=null)
    {
        ArgumentNullException.ThrowIfNull(video); ArgumentNullException.ThrowIfNull(backgrounds);
        if(fixedRgb is <0 or >32767 || (fixedRgbLayers&~63)!=0 ||
            (fixedRgb is not null || subscreen is not null) && (fixedAdd!=0 || fixedSubtract!=0 || bg2FixedAdd!=0 || bg2FixedSubtract!=0 || bg2FixedAddHalf) ||
            subscreen is not null && subscreen.Length!=256*renderHeight*4)
            throw new ArgumentException("Invalid fixed-colour components.");
        if (backgrounds.Count != (mode1 ? 3 : 4) || backgrounds.Any(b => b is null || b.TileBase > 7) ||
            (enabledLayers & ~(mode1 ? 23 : 31)) != 0 || renderHeight is not (224 or 239) ||
            bg2FixedSubtract is < 0 or > 31 || (!mode1 && bg2FixedSubtract != 0) ||
            bg2FixedAdd is <0 or >31 || (bg2FixedAdd!=0 || bg2FixedAddHalf) && (!mode1 || bg2FixedSubtract!=0) ||
            fixedSubtract is < 0 or > 31 || (fixedSubtract == 0 && fixedSubtractLayers != 0) ||
            (fixedSubtract != 0 && (fixedSubtractLayers == 0 ||
                (fixedSubtractLayers & ~0x3F) != 0)) ||
            fixedAdd is < 0 or > 31 || (fixedAdd == 0 && fixedAddLayers != 0) ||
            (fixedAdd != 0 && (fixedAddLayers == 0 ||
                (fixedAddLayers & ~0x3F) != 0 || fixedSubtract != 0)))
            throw new ArgumentException("Invalid tile backgrounds or screen mask for the selected mode.", nameof(backgrounds));
        var mathActive = fixedSubtract != 0 || fixedAdd != 0 || (fixedRgb is not null || subscreen is not null) && fixedRgbLayers!=0;
        var mathEligible = mathActive ? new byte[256 * renderHeight] : null;
        var (pixels, priorities) = (enabledLayers & 16) != 0 ? OriginalSpriteLayerRenderer.RenderWithPriority(
                video, objectSelection, renderHeight, mathEligible)
            : (new byte[256 * renderHeight * 4], new byte[256 * renderHeight]);
        var mathOwners = mathActive ? new byte[256 * renderHeight] : null;
        if (mathOwners is not null)
            for (var i = 0; i < mathOwners.Length; i++) mathOwners[i] = priorities[i] != 0 ? (byte)4 : (byte)5;
        var vram = video.Vram.Span; var palette = video.Cgram.Span;
        ReadOnlySpan<byte> low = mode1 ? bg3Priority ? [5, 4, 1] : [6, 5, 1] : [8, 7, 2, 1];
        ReadOnlySpan<byte> high = mode1 ? bg3Priority ? [8, 7, 10] : [9, 8, 3] : [11, 10, 5, 4];
        if (mode1)
        {
            ReadOnlySpan<byte> objectPriority = bg3Priority ? [0, 2, 3, 6, 9] : [0, 2, 4, 7, 10];
            for (var i = 0; i < priorities.Length; i++) priorities[i] = objectPriority[priorities[i] / 3];
        }
        Span<int> sampledX = stackalloc int[256];
        for (var layer = 0; layer < backgrounds.Count; layer++)
        {
            if ((enabledLayers & (1 << layer)) == 0) continue;
            var fourBit = mode1 && layer < 2; var tileBytes = fourBit ? 32 : 16;
            var bg = backgrounds[layer]; var tileShift = bg.LargeTiles ? 4 : 3;
            var wide = (bg.Screen & 1) != 0; var tall = (bg.Screen & 2) != 0;
            var widthMask = (32 << tileShift << (wide ? 1 : 0)) - 1;
            var heightMask = (32 << tileShift << (tall ? 1 : 0)) - 1;
            var mapBase = (bg.Screen & 0x7C) << 9;
            var blockSize = (mosaic & (1 << layer)) != 0 ? (mosaic >> 4) + 1 : 1;
            for (var x = 0; x < 256; x++)
                sampledX[x] = (x - x % blockSize + bg.ScrollX) & widthMask;
            for (var y = 0; y < renderHeight; y++)
            {
                var by = (y - y % blockSize + 1 + bg.ScrollY) & heightMask;
                var tileY = by >> tileShift;
                var cellRow = (tileY & 31) * 32 + (tileY >= 32 ? wide ? 2048 : 1024 : 0);
                var cachedTileX = -1;
                byte priority = 0; var hflip = false; var paletteBase = 0;
                var plane0 = 0; var plane1 = 0; var plane2 = 0; var plane3 = 0;
                for (var x = 0; x < 256; x++)
                {
                    // Visible background scanline1 and the mosaic block origin are shared across the row.
                    var bx = sampledX[x];
                    var tileX = bx >> tileShift;
                    // A map cell and its bitplanes stay constant across the
                    // horizontal tile span. Large cells have two 8px halves.
                    var tileKey = bg.LargeTiles ? bx >> 3 : tileX;
                    if (tileKey != cachedTileX)
                    {
                        cachedTileX = tileKey;
                        var cell = cellRow + (tileX & 31);
                        if (tileX >= 32) cell += 1024;
                        var address = (mapBase + cell * 2) & 65535;
                        var entry = vram[address] | (vram[(address + 1) & 65535] << 8);
                        priority = (entry & 0x2000) != 0 ? high[layer] : low[layer];
                        hflip = (entry & 0x4000) != 0; var vflip = (entry & 0x8000) != 0;
                        var tile = entry & 1023;
                        if (bg.LargeTiles)
                        {
                            if (((bx & 8) != 0) != hflip) tile++;
                            if (((by & 8) != 0) != vflip) tile += 16;
                        }
                        var row = (by & 7) ^ (vflip ? 7 : 0);
                        address = ((bg.TileBase << 13) + (tile & 1023) * tileBytes + row * 2) & 65535;
                        plane0 = vram[address]; plane1 = vram[(address + 1) & 65535];
                        if (fourBit) { plane2 = vram[(address + 16) & 65535]; plane3 = vram[(address + 17) & 65535]; }
                        paletteBase = ((mode1 ? 0 : layer * 32) + ((entry >> 10) & 7) * (fourBit ? 16 : 4)) * 2;
                    }
                    var pixel = y * 256 + x;
                    if (priority <= priorities[pixel]) continue;
                    var bit = (bx & 7) ^ (hflip ? 0 : 7);
                    var color = ((plane0 >> bit) & 1) | (((plane1 >> bit) & 1) << 1);
                    if (fourBit) color |= ((plane2 >> bit) & 1) << 2 | ((plane3 >> bit) & 1) << 3;
                    if (color == 0) continue;
                    var paletteOffset = paletteBase + color * 2;
                    var bgr = palette[paletteOffset] | (palette[paletteOffset + 1] << 8);
                    var offset = pixel * 4;
                    var red = bgr & 31; var green = (bgr >> 5) & 31; var blue = (bgr >> 10) & 31;
                    if (mode1 && layer == 1 && bg2FixedSubtract != 0)
                    {
                        red = Math.Max(0, red - bg2FixedSubtract);
                        green = Math.Max(0, green - bg2FixedSubtract);
                        blue = Math.Max(0, blue - bg2FixedSubtract);
                    }
                    if(mode1 && layer==1 && (bg2FixedAdd!=0 || bg2FixedAddHalf))
                    {
                        var shift=bg2FixedAddHalf?1:0;
                        red=Math.Min(31,(red+bg2FixedAdd)>>shift);green=Math.Min(31,(green+bg2FixedAdd)>>shift);blue=Math.Min(31,(blue+bg2FixedAdd)>>shift);
                    }
                    pixels[offset] = Expand(red); pixels[offset + 1] = Expand(green);
                    pixels[offset + 2] = Expand(blue); pixels[offset + 3] = 255;
                    priorities[pixel] = priority;
                    if (mathOwners is not null) mathOwners[pixel] = (byte)layer;
                }
            }
        }
        if (opaqueBackdrop)
        {
            var backdrop = palette[0] | (palette[1] << 8);
            for (var offset = 0; offset < pixels.Length; offset += 4)
            {
                if (pixels[offset + 3] != 0) continue;
                pixels[offset] = Expand(backdrop & 31); pixels[offset + 1] = Expand((backdrop >> 5) & 31);
                pixels[offset + 2] = Expand((backdrop >> 10) & 31); pixels[offset + 3] = 255;
            }
        }
        if(clipMain)
            for(var offset=0;offset<pixels.Length;offset+=4)
                pixels.AsSpan(offset,3).Clear();
        if (mathOwners is not null)
        {
            var mathLayers = fixedRgb is not null || subscreen is not null?fixedRgbLayers:fixedSubtract != 0 ? fixedSubtractLayers : fixedAddLayers;
            for (var pixel = 0; pixel < mathOwners.Length; pixel++)
            {
                var owner = mathOwners[pixel];
                if ((mathLayers & (1 << owner)) == 0 ||
                    owner == 4 && mathEligible![pixel] == 0) continue;
                var offset = pixel * 4;
                if(fixedRgb is not null || subscreen is not null)
                {
                    // Alpha marks a real subscreen layer; transparency uses
                    // fixed colour, not main-screen CGRAM backdrop colour.
                    var hasSub=subscreen is not null && subscreen[offset+3]!=0;
                    if(!hasSub && fixedRgb is null)continue; // Preserve unknown fixed-colour history.
                    var source=hasSub?(subscreen![offset]>>3)|((subscreen[offset+1]>>3)<<5)|((subscreen[offset+2]>>3)<<10):fixedRgb!.Value;
                    var main=(pixels[offset]>>3)|((pixels[offset+1]>>3)<<5)|((pixels[offset+2]>>3)<<10);
                    var mixed=OriginalPpuColorMath.Blend(main,source,fixedRgbSubtract,fixedRgbHalf && !clipMain && (subscreen is null || hasSub));
                    for(var channel=0;channel<3;channel++)pixels[offset+channel]=Expand((mixed>>(channel*5))&31);
                    continue;
                }
                for (var channel = 0; channel < 3; channel++)
                {
                    var delta=fixedRgb is{} rgb?((rgb>>(channel*5))&31)*(fixedRgbSubtract?-1:1):fixedAdd-fixedSubtract;
                    pixels[offset + channel] = Expand(Math.Clamp(
                        (pixels[offset + channel] >> 3) + delta, 0, 31));
                }
            }
        }
        return pixels;
    }

    private static byte Expand(int value) => (byte)((value << 3) | (value >> 2));
}
