namespace DbzLotss.RemakeCore.Content.Effects;

// Dedicated Mode7 owners supply their own complete pixels and leave Settings
// null. Mode0 captures always retain the exact per-row register settings.
public sealed record EffectBattleRaster(byte[] Pixels, EffectMode0Frame? Settings)
{
    // Source05:830D's frame commit and1D:8045/8052's HDMA tables.
    // These are register settings for the snapshot rasterizer, not a second
    // graphics tick. No private memory, queues or clocks are advanced.
    public static EffectMode0Frame SettingsFor(EffectVmMemory memory, EffectMode0Frame drawing, int renderHeight = 224)
    {
        var main = memory.ReadByte(0xAD) < 3 ? (byte)0 : (byte)memory.ReadByte(0xB0);
        var rows = new EffectMode0Row[renderHeight];
        for (var y = 0; y < rows.Length; y++)
        {
            var screen = y < 167 ? main : memory.ReadByte(y < 175 ? 0xB1 : 0xB2);
            var objects = memory.ReadByte(y < 167 ? 0xAE : 0xAF);
            rows[y] = new((byte)screen, (byte)objects);
        }
        return drawing with { MainScreen = main, Rows = rows, OpaqueBackdrop = true, RenderHeight = renderHeight };
    }

    // The old arena has127 source rows and one transparent padding row.
    // Return null when it cannot be extracted without changing old pixels.
    public byte[]? TryArena(EffectMode0Frame arena)
    {
        if (Settings is not { } full || Pixels.Length != 256 * full.RenderHeight * 4 ||
            !full.Backgrounds.SequenceEqual(arena.Backgrounds) ||
            !(full.Scrolls ?? []).SequenceEqual(arena.Scrolls ?? []) ||
            full.OpaqueBackdrop != arena.OpaqueBackdrop || full.Brightness != arena.Brightness ||
            full.FixedSubtract != arena.FixedSubtract || full.FixedSubtractLayers != arena.FixedSubtractLayers ||
            full.FixedAdd != arena.FixedAdd || full.FixedAddLayers != arena.FixedAddLayers)
            return null;
        for (var y = 40; y < 167; y++)
        {
            var row = full.Rows?[y];
            var main = row?.MainScreen ?? full.MainScreen;
            var objects = row?.ObjectSelection ?? full.ObjectSelection;
            var expected = arena.Rows?[y];
            if ((main & 1) != 0 || main != (expected?.MainScreen ?? arena.MainScreen) ||
                objects != (expected?.ObjectSelection ?? arena.ObjectSelection)) return null;
        }
        var pixels = new byte[256 * 128 * 4];
        Pixels.AsSpan(40 * 256 * 4, 127 * 256 * 4).CopyTo(pixels);
        return pixels;
    }

    public static EffectBattleRaster Capture(EffectVideoMemory video, EffectVmMemory memory,
        EffectMode0Frame drawing, int renderHeight = 224)
    {
        var settings = SettingsFor(memory, drawing, renderHeight);
        return new(EffectMode0Renderer.Render(video, settings), settings);
    }
}
