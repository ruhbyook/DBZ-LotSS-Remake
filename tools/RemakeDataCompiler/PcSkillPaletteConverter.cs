using System.Buffers.Binary;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

public static class PcSkillPaletteConverter
{
    public static void Upgrade(string reference, string previous, string inputs, string destination)
    {
        if (File.Exists(destination) || File.Exists(destination + ".partial") || File.Exists(destination + ".palettes.json"))
            throw new IOException("Choose fresh skill palette outputs.");

        static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));
        var rom = File.ReadAllBytes(reference);
        if (Hash(rom) != "F5226E5174E8EEE85FF4700A99BE8E35759F41419C97295C73DD33B3CD16010C")
            throw new InvalidDataException("The qualified reference changed.");

        var inputsBytes = File.ReadAllBytes(inputs);
        using var requestDocument = JsonDocument.Parse(inputsBytes);
        var requests = requestDocument.RootElement.GetProperty("Inputs").EnumerateArray().ToArray();
        if (requests.Length == 0)
            throw new InvalidDataException("Provide the selected native palette contexts.");

        using var parent = new PcContent(previous);
        var data = parent.Data;
        var bank = data.BattleArtwork!.Skills!;
        var retained = bank.PaletteAnimations;
        var retainedClipCount = retained?.Clips.Length ?? 0;
        var retainedImageCount = retained?.Images.Length ?? 0;
        var retainedPaletteCount = retained?.Palettes.Length ?? 0;
        var retainedHash = retained is null ? null : Hash(JsonSerializer.SerializeToUtf8Bytes(retained));
        var parentSha = FileHash(previous);
        if (requestDocument.RootElement.TryGetProperty("ParentIdentity", out var parentIdentity) && parentIdentity.GetString() != parent.Identity ||
            requestDocument.RootElement.TryGetProperty("ParentSha256", out var parentHash) && parentHash.GetString() != parentSha)
            throw new InvalidDataException("The explicitly pinned palette parent changed.");

        var oldImageCount = data.Images.Count;
        var added = new Dictionary<string, byte[]>();
        var known = data.Images.Select(image => image.Id).ToHashSet(StringComparer.Ordinal);
        var palettes = retained?.Palettes.ToList() ?? new List<byte[]>();
        var paletteLookup = new Dictionary<string, int>(StringComparer.Ordinal);
        var indexedImages = retained?.Images.ToDictionary(image => image.Image, StringComparer.Ordinal) ??
            new Dictionary<string, PcSkillPaletteImage>(StringComparer.Ordinal);
        var clips = retained?.Clips.ToList() ?? new List<PcSkillPaletteClip>();
        var comparisons = new List<object>();
        var source = new OriginalEffectData(rom);
        var graphics = new OriginalBattleGraphics(rom);
        var pinnedInputs = new List<(string Path, string Hash)>();
        for (var index = 0; index < palettes.Count; index++) paletteLookup.TryAdd(Hash(palettes[index]), index);

        static string FileHash(string path)
        {
            using var input = File.OpenRead(path);
            return Convert.ToHexString(SHA256.HashData(input));
        }

        string Texture(byte[] pixels, int width, int height, byte[]? priority, byte[] indices)
        {
            if (pixels.Length != width * height * 4 || indices.Length != width * height ||
                priority is not null && priority.Length != indices.Length)
                throw new InvalidDataException("Invalid indexed effect texture dimensions.");
            using var digest = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            digest.AppendData(pixels);
            digest.AppendData(indices);
            if (priority is not null) digest.AppendData(priority);
            var id = "battle/skill-palettes/" + Convert.ToHexString(digest.GetHashAndReset());
            if (known.Add(id))
            {
                added.Add(id, pixels);
                data.Images.Add(new(id, "images/" + id + ".rgba", width, height, 0, 0, Hash(pixels), priority));
            }
            return id;
        }

        void Pin(JsonElement request, string property, string actual, bool required)
        {
            if (!request.TryGetProperty(property, out var expected))
            {
                if (required) throw new InvalidDataException("Missing explicit selected-skill pin " + property);
                return;
            }
            if (expected.GetString() != actual) throw new InvalidDataException("Selected-skill pin changed " + property);
        }

        void CompleteProof(JsonElement proof, string nativeHash)
        {
            if (!proof.GetProperty("Passed").GetBoolean() || proof.GetProperty("OriginalCpuExecuted").GetBoolean() ||
                proof.GetProperty("NativeLibraryCalls").GetInt32() != 0 ||
                proof.GetProperty("NativeContextSha256").GetString() != nativeHash ||
                proof.GetProperty("ReferenceSha256").GetString() != Hash(rom) ||
                !proof.GetProperty("EffectEntryAfterHeader").GetBoolean() ||
                proof.GetProperty("SourceClockBoundary").GetString() != "CapturedNativeFirstEffectFrame" ||
                proof.GetProperty("HeaderClockTicksAdded").GetInt32() != 0 ||
                proof.GetProperty("DeterministicRepeats").GetInt32() < 1)
                throw new InvalidDataException("Expected an independently completed post-header selected-skill movie.");
        }

        int FindClip(int actor, int target, int action, int flags, int hits, int rank, int modifier, int style, int parity)
        {
            var selector = action == 1 ? PcSyougekihaContext.Create(hits, rank, modifier, style, parity) :
                PcOrdinaryBarrageContext.Create(hits, rank, modifier, style);
            var result = action == 1 ? PcSyougekihaContext.Result(hits, rank) : PcOrdinaryBarrageContext.Result(hits, rank);
            var scene = action == 1 ? PcSyougekihaContext.Scene : PcOrdinaryBarrageContext.Scene;
            return bank.Find(actor, action, false, false, flags, result, selector, scene, target)
                ?? throw new InvalidDataException("No retained selected-skill clip.");
        }

        void Compatible(PcSkillPaletteClip first, PcSkillPaletteClip second)
        {
            if (!first.Phases.Select(phase => phase.Phase).SequenceEqual(second.Phases.Select(phase => phase.Phase)))
                throw new InvalidDataException("A repeated clip request changed its registered clock phases.");
            foreach (var phase in first.Phases)
            {
                var candidate = second.Phases.Single(item => item.Phase == phase.Phase);
                if (!phase.Motion.SequenceEqual(candidate.Motion) || phase.Frames.Length != candidate.Frames.Length)
                    throw new InvalidDataException("A repeated clip request changed source geometry.");
                for (var frame = 0; frame < phase.Frames.Length; frame++)
                {
                    var left = phase.Frames[frame];
                    var right = candidate.Frames[frame];
                    if (left.Background.Image != right.Background.Image || (left.Background.Fill is null) != (right.Background.Fill is null) ||
                        !left.Front.SequenceEqual(right.Front) || !left.Back.SequenceEqual(right.Back) || left.Body != right.Body)
                        throw new InvalidDataException("A repeated clip request changed its resolved image/body plan.");
                    var used = new HashSet<byte>();
                    var names = left.Front.Concat(left.Back).Select(sprite => sprite.Image);
                    if (left.Background.Image is { } background) names = names.Append(background);
                    foreach (var name in names.Distinct(StringComparer.Ordinal))
                    {
                        var colors = indexedImages[name].Indices;
                        var rgba = added.TryGetValue(name, out var newPixels) ? newPixels : parent.Pixels(name);
                        for (var pixel = 0; pixel < colors.Length; pixel++)
                            if (rgba[pixel * 4 + 3] != 0) used.Add(colors[pixel]);
                    }
                    if (left.Background.Fill is not null) used.Add(0);
                    for (var entryPhase = 0; entryPhase < 256; entryPhase++)
                    {
                        var a = palettes[left.Palettes[entryPhase]];
                        var b = palettes[right.Palettes[entryPhase]];
                        foreach (var color in used)
                        {
                            var offset = color * 2;
                            if (((a[offset] | a[offset + 1] << 8) & 0x7FFF) != ((b[offset] | b[offset + 1] << 8) & 0x7FFF))
                                throw new InvalidDataException("A repeated clip request changed a referenced palette color.");
                        }
                    }
                }
            }
        }
        foreach (var request in requests)
        {
            var nativePath = request.GetProperty("NativeContext").GetString()!;
            var proofPath = request.GetProperty("SourceProof").GetString()!;
            var nativeBytes = File.ReadAllBytes(nativePath);
            var proofBytes = File.ReadAllBytes(proofPath);
            var nativeHash = Hash(nativeBytes);
            var proofHash = Hash(proofBytes);
            pinnedInputs.Add((nativePath, nativeHash));
            pinnedInputs.Add((proofPath, proofHash));
            using var nativeDocument = JsonDocument.Parse(nativeBytes);
            using var proofDocument = JsonDocument.Parse(proofBytes);
            var native = nativeDocument.RootElement;
            var proof = proofDocument.RootElement;
            CompleteProof(proof, nativeHash);
            var context = proof.GetProperty("NormalizedContext");
            var actor = proof.GetProperty("Actor").GetInt32();
            var target = proof.GetProperty("Target").GetInt32();
            var action = proof.GetProperty("Action").GetInt32();
            var flags = proof.GetProperty("Flags").GetInt32();
            if (action is not (1 or 3 or 7)) throw new InvalidDataException("Unqualified selected action.");
            Pin(request, "NativeContextSha256", nativeHash, action != 3);
            Pin(request, "SourceProofSha256", proofHash, action != 3);
            var identity = native.GetProperty("ContentIdentity").GetString()!;
            Pin(request, "NativeContentIdentity", identity, action != 3);
            if (identity != parent.Identity && !data.PreviousContentIdentities.Contains(identity))
                throw new InvalidDataException("The native fixture is outside the declared parent ancestry.");
            var checkpoint = native.GetProperty("NativeCheckpoint").GetString()!;
            if (FileHash(checkpoint) != native.GetProperty("NativeCheckpointSha256").GetString() ||
                proof.GetProperty("NativeCheckpointSha256").GetString() != native.GetProperty("NativeCheckpointSha256").GetString())
                throw new InvalidDataException("The immutable public source checkpoint changed.");
            pinnedInputs.Add((checkpoint, FileHash(checkpoint)));
            if (action == 3)
            {
                if (!proof.GetProperty("SelectedBarrage").GetBoolean())
                    throw new InvalidDataException("The existing SS source marker is required.");
            }
            else if (context.GetProperty("SourceRecipe").GetString() != "ordinary-selected-phase2-after-header-1")
                throw new InvalidDataException("The new selected source recipe is required.");

            byte[]? oddBytes = null;
            string? oddHash = null;
            if (request.TryGetProperty("OddSourceProof", out var oddPathValue))
            {
                var oddPath = oddPathValue.GetString()!;
                oddBytes = File.ReadAllBytes(oddPath);
                oddHash = Hash(oddBytes);
                Pin(request, "OddSourceProofSha256", oddHash, true);
                pinnedInputs.Add((oddPath, oddHash));
            }
            using var oddDocument = oddBytes is null ? null : JsonDocument.Parse(oddBytes);
            if (oddDocument is not null)
            {
                var odd = oddDocument.RootElement;
                CompleteProof(odd, nativeHash);
                if (action != 1 || odd.GetProperty("Actor").GetInt32() != actor || odd.GetProperty("Target").GetInt32() != target ||
                    odd.GetProperty("NormalizedContext").GetProperty("SourceRecipe").GetString() != "ordinary-selected-phase2-after-header-1" ||
                    odd.GetProperty("EvenBasisProof").GetProperty("Sha256").GetString() != proofHash)
                    throw new InvalidDataException("The independent odd cue witness does not belong to this source basis.");
            }
            var capturedClock = context.GetProperty("SourceClock4F").GetInt32();
            var actualPhase = capturedClock & 7;
            foreach (var row in proof.GetProperty("Cases").EnumerateArray())
            {
                var hits = row.GetProperty("Hits").GetInt32();
                var rank = row.GetProperty("Rank").GetInt32();
                var modifier = row.GetProperty("Modifier").GetInt32();
                var style = data.BattleArtwork.Motion!.Visuals!.PaletteStyles[actor];
                var actualClip = FindClip(actor, target, action, flags, hits, rank, modifier, style, actualPhase & 1);
                int[] targets = action == 1 ? Enumerable.Range(0, 2).Select(parity =>
                    FindClip(actor, target, action, flags, hits, rank, modifier, style, parity)).Distinct().ToArray() : [actualClip];
                var expectedHashes = row.GetProperty("FrameHashes").Deserialize<string[]>()!;
                var expectedMotion = row.GetProperty("MotionFields").Deserialize<PcMotionFrame[]>()!;
                var expectedCues = row.GetProperty("Sounds").Deserialize<PcMotionCue[]>()!;
                if (!expectedCues.SequenceEqual(bank.Clips[actualClip].Motion.Cues))
                    throw new InvalidDataException("The independent actual cue clock differs from its retained clip.");
                foreach (var clip in targets)
                {
                    var required = PcSkillPaletteData.RequiredPhases(bank, clip);
                    if (required.Length == 0) throw new InvalidDataException("The selected clip has no registered source phases.");
                    JsonElement? oddRow = null;
                    if (!bank.Clips[clip].Motion.Cues.SequenceEqual(expectedCues))
                    {
                        if (oddDocument is null) throw new InvalidDataException("Provide the independent odd source cue proof for this clip.");
                        oddRow = oddDocument.RootElement.GetProperty("Cases").EnumerateArray().Single(candidate =>
                            candidate.GetProperty("Hits").GetInt32() > 0 && Math.Min(3, candidate.GetProperty("Rank").GetInt32()) == Math.Min(3, rank));
                        var cueWitness = oddRow.Value.GetProperty("Sounds").Deserialize<PcMotionCue[]>()!;
                        if (!bank.Clips[clip].Motion.Cues.SequenceEqual(cueWitness) ||
                            oddRow.Value.GetProperty("Frames").GetInt32() != expectedHashes.Length ||
                            (oddRow.Value.GetProperty("SourceClock4F").GetInt32() & 1) != 1 ||
                            oddRow.Value.GetProperty("SourceClock51").GetInt32() != context.GetProperty("SourceClock51").GetInt32())
                            throw new InvalidDataException("The independently observed odd cue clock or source counters changed.");
                    }
                    var phases = new List<PcSkillPalettePhase>();
                    var phaseEvidence = new List<object>();
                    foreach (var phase in required)
                    {
                        var phaseClock = (capturedClock & ~7) | phase;
                        var fields = context.EnumerateObject().ToDictionary(property => property.Name, property => property.Value);
                        fields["SourceClock4F"] = JsonSerializer.SerializeToElement(phaseClock);
                        fields["FrameCounter"] = JsonSerializer.SerializeToElement(phaseClock);
                        var phaseContext = JsonSerializer.SerializeToElement(fields);
                        var built = PcOrdinaryBarrageBackgroundReference.Build(source, graphics, phaseContext,
                            action, hits, rank, modifier, Texture, bank.Clips[clip]);
                        var anchored = phase == actualPhase && clip == actualClip;
                        if (anchored && (!expectedHashes.SequenceEqual(built.SourceFrameHashes) || !expectedMotion.SequenceEqual(built.Motion.Frames)) ||
                            !bank.Clips[clip].Motion.Cues.SequenceEqual(built.Motion.Cues) || built.Frames.Length != expectedHashes.Length)
                            throw new InvalidDataException("The indexed producer differs from the independent anchor or registered finite cue clock.");
                        var mapping = new int[built.Palettes.Length];
                        for (var index = 0; index < built.Palettes.Length; index++)
                        {
                            var bytes = built.Palettes[index];
                            var key = Hash(bytes);
                            if (!paletteLookup.TryGetValue(key, out var global))
                            {
                                global = palettes.Count;
                                palettes.Add(bytes);
                                paletteLookup.Add(key, global);
                            }
                            else if (!palettes[global].SequenceEqual(bytes)) throw new InvalidDataException("Palette hash collision.");
                            mapping[index] = global;
                        }
                        var frames = built.Frames.Select(frame => frame with { Palettes = frame.Palettes.Select(index => mapping[index]).ToArray() }).ToArray();
                        phases.Add(new(phase, built.Motion.Frames, frames));
                        foreach (var image in built.Images)
                        {
                            if (indexedImages.TryGetValue(image.Image, out var existing) && !existing.Indices.SequenceEqual(image.Indices))
                                throw new InvalidDataException("An indexed image changed its source color indices.");
                            indexedImages[image.Image] = image;
                        }
                        phaseEvidence.Add(new { Phase = phase, SourceClock4F = phaseClock, ActualSourceAnchor = anchored,
                            ClockOnlyProjection = !anchored, MotionFields = built.Motion.Frames, built.SourceFrameHashes, built.Evidence });
                        Console.WriteLine($"Indexed selected action{action} {actor}->{target}, clip{clip},004Fphase{phase}, {frames.Length} frames.");
                    }
                    var candidateClip = new PcSkillPaletteClip(clip, (phases.SingleOrDefault(phase => phase.Phase == actualPhase) ?? phases[0]).Frames)
                    { Phases = phases.ToArray() };
                    var existingClip = clips.SingleOrDefault(existing => existing.Clip == clip);
                    if (existingClip is null) clips.Add(candidateClip); else Compatible(existingClip, candidateClip);
                    comparisons.Add(new { NativeContext = nativePath, NativeContextSha256 = nativeHash, NativeContentIdentity = identity,
                        SourceProof = proofPath, SourceProofSha256 = proofHash, OddSourceProofSha256 = oddHash,
                        Actor = actor, Target = target, Action = action, Hits = hits, Rank = rank, Modifier = modifier, NativeClip = clip,
                        ActualSourceClip = actualClip, Frames = expectedHashes.Length, ActualSourcePhase = actualPhase,
                        RequiredSourcePhases = required, ReusedIndexedClip = existingClip is not null, SourceEqual = true,
                        OddCueIndependentlyObserved = oddRow is not null, Phases = phaseEvidence });
                }
            }
        }
        bank.PaletteAnimations = new()
        {
            Clips = clips.ToArray(), Images = indexedImages.Values.ToArray(), Palettes = palettes.ToArray()
        };
        var retainedPrefix = new PcSkillPaletteData
        {
            Clips = bank.PaletteAnimations.Clips.Take(retainedClipCount).ToArray(),
            Images = bank.PaletteAnimations.Images.Take(retainedImageCount).ToArray(),
            Palettes = bank.PaletteAnimations.Palettes.Take(retainedPaletteCount).ToArray()
        };
        if (retainedHash is not null && Hash(JsonSerializer.SerializeToUtf8Bytes(retainedPrefix)) != retainedHash)
            throw new InvalidDataException("Existing SS indexed palette data changed.");
        if (Hash(File.ReadAllBytes(inputs)) != Hash(inputsBytes) || pinnedInputs.Any(pin => FileHash(pin.Path) != pin.Hash))
            throw new InvalidDataException("A pinned input changed during palette conversion.");
        data.PreviousContentIdentities = data.PreviousContentIdentities.Append(parent.Identity).Distinct().ToArray();
        using var previousZip = ZipFile.OpenRead(previous);
        byte[] animation;
        using (var input = previousZip.GetEntry(PcSkillBankCodec.Entry)!.Open())
        using (var memory = new MemoryStream())
        {
            input.CopyTo(memory);
            animation = memory.ToArray();
        }
        BinaryPrimitives.WriteInt32LittleEndian(animation.AsSpan(14, 4), data.Images.Count);
        bank.BinaryBank = bank.BinaryBank! with { Sha256 = Hash(animation) };
        var masks = PcImageMaskCodec.Write(data.Images);
        data.ImageMasks = new(PcImageMaskCodec.Entry, Hash(masks), data.Images.Count);
        byte[]? packedPalettes = null;
        PcSkillPaletteBankAsset? packedPaletteAsset = null;
        if (bank.PaletteBank is not null)
        {
            var paletteData = bank.PaletteAnimations ?? throw new InvalidDataException("Missing updated indexed palette data.");
            packedPalettes = PcSkillPaletteBankCodec.Write(paletteData, data.Images);
            packedPaletteAsset = new(PcSkillPaletteBankCodec.Entry, Hash(packedPalettes), data.Images.Count,
                paletteData.Images.Length, paletteData.Clips.Length, paletteData.Palettes.Length);
        }
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        using (var output = ZipFile.Open(destination + ".partial", ZipArchiveMode.Create))
        {
            foreach (var entry in previousZip.Entries)
            {
                if (entry.FullName == "game.json" || entry.FullName == PcSkillBankCodec.Entry ||
                    entry.FullName == PcImageMaskCodec.Entry ||
                    packedPalettes is not null && entry.FullName == PcSkillPaletteBankCodec.Entry) continue;
                using var input = entry.Open();
                using var copy = output.CreateEntry(entry.FullName, CompressionLevel.Fastest).Open();
                input.CopyTo(copy);
            }
            foreach (var (id, pixels) in added)
            {
                using var image = output.CreateEntry("images/" + id + ".rgba", CompressionLevel.Fastest).Open();
                image.Write(pixels);
            }
            using (var entry = output.CreateEntry(PcSkillBankCodec.Entry, CompressionLevel.Fastest).Open()) entry.Write(animation);
            using (var entry = output.CreateEntry(PcImageMaskCodec.Entry, CompressionLevel.Fastest).Open()) entry.Write(masks);
            if (packedPalettes is not null)
            {
                using var entry = output.CreateEntry(PcSkillPaletteBankCodec.Entry, CompressionLevel.Fastest).Open();
                entry.Write(packedPalettes);
            }
            var retainedClips = bank.Clips;
            var retainedImages = data.Images;
            var retainedPalettes = bank.PaletteAnimations;
            var retainedPaletteAsset = bank.PaletteBank;
            bank.Clips = [];
            data.Images = retainedImages.Select(image => image with { Priority = null, Columns = null }).ToList();
            try
            {
                if (packedPalettes is not null)
                {
                    bank.PaletteAnimations = null;
                    bank.PaletteBank = packedPaletteAsset;
                }
                using var entry = output.CreateEntry("game.json", CompressionLevel.Fastest).Open();
                JsonSerializer.Serialize(entry, data);
            }
            finally
            {
                bank.Clips = retainedClips;
                data.Images = retainedImages;
                bank.PaletteAnimations = retainedPalettes;
                bank.PaletteBank = retainedPaletteAsset;
            }
        }
        File.Move(destination + ".partial", destination);
        File.WriteAllText(destination + ".palettes.json", JsonSerializer.Serialize(new
        {
            Passed = true, ParentIdentity = parent.Identity, ParentSha256 = parentSha,
            ContentSha256 = FileHash(destination), InputsSha256 = Hash(inputsBytes),
            OldImages = oldImageCount, NewImages = added.Count, NativeClips = clips.Count,
            OldIndexedClips = retainedClipCount, AddedIndexedClips = clips.Count - retainedClipCount,
            OldIndexedImages = retainedImageCount, OldPaletteStates = retainedPaletteCount,
            ExistingIndexedDataPreserved = true, ExistingIndexedDataSha256 = retainedHash, SparseCueParityPhases = true,
            EntryClock51Phases = 256, ElapsedClock4FPhases = 8, PaletteStates = palettes.Count, Comparisons = comparisons,
            OldAnimationPayloadPreserved = true, OldOwnerTracksPreserved = true,
            OriginalCpuExecuted = false, NewAudio = 0, RuntimeAcceptancePending = true, CampaignComplete = false
        }, new JsonSerializerOptions { WriteIndented = true }));
    }
}
