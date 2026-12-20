using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

internal static partial class PcOrdinaryBarrageBindingChecks
{
    private static object ModernPaletteTables(PcContent content, byte[] rom, ModernIndexedInput item)
    {
        var checks = 0;
        var phaseFrames = 0;
        var variableCopies = 0;
        var flashTicks = 0;
        long visibleColorComparisons = 0;
        long postTickWords = 0;
        var observedPostTicks = 0;
        long unreferencedRamWords = 0;
        long matchedCapturedWords = 0;
        var hiddenMirrorExceptions = new List<object>();
        void Check(bool condition, string message)
        {
            checks++;
            if (!condition) throw new InvalidDataException(message);
        }
        var packetSha = item.PacketSha;
        var proofSha = item.SourceSha;
        var row = item.Row;
        var bank = content.Data.BattleArtwork!.Skills!;
        var clip = item.Clip;
        var data = bank.PaletteAnimations ?? throw new InvalidDataException("Indexed palette tables are missing.");
        var paletteClip = data.Clips.Single(value => value.Clip == clip);
        var geometryPhase = item.Clock4F & 7;
        var paletteFrames = paletteClip.Phases.Single(value => value.Phase == geometryPhase).Frames;
        var required = PcSkillPaletteData.RequiredPhases(bank, clip);
        Check(paletteClip.Phases.Select(value => value.Phase).Order().SequenceEqual(required),
            "The referenced-color union covers the exact registered cue-parity geometry phases.");
        var draws = row.GetProperty("DrawComponents").EnumerateArray().ToArray();
        var ticks = row.GetProperty("PaletteCopies").EnumerateArray().ToDictionary(tick => tick.GetProperty("AfterFrame").GetInt32());
        var tickStates = item.Action == 1
            ? row.GetProperty("PaletteTickStates").EnumerateArray().ToDictionary(tick => tick.GetProperty("AfterFrame").GetInt32())
            : ticks;
        Check(tickStates.Keys.Order().SequenceEqual(Enumerable.Range(0, draws.Length)),
            "Every source service tick, including the final tick, retains its captured state.");
        if (item.Action == 1)
            Check(tickStates.Values.All(tick => Convert.FromBase64String(tick.GetProperty("PaletteRam").GetString()!).Length == 512),
                "Each raw1 post-service palette snapshot retains all512 captured RAM bytes.");
        var events = row.GetProperty("PaletteEvents").EnumerateArray().ToDictionary(tick => tick.GetProperty("AfterFrame").GetInt32());
        bool Flashed(int frame) => events.TryGetValue(frame, out var paletteEvent) && paletteEvent.GetProperty("Flashed").GetBoolean();
        var original = new OriginalEffectData(rom);
        var flashCommands = row.GetProperty("SourceCommandSites").EnumerateArray()
            .Where(command => command.GetProperty("Command").GetInt32() == 0x32)
            .ToLookup(command => command.GetProperty("Frame").GetInt32());
        var flashCounters = new int[draws.Length];
        var remainingFlash = 0;
        for (var frame = 0; frame < draws.Length; frame++)
        {
            foreach (var command in flashCommands[frame])
            {
                var address = 0x1E0000 | command.GetProperty("AbsoluteCommandCursor").GetInt32();
                Check(original.ReadByte(address) == 0x32, "The primary stream confirms each flash control command.");
                remainingFlash = original.ReadByte(address + 1);
            }
            flashCounters[frame] = remainingFlash;
            Check(Flashed(frame) == (remainingFlash != 0), "The source flash events agree with the original command operands and countdown.");
            if (remainingFlash is > 0 and < 255) remainingFlash--;
        }
        byte FlashColor(int frame, int clock) => flashCounters[frame] != 255 && (clock & 4) != 0 ? (byte)0xCC : (byte)0xFF;
        Check(paletteFrames.Length == draws.Length && draws.Length == row.GetProperty("Frames").GetInt32(),
            "Every actual source frame has a native 256-phase table.");
        var indexedImages = data.Images.ToDictionary(image => image.Image, StringComparer.Ordinal);
        var visibleColors = paletteFrames.Select((frame, frameIndex) =>
        {
            var used = new HashSet<byte>();
            var geometryFrames = paletteClip.Phases.Select(geometry => geometry.Frames[frameIndex]).ToArray();
            var images = geometryFrames.SelectMany(geometry => geometry.Front.Concat(geometry.Back)).Select(sprite => sprite.Image);
            foreach (var geometry in geometryFrames)
                if (geometry.Background.Image is { } backgroundImage) images = images.Append(backgroundImage);
            foreach (var image in images.Distinct(StringComparer.Ordinal))
            {
                var indices = indexedImages[image].Indices;
                var pixels = content.Pixels(image);
                Check(pixels.Length == indices.Length * 4, "Indexed image alpha and color geometry agree.");
                for (var pixel = 0; pixel < indices.Length; pixel++)
                    if (pixels[pixel * 4 + 3] != 0) used.Add(indices[pixel]);
            }
            if (geometryFrames.Any(geometry => geometry.Background.Fill is not null)) used.Add(0);
            return used.ToArray();
        }).ToArray();
        var actualPhase = item.Clock51 & 255;
        byte[] Cgram(int frame) => Convert.FromBase64String(draws[frame].GetProperty("Components")
            .GetProperty("PaletteState").GetProperty("Cgram").GetString()!);
        byte[] DrawingPalette(int frame) => item.Action == 1 ? Cgram(frame)
            : Convert.FromBase64String(draws[frame].GetProperty("PaletteRam").GetString()!);
        int ServiceClock(int phase, int frame)
        {
            var clock = (phase + frame) & 255;
            return frame == draws.Length - 1 ? (clock & 0xF9) | 2 : clock;
        }
        int ObservedClock(int frame) => tickStates[frame].GetProperty("SourceClock51").GetInt32() & 255;
        int TickLayers(int frame) => tickStates[frame].GetProperty("ActiveLayers").GetInt32();
        void ApplyTick(int frame, int phase, bool[] changed, byte[] replacement, bool[] unknown)
        {
            var tick = ticks[frame];
            var clock = ServiceClock(phase, frame);
            foreach (var copy in tick.GetProperty("Copies").EnumerateArray())
            {
                var start = copy.GetProperty("Destination").GetInt32() - 0x200;
                var length = copy.GetProperty("Length").GetInt32();
                var source = ModernPaletteSource(original, copy, clock, ObservedClock(frame));
                for (var offset = 0; offset < length; offset++)
                {
                    changed[start + offset] = source >= 0;
                    unknown[start + offset] = source < 0;
                    if (source >= 0) replacement[start + offset] = original.ReadByte(source + offset);
                }
            }
            var background = TickLayers(frame) & 14;
            if (background != 0)
            {
                var start = (background & 8) != 0 ? 0xC0 : (background & 4) != 0 ? 0x80 : 0x40;
                for (var offset = 0; offset < 2; offset++)
                {
                    changed[offset] = changed[start + offset];
                    unknown[offset] = unknown[start + offset];
                    replacement[offset] = replacement[start + offset];
                }
            }
            if (!Flashed(frame)) return;
            var color = FlashColor(frame, clock);
            changed[0] = changed[1] = true;
            unknown[0] = unknown[1] = false;
            replacement[0] = replacement[1] = color;
            for (var at = 0x40; at < 0x100; at++)
            {
                changed[at] = true;
                unknown[at] = false;
                replacement[at] = color;
            }
        }
        foreach (var tick in ticks.Values)
        {
            var frame = tick.GetProperty("AfterFrame").GetInt32();
            var observedClock = ObservedClock(frame);
            var drawingClock = (actualPhase + frame) & 255;
            var expectedClock = frame == draws.Length - 1 ? (drawingClock & 0xF9) | 2 : drawingClock;
            Check(observedClock == expectedClock, "The palette service retains drawing time and the final CA10 clock reset.");
            foreach (var copy in tick.GetProperty("Copies").EnumerateArray())
            {
                var handler = copy.GetProperty("Handler").GetInt32();
                Check(original.ReadWord(0x05FA51 + copy.GetProperty("Tier").GetInt32() * 2) == handler,
                    "The primary palette dispatch table pins each reached handler.");
                var source = ModernPaletteSource(original, copy, observedClock, observedClock);
                if (source < 0) continue;
                Check(source == copy.GetProperty("Source").GetInt32(), "The independent formula matches the actual source copy.");
                variableCopies++;
            }
            if (item.Action == 1)
            {
                // Drawing-time CGRAM and post-service RAM are independent
                // observations. A source command can change B0 between them.
                // The separately captured service state also covers the final
                // tick, after which there is no additional drawing.
                var changed = new bool[512];
                var replacement = new byte[512];
                var unknown = new bool[512];
                ApplyTick(frame, actualPhase, changed, replacement, unknown);
                var post = Convert.FromBase64String(tickStates[frame].GetProperty("PaletteRam").GetString()!);
                for (var at = 0; at < post.Length; at += 2)
                {
                    if (!changed[at] || !changed[at + 1] || unknown[at] || unknown[at + 1]) continue;
                    var expectedWord = replacement[at] | replacement[at + 1] << 8;
                    Check((post[at] | post[at + 1] << 8) == expectedWord,
                        "The same-tick captured source RAM retains the independently computed palette copy/flash word at " + frame + "/" + at);
                    postTickWords++;
                }
                observedPostTicks++;
                if (Flashed(frame)) flashTicks++;
                continue;
            }
            if (!Flashed(frame)) continue;
            var observed = Convert.FromBase64String(tick.GetProperty("PaletteRam").GetString()!);
            var expected = FlashColor(frame, observedClock);
            Check(observed[0] == expected && observed[1] == expected &&
                  observed.AsSpan(0x40, 0xC0).ToArray().All(value => value == expected),
                "The observed flash follows its original finite or constant-white command mode.");
            flashTicks++;
        }
        for (var phase = 0; phase < 256; phase++)
        {
            var changed = new bool[512];
            var replacement = new byte[512];
            var unknown = new bool[512];
            for (var frame = 0; frame < draws.Length; frame++)
            {
                var expected = DrawingPalette(frame);
                for (var at = 0; at < expected.Length; at++)
                    if (changed[at]) expected[at] = replacement[at];
                var palette = data.Palettes[paletteFrames[frame].Palettes[phase]];
                Check(palette.Length == 512, "The selected native palette retains all 256 CGRAM words.");
                if (phase == actualPhase)
                {
                    var actualCgram = Convert.FromBase64String(draws[frame].GetProperty("Components")
                        .GetProperty("PaletteState").GetProperty("Cgram").GetString()!);
                    if (item.Action == 1)
                    {
                        foreach (var at in Enumerable.Range(0, 128).Select(word => word * 2)
                                     .Concat(Enumerable.Range(0xF0, 16).Select(word => word * 2)))
                        {
                            var capturedWord = (actualCgram[at] | actualCgram[at + 1] << 8) & 0x7FFF;
                            var nativeWord = (palette[at] | palette[at + 1] << 8) & 0x7FFF;
                            if (capturedWord == nativeWord)
                            {
                                matchedCapturedWords++;
                                continue;
                            }
                            Check(item.ClockOnlyProjection && (unknown[at] || unknown[at + 1]) &&
                                  !visibleColors[frame].Contains((byte)(at / 2)),
                                "Captured RGB555 differs outside an unreferenced clock-projection RAM mirror at " + frame + "/" + at);
                            hiddenMirrorExceptions.Add(new { Frame = frame, ByteOffset = at, ColorIndex = at / 2,
                                CapturedWord = capturedWord, NativeWord = nativeWord,
                                TrackedRamCopy = true, UnreferencedInEveryGeometryPhase = true });
                        }
                    }
                    else
                        Check(actualCgram.AsSpan(0, 256).SequenceEqual(palette.AsSpan(0, 256)) &&
                              actualCgram.AsSpan(0x1E0, 32).SequenceEqual(palette.AsSpan(0x1E0, 32)),
                            "The actual phase retains exact uploaded BG and effect-OBJ palette bytes at frame=" + frame);
                }
                var geometryPalettes = paletteClip.Phases.Select(geometry => data.Palettes[geometry.Frames[frame].Palettes[phase]]).ToArray();
                foreach (var color in visibleColors[frame])
                {
                    var at = color * 2;
                    if (item.Action == 1)
                        Check(!unknown[at] && !unknown[at + 1],
                            "A source RAM-copy word is referenced by opaque nonbody pixels at " + frame + "/" + color);
                    var expectedColor = (expected[at] | expected[at + 1] << 8) & 0x7FFF;
                    for (var geometry = 0; geometry < geometryPalettes.Length; geometry++)
                    {
                        var selected = geometryPalettes[geometry];
                        var nativeColor = (selected[at] | selected[at + 1] << 8) & 0x7FFF;
                        Check(expectedColor == nativeColor,
                            "Referenced color mismatch at initial51=" + phase + ", frame=" + frame + ", geometry=" + geometry + ", CGRAM=" + color);
                        visibleColorComparisons++;
                    }
                }
                if (item.Action == 1)
                    for (var word = 0; word < 256; word++)
                        if (unknown[word * 2] || unknown[word * 2 + 1]) unreferencedRamWords++;
                phaseFrames++;
                ApplyTick(frame, phase, changed, replacement, unknown);
            }
        }
        Check(ModernFileSha(item.PacketPath) == packetSha && ModernFileSha(item.SourcePath) == proofSha,
            "The retained fixture and source reports remain unchanged.");
        using var archiveStream = File.OpenRead(item.ContentPath);
        return new { Passed = true, Checks = checks, item.Actor, item.Target, item.Action, NativeClip = clip, item.ClockOnlyProjection, item.SourceProfileOnly,
            NativeContextSha256 = packetSha, SourceProofSha256 = proofSha,
            ContentSha256 = Convert.ToHexString(SHA256.HashData(archiveStream)), InitialClock51Phases = 256,
            GeometryClock4FPhase = geometryPhase, ReferencedGeometryPhases = required.Length, PaletteFormulaReplayPasses = 256,
            SourceFrames = draws.Length, PalettePhaseFrames = phaseFrames,
            ActualRawPaletteBytesCompared = item.Action == 1 ? 0L : (long)draws.Length * 288,
            ActualRgb555PaletteWordsCompared = matchedCapturedWords,
            ActualCapturedPaletteMetadataWords = item.Action == 1 ? (long)draws.Length * 144 : 0,
            HiddenClockMirrorMetadataExceptions = hiddenMirrorExceptions.Count,
            HiddenClockMirrorMetadataExceptionDetails = hiddenMirrorExceptions,
            ClockProjectionOnlyMetadataExceptions = true,
            CapturedRaw1PostTicksCompared = observedPostTicks, CapturedRaw1PostTickWordsCompared = postTickWords,
            Raw1FinalPostTickCapturedAndCompared = item.Action == 1 && observedPostTicks == draws.Length,
            Raw1PaletteServiceClockAndLayersSource = item.Action == 1 ? "Captured PaletteTickStates after service" : null,
            UnknownRamCopyReferencedWords = 0, UnknownRamCopyUnreferencedWordPhaseFrames = unreferencedRamWords,
            Raw1ExpectedPaletteSource = item.Action == 1 ? "Retained drawing CGRAM plus independent prior copy/flash math" : null,
            ReferencedOpaqueColorComparisons = visibleColorComparisons, AlternatePhaseHiddenBanksCompared = false,
            ActualVariableCopiesVerified = variableCopies, ActualFlashTicksVerified = flashTicks, ConstantWhiteFlashTicks = flashCounters.Count(value => value == 255),
            IndependentRomFormulas = true, NativePaletteEvaluatorCalled = false, SourceVmExecuted = false,
            BodyPaletteScope = "Unchanged4F body palettes covered by separate actual-frame binder",
            SourceFilmsAdded = 0, PublicGameplayInputs = 0, CampaignComplete = false };
    }
}
