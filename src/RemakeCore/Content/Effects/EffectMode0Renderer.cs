// SPDX-License-Identifier: GPL-3.0-only
// Mode0 addressing/priority derives from the existing byuu/bsnes-compatible
// snapshot kernel, retained by BizHawk5524c45c319609563a13dc949260b9b6d1eee48b.
namespace DbzLotss.RemakeCore.Content.Effects;

public sealed record EffectMode0Layer(byte Screen, byte TileBase, ushort ScrollX = 0, ushort ScrollY = 0, bool LargeTiles = false);
public sealed record EffectMode0Row(byte MainScreen, byte ObjectSelection);
// Resolved background offsets at positions on the final canvas, not video ports.
public sealed record EffectBackgroundScroll(int Pixel, int Layer, ushort X, ushort Y);
public sealed record EffectMode0Frame(IReadOnlyList<EffectMode0Layer> Backgrounds, byte MainScreen = 31,
    byte ObjectSelection = 0, bool OpaqueBackdrop = false, byte Brightness = 15)
{
    public EffectMode0Row[]? Rows { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public EffectBackgroundScroll[]? Scrolls { get; init; }
    public int RenderHeight { get; init; } = 224;
    public int FixedSubtract { get; init; }
    public byte FixedSubtractLayers { get; init; }
    public int FixedAdd { get; init; }
    public byte FixedAddLayers { get; init; }
}

// Plain Mode0 layers, objects and resolved background keyframes. No interlace,
// window, HDMA engine, machine scheduler or live video-port state is advanced.
public static class EffectMode0Renderer
{
    public const int Width = 256, Height = 224, ArenaFirstRow = 40, ArenaHeight = 128, ArenaRows = 127;

    public static byte[] Render(EffectVideoMemory video, IReadOnlyList<EffectMode0Layer> backgrounds,
        byte enabledLayers = 31, byte objectSelection = 0, bool opaqueBackdrop = false,
        int fixedSubtract = 0, byte fixedSubtractLayers = 0, int fixedAdd = 0, byte fixedAddLayers = 0)
        => Render(video, new EffectMode0Frame(backgrounds, enabledLayers, objectSelection, opaqueBackdrop)
        {
            FixedSubtract = fixedSubtract, FixedSubtractLayers = fixedSubtractLayers,
            FixedAdd = fixedAdd, FixedAddLayers = fixedAddLayers
        });

    public static byte[] Render(EffectVideoMemory video, EffectMode0Frame frame)
        => frame?.Scrolls is { Length: > 0 } ? ComposeScrolls(video, frame, false) : Compose(video, frame!, false);
    public static byte[] RenderArena(EffectVideoMemory video, EffectMode0Frame frame)
        => frame?.Scrolls is { Length: > 0 } ? ComposeScrolls(video, frame, true) : Compose(video, frame!, true);

    private static byte[] Compose(EffectVideoMemory video, EffectMode0Frame frame, bool arena,
        int? firstRow = null, int? rowLimit = null)
    {
        ArgumentNullException.ThrowIfNull(video);
        ArgumentNullException.ThrowIfNull(frame);
        if (frame.RenderHeight is not (224 or 239) || frame.Backgrounds is null || frame.Backgrounds.Count != 4 ||
            frame.Backgrounds.Any(layer => layer is null || layer.TileBase > 7) || frame.MainScreen > 31 || frame.Brightness > 15 ||
            frame.Rows is { } rows && (rows.Length != frame.RenderHeight || rows.Any(row => row is null || row.MainScreen > 31)) ||
            frame.FixedSubtract is < 0 or > 31 || frame.FixedSubtract == 0 && frame.FixedSubtractLayers != 0 ||
            frame.FixedSubtract != 0 && (frame.FixedSubtractLayers == 0 || (frame.FixedSubtractLayers & ~63) != 0) ||
            frame.FixedAdd is < 0 or > 31 || frame.FixedAdd == 0 && frame.FixedAddLayers != 0 ||
            frame.FixedAdd != 0 && (frame.FixedAddLayers == 0 || (frame.FixedAddLayers & ~63) != 0 || frame.FixedSubtract != 0))
            throw new ArgumentException("Invalid Mode0 snapshot settings.", nameof(frame));
        if (frame.Scrolls is { } scrolls)
        {
            if (scrolls.Length > 1024) throw new ArgumentException("Too many resolved background keyframes.", nameof(frame));
            var previous = -1;
            foreach (var scroll in scrolls)
            {
                if (scroll is null || scroll.Pixel < previous || scroll.Pixel < 0 ||
                    scroll.Pixel >= Width * frame.RenderHeight || scroll.Layer is < 0 or > 3)
                    throw new ArgumentException("Invalid resolved background keyframe.", nameof(frame));
                previous = scroll.Pixel;
            }
        }
        var result = new byte[Width * (rowLimit ?? (arena ? ArenaHeight : frame.RenderHeight)) * 4];
        var vram = video.Vram.Span;
        var palette = video.Cgram.Span;
        ReadOnlySpan<byte> low = [8, 7, 2, 1];
        ReadOnlySpan<byte> high = [11, 10, 5, 4];
        Span<byte> priorities = stackalloc byte[Width];
        Span<byte> eligible = stackalloc byte[Width];
        Span<byte> owners = stackalloc byte[Width];
        Span<int> sampledX = stackalloc int[Width];
        var rowCount = rowLimit ?? (arena ? ArenaRows : frame.RenderHeight);
        for (var outputRow = 0; outputRow < rowCount; outputRow++)
        {
            var y = outputRow + (firstRow ?? (arena ? ArenaFirstRow : 0));
            var rowSettings = frame.Rows?[y];
            var enabled = rowSettings?.MainScreen ?? frame.MainScreen;
            var objects = rowSettings?.ObjectSelection ?? frame.ObjectSelection;
            if (arena && (enabled & 1) != 0) continue;
            if (arena) enabled &= 30;
            priorities.Clear();
            eligible.Clear();
            var pixels = result.AsSpan(outputRow * Width * 4, Width * 4);
            if ((enabled & 16) != 0) EffectSpriteSnapshot.RenderRow(video, y + 1, objects, pixels, priorities, eligible);
            for (var x = 0; x < Width; x++) owners[x] = priorities[x] != 0 ? (byte)4 : (byte)5;
            for (var layer = 0; layer < 4; layer++)
            {
                if ((enabled & (1 << layer)) == 0) continue;
                var bg = frame.Backgrounds[layer];
                var shift = bg.LargeTiles ? 4 : 3;
                var wide = (bg.Screen & 1) != 0;
                var tall = (bg.Screen & 2) != 0;
                var widthMask = (32 << shift << (wide ? 1 : 0)) - 1;
                var heightMask = (32 << shift << (tall ? 1 : 0)) - 1;
                var mapBase = (bg.Screen & 0x7C) << 9;
                for (var x = 0; x < Width; x++) sampledX[x] = (x + bg.ScrollX) & widthMask;
                var by = (y + 1 + bg.ScrollY) & heightMask;
                var tileY = by >> shift;
                var cellRow = (tileY & 31) * 32 + (tileY >= 32 ? wide ? 2048 : 1024 : 0);
                var cachedTile = -1;
                var horizontalFlip = false;
                var plane0 = 0;
                var plane1 = 0;
                var paletteBase = 0;
                byte priority = 0;
                for (var x = 0; x < Width; x++)
                {
                    var bx = sampledX[x];
                    var tileX = bx >> shift;
                    var tileKey = bg.LargeTiles ? bx >> 3 : tileX;
                    if (tileKey != cachedTile)
                    {
                        cachedTile = tileKey;
                        var cell = cellRow + (tileX & 31) + (tileX >= 32 ? 1024 : 0);
                        var address = (mapBase + cell * 2) & 65535;
                        var entry = vram[address] | vram[(address + 1) & 65535] << 8;
                        priority = (entry & 0x2000) != 0 ? high[layer] : low[layer];
                        horizontalFlip = (entry & 0x4000) != 0;
                        var verticalFlip = (entry & 0x8000) != 0;
                        var tile = entry & 1023;
                        if (bg.LargeTiles)
                        {
                            if (((bx & 8) != 0) != horizontalFlip) tile++;
                            if (((by & 8) != 0) != verticalFlip) tile += 16;
                        }
                        var row = (by & 7) ^ (verticalFlip ? 7 : 0);
                        address = ((bg.TileBase << 13) + (tile & 1023) * 16 + row * 2) & 65535;
                        plane0 = vram[address];
                        plane1 = vram[(address + 1) & 65535];
                        paletteBase = (layer * 32 + ((entry >> 10) & 7) * 4) * 2;
                    }
                    if (priority <= priorities[x]) continue;
                    var bit = (bx & 7) ^ (horizontalFlip ? 0 : 7);
                    var color = ((plane0 >> bit) & 1) | (((plane1 >> bit) & 1) << 1);
                    if (color == 0) continue;
                    var offset = paletteBase + color * 2;
                    var bgr = palette[offset] | palette[offset + 1] << 8;
                    pixels[x * 4] = Expand(bgr);
                    pixels[x * 4 + 1] = Expand(bgr >> 5);
                    pixels[x * 4 + 2] = Expand(bgr >> 10);
                    pixels[x * 4 + 3] = 255;
                    priorities[x] = priority;
                    owners[x] = (byte)layer;
                }
            }
            if (frame.OpaqueBackdrop)
            {
                var backdrop = palette[0] | palette[1] << 8;
                for (var x = 0; x < Width; x++)
                {
                    if (pixels[x * 4 + 3] != 0) continue;
                    pixels[x * 4] = Expand(backdrop);
                    pixels[x * 4 + 1] = Expand(backdrop >> 5);
                    pixels[x * 4 + 2] = Expand(backdrop >> 10);
                    pixels[x * 4 + 3] = 255;
                }
            }
            var amount = frame.FixedAdd - frame.FixedSubtract;
            var mathMask = frame.FixedSubtract != 0 ? frame.FixedSubtractLayers : frame.FixedAddLayers;
            for (var x = 0; x < Width; x++)
            {
                var owner = owners[x];
                if ((mathMask & (1 << owner)) != 0 && (owner != 4 || eligible[x] != 0))
                    for (var channel = 0; channel < 3; channel++)
                        pixels[x * 4 + channel] = Expand(Math.Clamp((pixels[x * 4 + channel] >> 3) + amount, 0, 31));
                if (frame.Brightness != 15)
                    for (var channel = 0; channel < 3; channel++)
                        pixels[x * 4 + channel] = (byte)(pixels[x * 4 + channel] * frame.Brightness / 15);
            }
        }
        return result;
    }

    private static byte[] ComposeScrolls(EffectVideoMemory video, EffectMode0Frame frame, bool arena)
    {
        // Validate the complete snapshot and keyframe order without drawing.
        _ = Compose(video, frame, arena, 0, 0);
        var first = (arena ? ArenaFirstRow : 0) * Width;
        var end = (arena ? ArenaFirstRow + ArenaRows : frame.RenderHeight) * Width;
        var result = new byte[Width * (arena ? ArenaHeight : frame.RenderHeight) * 4];
        var layers = frame.Backgrounds.ToArray();
        var snapshot = frame with { Backgrounds = layers, Scrolls = null };
        var cursor = first;
        void CopyRange(int from, int to)
        {
            if (from >= to) return;
            var row = from / Width;
            var rows = (to - 1) / Width - row + 1;
            // Only boundary rows are drawn again. A short scroll sequence does
            // not require composing the complete scene for every keyframe.
            var pixels = Compose(video, snapshot, arena, row, rows);
            pixels.AsSpan((from - row * Width) * 4, (to - from) * 4)
                .CopyTo(result.AsSpan((from - first) * 4));
        }
        foreach (var scroll in frame.Scrolls!)
        {
            if (scroll.Pixel >= end) break;
            if (scroll.Pixel > cursor) CopyRange(cursor, scroll.Pixel);
            layers[scroll.Layer] = layers[scroll.Layer] with { ScrollX = scroll.X, ScrollY = scroll.Y };
            cursor = Math.Max(cursor, scroll.Pixel);
        }
        CopyRange(cursor, end);
        return result;
    }

    private static byte Expand(int color) => (byte)(((color & 31) << 3) | ((color & 31) >> 2));
}
