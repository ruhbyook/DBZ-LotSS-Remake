using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

internal static partial class PcOrdinaryBarrageBindingChecks
{
    internal static object RunSuperSaiyanPaletteTables(PcContent content, byte[] rom, string nativeContext,
        string sourceProof, string currentContent)
    {
        var checks = 0;
        var phaseFrames = 0;
        var variableCopies = 0;
        var flashTicks = 0;
        long visibleColorComparisons = 0;
        void Check(bool condition, string message)
        {
            checks++;
            if (!condition) throw new InvalidDataException(message);
        }
        var packetBytes = File.ReadAllBytes(nativeContext);
        var proofBytes = File.ReadAllBytes(sourceProof);
        var packetSha = Sha(packetBytes);
        var proofSha = Sha(proofBytes);
        var charged = packetSha == "D344DBAC4B3937709DFCF3136B463012B8A757AC8960E96C80F481931F64C8AD";
        Check(charged || packetSha == "F18B689DCED72E378FB618EC3268F89D31DA32AB4ACC849CCDE3A419E1D6D668",
            "The table check uses one retained actual normal or public Kami6 cast.");
        Check(proofSha == (charged ? "15C4BBF7800038F0AAE2CA85947ED17111F45D773340118D3420940DAD89A58D" :
            "264318FF5FCF0AA13DF69F2243578C7481103992DAA924C45F0F4542199E8485"),
            "The corrected phase2 source proof is pinned.");
        Check(Sha(rom) == "F5226E5174E8EEE85FF4700A99BE8E35759F41419C97295C73DD33B3CD16010C",
            "The independent byte formulas read the pinned cartridge.");
        using var packetDocument = JsonDocument.Parse(packetBytes);
        using var proofDocument = JsonDocument.Parse(proofBytes);
        var input = packetDocument.RootElement;
        var proof = proofDocument.RootElement;
        var row = proof.GetProperty("Cases").EnumerateArray().Single();
        Check(proof.GetProperty("Passed").GetBoolean() && proof.GetProperty("NativeContextSha256").GetString() == packetSha &&
              proof.GetProperty("EffectEntryAfterHeader").GetBoolean() && !proof.GetProperty("OriginalCpuExecuted").GetBoolean(),
            "The retained source records the actual post-header boundary without CPU execution.");
        var local = input.GetProperty("ActualLocalResult");
        var context = PcOrdinaryBarrageContext.Create(local.GetProperty("Hits").GetInt32(), local.GetProperty("Rank").GetInt32(),
            local.GetProperty("Modifier").GetInt32(), 0);
        var bank = content.Data.BattleArtwork!.Skills!;
        var clip = bank.Find(59, 3, false, false, 1,
            PcOrdinaryBarrageContext.Result(local.GetProperty("Hits").GetInt32(), local.GetProperty("Rank").GetInt32()),
            context, PcOrdinaryBarrageContext.Scene, 56) ?? throw new InvalidDataException("The actual P0 selector is missing.");
        var data = bank.PaletteAnimations ?? throw new InvalidDataException("Indexed palette tables are missing.");
        var paletteClip = data.Clips.Single(value => value.Clip == clip);
        var geometryPhase = input.GetProperty("SourceClock4F").GetInt32() & 7;
        var paletteFrames = paletteClip.Phases.Single(value => value.Phase == geometryPhase).Frames;
        Check(geometryPhase == 2, "The retained source body and geometry boundary is elapsed4F phase2.");
        Check(paletteClip.Phases.Length == 8 && paletteClip.Phases.Select(value => value.Phase).Order().SequenceEqual(Enumerable.Range(0, 8)),
            "The referenced-color union covers all eight geometry phases exactly.");
        var draws = row.GetProperty("DrawComponents").EnumerateArray().ToArray();
        var ticks = row.GetProperty("PaletteCopies").EnumerateArray().ToDictionary(tick => tick.GetProperty("AfterFrame").GetInt32());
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
        Check(paletteFrames.Length == draws.Length && draws.Length == (charged ? 652 : 583),
            "Every actual source frame has a native 256-phase table.");
        int SourceFor(int handler, int clock) => handler switch
        {
            0xFCAA => 0x1082BD + ((clock & 4) << 4),
            0xFCB3 => 0x1083BD + ((clock & 6) << 2),
            0xFBB2 => 0x08EE00 + ((clock & 4) << 1),
            0xFC1A or 0xFC76 => 0x1089FD + (clock % 3) * 8,
            _ => -1
        };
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
        var actualPhase = input.GetProperty("SourceClock51").GetInt32() & 255;
        foreach (var tick in ticks.Values)
        {
            var frame = tick.GetProperty("AfterFrame").GetInt32();
            var observedClock = tick.GetProperty("SourceClock51").GetInt32() & 255;
            var drawingClock = (actualPhase + frame) & 255;
            var expectedClock = frame == draws.Length - 1 ? (drawingClock & 0xF9) | 2 : drawingClock;
            Check(observedClock == expectedClock, "The palette service retains drawing time and the final CA10 clock reset.");
            foreach (var copy in tick.GetProperty("Copies").EnumerateArray())
            {
                var handler = copy.GetProperty("Handler").GetInt32();
                Check(original.ReadWord(0x05FA51 + copy.GetProperty("Tier").GetInt32() * 2) == handler,
                    "The primary palette dispatch table pins each reached handler.");
                var source = SourceFor(handler, observedClock);
                if (source < 0) continue;
                Check(source == copy.GetProperty("Source").GetInt32(), "The independent formula matches the actual source copy.");
                variableCopies++;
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
            for (var frame = 0; frame < draws.Length; frame++)
            {
                var expected = Convert.FromBase64String(draws[frame].GetProperty("PaletteRam").GetString()!);
                for (var at = 0; at < expected.Length; at++)
                    if (changed[at]) expected[at] = replacement[at];
                var palette = data.Palettes[paletteFrames[frame].Palettes[phase]];
                Check(palette.Length == 512, "The selected native palette retains all 256 CGRAM words.");
                if (phase == actualPhase)
                {
                    var actualCgram = Convert.FromBase64String(draws[frame].GetProperty("Components")
                        .GetProperty("PaletteState").GetProperty("Cgram").GetString()!);
                    Check(actualCgram.AsSpan(0, 256).SequenceEqual(palette.AsSpan(0, 256)) &&
                          actualCgram.AsSpan(0x1E0, 32).SequenceEqual(palette.AsSpan(0x1E0, 32)),
                        "The actual phase retains exact uploaded BG and effect-OBJ palette bytes at frame=" + frame);
                }
                var geometryPalettes = paletteClip.Phases.Select(geometry => data.Palettes[geometry.Frames[frame].Palettes[phase]]).ToArray();
                foreach (var color in visibleColors[frame])
                {
                    var at = color * 2;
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
                phaseFrames++;
                var tick = ticks[frame];
                var clock = (phase + frame) & 255;
                if (frame == draws.Length - 1) clock = (clock & 0xF9) | 2;
                foreach (var copy in tick.GetProperty("Copies").EnumerateArray())
                {
                    var start = copy.GetProperty("Destination").GetInt32() - 0x200;
                    var length = copy.GetProperty("Length").GetInt32();
                    var source = SourceFor(copy.GetProperty("Handler").GetInt32(), clock);
                    for (var offset = 0; offset < length; offset++)
                    {
                        changed[start + offset] = source >= 0;
                        if (source >= 0) replacement[start + offset] = original.ReadByte(source + offset);
                    }
                }
                var background = tick.GetProperty("ActiveLayers").GetInt32() & 14;
                if (background != 0)
                {
                    var start = (background & 8) != 0 ? 0xC0 : (background & 4) != 0 ? 0x80 : 0x40;
                    for (var offset = 0; offset < 2; offset++)
                    {
                        changed[offset] = changed[start + offset];
                        replacement[offset] = replacement[start + offset];
                    }
                }
                if (Flashed(frame))
                {
                    var color = FlashColor(frame, clock);
                    changed[0] = changed[1] = true;
                    replacement[0] = replacement[1] = color;
                    for (var at = 0x40; at < 0x100; at++)
                    {
                        changed[at] = true;
                        replacement[at] = color;
                    }
                }
            }
        }
        Check(Sha(File.ReadAllBytes(nativeContext)) == packetSha && Sha(File.ReadAllBytes(sourceProof)) == proofSha,
            "The retained fixture and source reports remain unchanged.");
        using var archiveStream = File.OpenRead(currentContent);
        return new { Passed = true, Checks = checks, Charged = charged, NativeClip = clip,
            NativeContextSha256 = packetSha, SourceProofSha256 = proofSha,
            ContentSha256 = Convert.ToHexString(SHA256.HashData(archiveStream)), InitialClock51Phases = 256,
            GeometryClock4FPhase = geometryPhase, ReferencedGeometryPhases = 8, PaletteFormulaReplayPasses = 256, SourceFrames = draws.Length, PalettePhaseFrames = phaseFrames, ActualRawPaletteBytesCompared = (long)draws.Length * 288,
            ReferencedOpaqueColorComparisons = visibleColorComparisons, AlternatePhaseHiddenBanksCompared = false,
            ActualVariableCopiesVerified = variableCopies, ActualFlashTicksVerified = flashTicks, ConstantWhiteFlashTicks = flashCounters.Count(value => value == 255),
            IndependentRomFormulas = true, NativePaletteEvaluatorCalled = false, SourceVmExecuted = false,
            BodyPaletteScope = "Unchanged4F body palettes covered by separate actual-frame binder",
            SourceFilmsAdded = 0, PublicGameplayInputs = 0, CampaignComplete = false };
    }
}