using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

internal static class PcNativeBattleCaptionChecks
{
    public static object Run(byte[] rom, string moduleJson, ushort[]? requestedMessages = null)
    {
        var bytes = File.ReadAllBytes(moduleJson);
        var assets = JsonSerializer.Deserialize<PcNativeBattleGraphicsAssets>(bytes)
            ?? throw new InvalidDataException("Missing caption resource module.");
        var sourceHash = Convert.ToHexString(SHA256.HashData(rom));
        if (assets.Programs.SourceSha256 != sourceHash)
            throw new InvalidDataException("Caption resource source differs.");
        var module = PcNativeBattleGraphics.Load(bytes);
        var ids = requestedMessages ?? assets.Programs.Commands.Where(command => command.Opcode == 0x4F)
            .Select(command => (ushort)(command.Operands[0] | command.Operands[1] << 8))
            .Concat(assets.Programs.Commands.Any(command => command.Opcode == 0x65)
                ? new ushort[] { 0x137, 0x138 } : Array.Empty<ushort>()).Distinct().Order().ToArray();
        var source = new OriginalEffectData(rom);
        var constructor = typeof(OriginalBattleMessages).GetConstructor(
            BindingFlags.Instance | BindingFlags.NonPublic, null,
            [typeof(OriginalEffectData), typeof(EffectVmMemory), typeof(Action<byte, byte>),
                typeof(Action<byte>), typeof(bool)], null)
            ?? throw new MissingMethodException("Missing qualified source message owner constructor.");
        var rasterType = typeof(DbzLotss.RemakeDataCompiler.EffectGraphicsAssetCompiler).Assembly.GetType(
            "DbzLotss.RemakeDataCompiler.PcSuperSaiyanCaptionReference", throwOnError: true)!;
        var sourceRaster = Activator.CreateInstance(rasterType, source)!;
        var resolveRaster = rasterType.GetMethod("Resolve")!;
        var captionLayer = new EffectBattleCaptionLayer(module.Data);
        var rasterSamples = 0;
        var checks = 0;
        var ticks = 0;
        var cases = new List<object>();
        void Check(bool condition, string label)
        {
            checks++;
            if (!condition) throw new InvalidDataException(label);
        }
        foreach (var id in ids)
        {
            var initial = new EffectVmMemory(new byte[0x20000]);
            initial.WriteByte(0x1401, 0);
            initial.WriteByte(0x1441, 2);
            initial.WriteByte(0x1412, 1);
            initial.WriteByte(0x1452, 1);
            initial.WriteByte(0x14D2, 3);
            initial.WriteByte(0x1D0, 2);
            initial.WriteByte(0xD66, 0x1D);
            initial.WriteWord(0x14CF, 1234);
            new EffectBattleResultNumber(initial).FormatPendingDamage();
            var expectedMemory = new EffectVmMemory(initial.Bytes.Span.ToArray());
            var actualMemory = new EffectVmMemory(initial.Bytes.Span.ToArray());
            new OriginalBattleVisualScript(source, expectedMemory).InitializeBattleTable();
            new EffectBattleVisualScript(module.Data, actualMemory).InitializeBattleTable();
            new OriginalBattleVisualScript(source, expectedMemory).StartSelected(id);
            new EffectBattleVisualScript(module.Data, actualMemory).StartSelected(id);
            var expectedSounds = new List<byte>();
            var actualSounds = new List<byte>();
            var expectedMultiply = new List<(byte, byte)>();
            var actualMultiply = new List<(byte, byte)>();
            Action<byte, byte> multiply = (left, right) => expectedMultiply.Add((left, right));
            Action<byte> sound = expectedSounds.Add;
            var expected = (OriginalBattleMessages)constructor.Invoke(
                [source, expectedMemory, multiply, sound, true]);
            var actual = new EffectBattleMessages(module.Data, actualMemory,
                (left, right) => actualMultiply.Add((left, right)), actualSounds.Add);
            var expectedVideo = new OriginalVideoMemory();
            var actualVideo = new EffectVideoMemory();
            var expectedUpload = new OriginalVideoTransfers(source, expectedMemory, expectedVideo);
            var actualUpload = new EffectVideoTransfers(module.Data, actualMemory, actualVideo);
            var frames = 0;
            for (; frames < 1800 && actual.Active && actual.PendingGate is null; frames++)
            {
                expected.ExecuteTick();
                actual.ExecuteTick();
                Check(expectedMemory.Bytes.Span.SequenceEqual(actualMemory.Bytes.Span),
                    $"Caption {id:X4} frame {frames} full private memory differs.");
                Check(expectedSounds.SequenceEqual(actualSounds) && expectedMultiply.SequenceEqual(actualMultiply),
                    $"Caption {id:X4} frame {frames} ordered callbacks differ.");
                var left = expectedUpload.ExecuteBlankingUpload();
                var right = actualUpload.ExecuteBlankingUpload();
                Check(left.PaletteUploaded == right.PaletteUploaded &&
                    left.Transfers.Select(item => new EffectVramTransfer(item.Descriptor, item.Control,
                        item.SourceBank, item.SourceAddress, item.DestinationWord, item.Length)).SequenceEqual(right.Transfers) &&
                    left.RegisterWrites.Select(item => new EffectVideoWrite(item.Address, item.Value)).SequenceEqual(right.RegisterWrites),
                    $"Caption {id:X4} frame {frames} ordered uploads differ.");
                Check(expectedMemory.Bytes.Span.SequenceEqual(actualMemory.Bytes.Span) &&
                    expectedVideo.Vram.Span.SequenceEqual(actualVideo.Vram.Span) &&
                    expectedVideo.Cgram.Span.SequenceEqual(actualVideo.Cgram.Span) &&
                    expectedVideo.Oam.Span.SequenceEqual(actualVideo.Oam.Span),
                    $"Caption {id:X4} frame {frames} post-upload checkpoint differs.");
                if (frames is 8 or 24 or 64)
                {
                    var expectedPixels = (byte[])resolveRaster.Invoke(sourceRaster, [expectedMemory])!;
                    Check(expectedPixels.AsSpan().SequenceEqual(captionLayer.Render(actualMemory)),
                        $"Caption {id:X4} frame {frames} HUD pixels differ from the original raster.");
                    rasterSamples++;
                }
                foreach (var address in new[] { 0x4F, 0x51 })
                {
                    expectedMemory.WriteWord(address, expectedMemory.ReadWord(address) + 1);
                    actualMemory.WriteWord(address, actualMemory.ReadWord(address) + 1);
                }
                ticks++;
            }
            Check(frames < 1800, $"Caption {id:X4} did not complete or expose its typed gate.");
            Check(expectedMemory.ReadByte(0x71B) == actualMemory.ReadByte(0x71B),
                $"Caption {id:X4} final source completion differs.");
            var gate = actual.PendingGate;
            if (gate?.Kind == EffectCaptionGateKind.MessageEvent)
            {
                Check((expectedMemory.ReadByte(0x72E) & 127) == gate.Value,
                    $"Caption {id:X4} event request differs.");
                try
                {
                    actual.ExecuteTick();
                    throw new InvalidDataException("Unsupported caption event silently executed.");
                }
                catch (EffectCaptionGateRequiredException error)
                {
                    Check(error.Gate == gate, "Caption event lost its typed gate.");
                }
            }
            cases.Add(new { VisualId = id, Frames = frames, Completed = !actual.Active, Gate = gate,
                Sounds = actualSounds.ToArray(), FinalMemorySha256 = Hash(actualMemory.Bytes.Span) });
        }
        return new
        {
            Passed = true, Checks = checks, SourceNativeCaptions = ids.Length,
            SourceNativeCaptionTicks = ticks, Cases = cases,
            SourceSha256 = sourceHash, ModuleSha256 = Hash(bytes),
            FullPrivateMemoryBytes = 0x20000, NativeModuleOnlyResources = true,
            ActualPlayerCommands = 0, CpuFallbackCalls = 0,
            SourceCaptionRasterSamples = rasterSamples, InteractiveGatesAutoConfirmed = false,
            UnsupportedMessageSideEffectsExecuted = false
        };
    }

    private static string Hash(ReadOnlySpan<byte> bytes)
        => Convert.ToHexString(SHA256.HashData(bytes));
}
