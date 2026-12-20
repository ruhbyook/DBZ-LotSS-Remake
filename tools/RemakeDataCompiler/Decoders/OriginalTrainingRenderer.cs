using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

internal sealed record OriginalTrainingDisplay(OriginalMode0Layer[] Backgrounds, byte MainScreen, byte Objects,
    byte HdmaEnable, byte Brightness, byte[] RasterValues);
internal sealed record OriginalTrainingScanline(int Row, byte MainScreen, byte Objects);

// Untimed scene snapshot. The existing DMA engine interprets the ROM's scanline tables.
internal static class OriginalTrainingRenderer
{
    internal static byte[] Render(OriginalEffectData data, OriginalVideoMemory video,
        IReadOnlyList<OriginalVideoRegisterWrite> setup, OriginalTrainingDisplay display,
        Action<OriginalTrainingScanline>? observe = null)
        => RenderSnapshot(data, video, setup, display, false, true, observe);

    // The desktop battle panel supplies its own HUD. Extract only the arena rows
    // selected by the original HDMA table, including transparent effect backgrounds.
    internal static byte[] RenderArena(OriginalEffectData data, OriginalVideoMemory video,
        IReadOnlyList<OriginalVideoRegisterWrite> setup, OriginalTrainingDisplay display, bool opaqueBackdrop)
        => RenderSnapshot(data, video, setup, display, true, opaqueBackdrop, null);

    private static byte[] RenderSnapshot(OriginalEffectData data, OriginalVideoMemory video,
        IReadOnlyList<OriginalVideoRegisterWrite> setup, OriginalTrainingDisplay display,
        bool arenaOnly, bool opaqueBackdrop, Action<OriginalTrainingScanline>? observe)
    {
        if (display.Backgrounds.Length != 4 || display.RasterValues.Length != 5 || display.Brightness > 15 ||
            display.HdmaEnable is not (0 or 0x18)) throw new NotSupportedException("Unsupported training display state.");
        var mask = display.MainScreen; var objects = display.Objects;
        void Port(int a, byte v)
        {
            if (a == 0x212C) mask = v;
            else if (a == 0x2101) objects = v;
            else throw new NotSupportedException($"Unsupported training raster write {a:X4}.");
        }
        byte Read(int address)
        {
            var bank = address >> 16; var offset = address & 65535;
            if ((bank & 127) < 0x40 && offset < 0x2000 || bank == 0x7E)
            {
                var index = offset switch { 0xAE => 0, 0xAF => 1, 0xB3 => 2, 0xB4 => 3, 0xB5 => 4, _ => -1 };
                if (index < 0) throw new NotSupportedException("Training HDMA read outside its captured display bytes.");
                return display.RasterValues[index];
            }
            return data.ReadByte(address);
        }
        var dma = new OriginalDmaTransfers(Read, Port, _ => { });
        foreach (var write in setup)
            if (write.Address is < 0x4330 or > 0x4347 || !dma.WriteRegister((ushort)write.Address, write.Value))
                throw new NotSupportedException("Unexpected training HDMA setup register.");
        dma.WriteRegister(0x420C, display.HdmaEnable); dma.ResetHdmaFrame(); dma.InitializeHdma();
        var images = new Dictionary<(byte Mask, byte Objects), byte[]>(); var pixels = new byte[256 * 224 * 4];
        for (var row = 0; row < 224; row++)
        {
            // As in the opening renderer, the preceding HBlank supplies this visible scanline.
            dma.RunHdmaLine();
            if (mask > 31 || objects is not (0 or 1)) throw new NotSupportedException("Unsupported training layer/object selection.");
            observe?.Invoke(new(row, mask, objects));
            if (arenaOnly && (mask & 1) != 0) continue;
            var visibleMask = arenaOnly ? (byte)(mask & 30) : mask;
            if (!images.TryGetValue((mask, objects), out var image))
            {
                image = OriginalMode0Renderer.Render(video, display.Backgrounds, visibleMask, objects, opaqueBackdrop);
                images.Add((mask, objects), image);
            }
            image.AsSpan(row * 1024, 1024).CopyTo(pixels.AsSpan(row * 1024, 1024));
        }
        if (display.Brightness != 15)
            for (var i = 0; i < pixels.Length; i++) if ((i & 3) != 3) pixels[i] = (byte)(pixels[i] * display.Brightness / 15);
        return pixels;
    }
}
