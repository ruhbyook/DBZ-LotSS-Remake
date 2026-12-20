using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;

namespace DbzLotss.RemakeDataCompiler;

public static class PcBattleFullRasterChecks
{
    public static object Verify(OriginalEffectData source)
    {
        var random = new Random(15081);
        var vram = new byte[65536];
        var cgram = new byte[512];
        var oam = new byte[544];
        random.NextBytes(vram);
        random.NextBytes(cgram);
        for (var offset = 1; offset < cgram.Length; offset += 2) cgram[offset] &= 127;
        random.NextBytes(oam);
        var originalVideo = new OriginalVideoMemory(vram, cgram, oam);
        var nativeVideo = new EffectVideoMemory(vram, cgram, oam);
        var backgrounds = new OriginalMode0Layer[]
        { new(0x3C, 2, 13, 8), new(0x61, 3, 7, 18), new(0x69, 4, 34, 115), new(0x73, 5, 270, 211) };
        var nativeBackgrounds = backgrounds.Select(layer => new EffectMode0Layer(layer.Screen,
            layer.TileBase, layer.ScrollX, layer.ScrollY, layer.LargeTiles)).ToArray();
        // Source1D:8000's exact channel3/4 HDMA setup, interpreted by the
        // existing source DMA implementation, independently of SettingsFor.
        var setup = new OriginalVideoRegisterWrite[]
        {
            new(0x4330,0x40), new(0x4331,0x2C), new(0x4332,0x45), new(0x4333,0x80),
            new(0x4334,0x1D), new(0x4335,0xB3), new(0x4336,0), new(0x4337,0x20),
            new(0x4340,0x40), new(0x4341,1), new(0x4342,0x52), new(0x4343,0x80),
            new(0x4344,0x1D), new(0x4345,0xAE), new(0x4346,0), new(0x4347,0x1D)
        };
        var cases = 0;
        foreach (var phase in new byte[] { 0, 2, 3, 5 })
        foreach (var layers in new byte[] { 0, 1, 0x10, 0x18, 0x1C, 0x1F })
        {
            var memory = new EffectVmMemory(new byte[0x20000]);
            memory.WriteByte(0xAD, phase);
            memory.WriteByte(0xB0, layers);
            memory.WriteByte(0xB1, 1);
            memory.WriteByte(0xB2, 0x11);
            memory.WriteByte(0xAE, 0);
            memory.WriteByte(0xAF, 1);
            new OriginalBattleFrameCommit(memory).ExecuteTick();
            var display = new OriginalTrainingDisplay(backgrounds, 0, 0, 0x18, 15,
                new byte[] { 0, 1, (byte)memory.ReadByte(0xB3), 1, 0x11 });
            var observed = new List<OriginalTrainingScanline>();
            var expected = OriginalTrainingRenderer.Render(source, originalVideo, setup, display, observed.Add);
            var actual = EffectBattleRaster.Capture(nativeVideo, memory,
                new EffectMode0Frame(nativeBackgrounds, OpaqueBackdrop: true));
            if (!actual.Pixels.AsSpan().SequenceEqual(expected))
                throw new InvalidDataException($"Full battle raster differs for phase{phase}/layers{layers:X2}.");
            for (var y = 0; y < observed.Count; y++)
                if (actual.Settings!.Rows![y].MainScreen != observed[y].MainScreen ||
                    actual.Settings.Rows[y].ObjectSelection != observed[y].Objects)
                    throw new InvalidDataException("Native battle HDMA visibility differs at row" + y);
            var arenaSettings = new EffectMode0Frame(nativeBackgrounds,
                MainScreen: (byte)((layers & 14) | 16), OpaqueBackdrop: true);
            var reused = actual.TryArena(arenaSettings);
            var canReuse = phase >= 3 && layers == arenaSettings.MainScreen;
            if ((reused is not null) != canReuse)
                throw new InvalidDataException("Full-raster crop reuse admitted a different source row setting.");
            if (reused is not null && !reused.AsSpan().SequenceEqual(
                EffectMode0Renderer.RenderArena(nativeVideo, arenaSettings)))
                throw new InvalidDataException("Full-raster crop reuse changed the old arena pixels or padding.");
            cases++;
        }
        return new { Passed = true, FullSourceFrames = cases, SourcePixels = cases * 256 * 224,
            SourceScanlineMasks = cases * 224, SourceCpuExecuted = false, NewAssets = 0 };
    }
}
