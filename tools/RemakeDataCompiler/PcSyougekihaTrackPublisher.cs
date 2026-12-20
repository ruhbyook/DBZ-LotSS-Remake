using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

// Metadata-only publication after both independently compared component classes
// pass native full-frame/body binding. No source rendering occurs here.
public static class PcSyougekihaTrackPublisher
{
    // Classes contains Palette0 and Palette1. Each entry pins SourceProof,
    // Components, ComponentContent, NativeProof and SourceParityProof with
    // {Path,Sha256}. Parity variants share their complete picture arrays.
    public static void Upgrade(string previous, string inputManifest, string destination)
    {
        var reportPath = destination + ".syougekiha-tracks.json";
        if (File.Exists(destination) || File.Exists(destination + ".partial") || File.Exists(reportPath))
            throw new IOException("Choose fresh Syougekiha track outputs.");
        var manifestBytes = File.ReadAllBytes(inputManifest);
        using var manifestDocument = JsonDocument.Parse(manifestBytes);
        var manifest = manifestDocument.RootElement;
        var classes = manifest.GetProperty("Classes").EnumerateArray().ToArray();
        if (manifest.GetProperty("Format").GetString() != "lotss-syougekiha-track-inputs-1" ||
            classes.Length != 2 || !classes.Select(row => row.GetProperty("Palette").GetInt32()).Order().SequenceEqual(new[] { 0, 1 }))
            throw new InvalidDataException("Provide the two explicitly pinned Syougekiha source classes.");

        using var parent = new PcContent(previous);
        var data = parent.Data;
        var bank = data.BattleArtwork?.Skills ?? throw new InvalidDataException("Missing parent skill bank.");
        var originalTracks = bank.Tracks.ToArray();
        if (originalTracks.Any(track => track.Scene == PcSyougekihaContext.Scene))
            throw new InvalidDataException("The parent already contains Syougekiha selectors.");
        var parentHash = HashFile(previous);
        var parentAnimation = ReadAnimation(previous);
        var published = new List<object>();
        var inputs = new List<object>();
        var tracks = originalTracks.ToList();
        var clips = bank.Clips.ToList();
        var variants = new Dictionary<int, int>();
        var cues = new HashSet<string>(StringComparer.Ordinal);

        foreach (var request in classes.OrderBy(row => row.GetProperty("Palette").GetInt32()))
        {
            var palette = request.GetProperty("Palette").GetInt32();
            using var sourceDocument = OpenPin(request.GetProperty("SourceProof"), out var sourceHash);
            using var componentDocument = OpenPin(request.GetProperty("Components"), out var componentHash);
            using var nativeDocument = OpenPin(request.GetProperty("NativeProof"), out var nativeHash);
            using var parityDocument = OpenPin(request.GetProperty("SourceParityProof"), out var parityHash);
            var source = sourceDocument.RootElement;
            var component = componentDocument.RootElement;
            var native = nativeDocument.RootElement;
            var parityProof = parityDocument.RootElement;
            var contentPin = request.GetProperty("ComponentContent");
            var componentPath = contentPin.GetProperty("Path").GetString()!;
            var componentContentHash = HashFile(componentPath);
            if (!SameHash(componentContentHash, contentPin.GetProperty("Sha256").GetString()))
                throw new InvalidDataException("The pinned component package changed.");
            using var earlier = componentContentHash == parentHash ? null : new PcContent(componentPath);
            var componentData = earlier?.Data ?? data;
            var componentIdentity = earlier?.Identity ?? parent.Identity;
            var earlierBank = componentData.BattleArtwork?.Skills ?? throw new InvalidDataException("Missing earlier component skill bank.");
            if (componentIdentity != parent.Identity && !data.PreviousContentIdentities.Contains(componentIdentity))
                throw new InvalidDataException("The combined parent lost its earlier qualified component identity.");
            var earlierAnimation = componentContentHash == parentHash ? parentAnimation : ReadAnimation(componentPath);
            if (earlierAnimation.Length < 18 || parentAnimation.Length < earlierAnimation.Length ||
                !earlierAnimation.AsSpan(18).SequenceEqual(parentAnimation.AsSpan(18, earlierAnimation.Length - 18)) ||
                componentData.Images.Count > data.Images.Count ||
                !componentData.Images.Select((image, index) => SameImage(image, data.Images[index])).All(equal => equal))
                throw new InvalidDataException("Earlier native clips or image descriptors are not an exact retained parent prefix.");

            ValidateSource(source, data, palette);
            var oddCues = ValidateParity(source, sourceHash, parityProof);
            ValidateComponentAndNative(source, sourceHash, component, componentHash, componentContentHash, native, componentIdentity);
            var sourceRows = source.GetProperty("Cases").EnumerateArray().ToArray();
            var bindings = component.GetProperty("Contexts").EnumerateArray().ToArray();
            var nativeRows = native.GetProperty("ResolvedComponentCases").EnumerateArray().ToArray();
            if (bindings.Length != sourceRows.Length || nativeRows.Length != bindings.Length)
                throw new InvalidDataException("Every independently rendered source case requires its component and native proof.");

            var bound = new Dictionary<(int Hits, int Rank, int Modifier), int>();
            foreach (var binding in bindings)
            {
                var key = Profile(binding);
                var row = sourceRows.Single(row => Profile(row) == key);
                var accepted = nativeRows.Single(row => Profile(row) == key);
                var clipIndex = binding.GetProperty("NativeClip").GetInt32();
                if (!binding.GetProperty("SourceEqual").GetBoolean() || binding.GetProperty("SourceProofSha256").GetString() != sourceHash ||
                    binding.GetProperty("NativeContextSha256").GetString() != source.GetProperty("NativeContextSha256").GetString() ||
                    binding.GetProperty("Actor").GetInt32() != source.GetProperty("Actor").GetInt32() ||
                    binding.GetProperty("Target").GetInt32() != source.GetProperty("Target").GetInt32() ||
                    accepted.GetProperty("NativeClip").GetInt32() != clipIndex || accepted.GetProperty("Frames").GetInt32() != row.GetProperty("Frames").GetInt32() ||
                    (uint)clipIndex >= bank.Clips.Length || (uint)clipIndex >= earlierBank.Clips.Length)
                    throw new InvalidDataException("A source profile lost its exact accepted native clip.");
                var clip = bank.Clips[clipIndex];
                if (JsonSerializer.Serialize(clip) != JsonSerializer.Serialize(earlierBank.Clips[clipIndex]) ||
                    !binding.GetProperty("FrameHashes").Deserialize<string[]>()!.SequenceEqual(row.GetProperty("FrameHashes").Deserialize<string[]>()!) ||
                    !clip.Motion.Frames.SequenceEqual(row.GetProperty("MotionFields").Deserialize<PcMotionFrame[]>()!) ||
                    !clip.Motion.Cues.SequenceEqual(row.GetProperty("Sounds").Deserialize<PcMotionCue[]>()!) ||
                    clip.Motion.Frames.Length != row.GetProperty("Frames").GetInt32())
                    throw new InvalidDataException("Accepted component motion, cue, raster or parent clip changed.");
                PcMotionAudioReleaseData.ValidateReleaseBound(clip.Motion);
                if (!bound.TryAdd(key, clipIndex)) throw new InvalidDataException("Duplicate accepted raw source profile.");
            }

            foreach (var alias in source.GetProperty("AliasComparisons").EnumerateArray())
                if (bound[Profile(alias.GetProperty("Source"))] != bound[Profile(alias.GetProperty("Alias"))])
                    throw new InvalidDataException("Source-equal aliases require the same complete resolved component clip.");

            for (var hits = 0; hits <= 4; hits++)
            for (var rank = 0; rank <= 4; rank++)
            for (var entryParity = 0; entryParity <= 1; entryParity++)
            {
                var basis = hits == 0 ? (Hits: 0, Rank: 0, Modifier: 1) : (Hits: 1, Rank: Math.Min(3, rank), Modifier: 0);
                if (!bound.TryGetValue(basis, out var clip)) throw new InvalidDataException("Missing canonical Syougekiha source basis.");
                var modifier = hits == 0 ? 1 : 0;
                if (entryParity == 1 && hits != 0 && rank is 1 or 3 or 4)
                {
                    if (!variants.TryGetValue(clip, out var variant))
                    {
                        var even = clips[clip];
                        var motion = new PcMotionClip { Frames = even.Motion.Frames, Cues = oddCues[Math.Min(3, rank)] };
                        // The source-qualified cue variant is exported before its
                        // finite PCM measurement. Runtime/audio validation follows
                        // after the two new phrase profiles are registered.
                        variant = clips.Count;
                        clips.Add(new() { Motion = motion, Effects = even.Effects, Visuals = even.Visuals });
                        variants.Add(clip, variant);
                    }
                    clip = variant;
                }
                var context = PcSyougekihaContext.Create(hits, rank, modifier, palette, entryParity);
                var result = PcSyougekihaContext.Result(hits, rank);
                if (!PcSyougekihaContext.Valid(PcSyougekihaContext.DefaultClass, null, false, false, 1, 1, result, context))
                    throw new InvalidDataException("Invalid canonical Syougekiha selector.");
                tracks.Add(new(PcSyougekihaContext.DefaultClass, 1, false, false, 1, result, clip)
                    { Scene = PcSyougekihaContext.Scene, Context = context });
                var cue = PcBattleAudioPlayback.Key(clips[clip].Motion);
                cues.Add(cue);
                published.Add(new { Palette = palette, EntryParity = entryParity, RawHits = hits, RawRank = rank, Modifier = modifier,
                    Context = context, Result = result, Clip = clip, FiniteCue = cue });
            }
            inputs.Add(new { Palette = palette, SourceProofSha256 = sourceHash, ComponentReportSha256 = componentHash,
                ComponentContentSha256 = componentContentHash, NativeProofSha256 = nativeHash, SourceParityProofSha256 = parityHash,
                OriginalSourceActor = source.GetProperty("Actor").GetInt32(), OriginalSourceTarget = source.GetProperty("Target").GetInt32(),
                EarlierComponentIdentityRetained = true, AnimationPayloadPrefixUnchanged = true, ImageDescriptorPrefixUnchanged = true });
        }

        bank.Tracks = tracks.ToArray();
        bank.Clips = clips.ToArray();
        // Every selector and source component was checked above. Opening this
        // output through runtime validation follows finite odd-PCM measurement.
        if (bank.Tracks.Length != originalTracks.Length + 100 || !originalTracks.SequenceEqual(bank.Tracks.Take(originalTracks.Length)))
            throw new InvalidDataException("Existing selectors changed during Syougekiha publication.");
        var nativeBytes = PcSkillBankCodec.Write(bank.Clips, data.Images);
        if (!parentAnimation.AsSpan(18).SequenceEqual(nativeBytes.AsSpan(18, parentAnimation.Length - 18)))
            throw new InvalidDataException("Existing animation payload changed during cue-only variant publication.");
        bank.BinaryBank = new(PcSkillBankCodec.Entry, Hash(nativeBytes), bank.Clips.Length,
            bank.Clips.Select(clip => new PcSkillAudioClock(clip.Motion.Frames.Length, clip.Motion.Cues)).ToArray());
        data.PreviousContentIdentities = data.PreviousContentIdentities.Append(parent.Identity).Distinct().ToArray();
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        var copied = 0;
        using (var input = ZipFile.OpenRead(previous))
        using (var output = ZipFile.Open(destination + ".partial", ZipArchiveMode.Create))
        {
            foreach (var entry in input.Entries)
            {
                if (entry.FullName == "game.json" || entry.FullName == PcSkillBankCodec.Entry) continue;
                using var from = entry.Open();
                using var to = output.CreateEntry(entry.FullName, CompressionLevel.Fastest).Open();
                from.CopyTo(to);
                copied++;
            }
            using (var entry = output.CreateEntry(PcSkillBankCodec.Entry, CompressionLevel.Fastest).Open()) entry.Write(nativeBytes);
            var fullClips = bank.Clips;
            var images = data.Images;
            bank.Clips = [];
            data.Images = images.Select(image => image with { Priority = null, Columns = null }).ToList();
            try
            {
                using var entry = output.CreateEntry("game.json", CompressionLevel.Fastest).Open();
                JsonSerializer.Serialize(entry, data);
            }
            finally { bank.Clips = fullClips; data.Images = images; }
        }
        File.Move(destination + ".partial", destination);
        File.WriteAllText(reportPath, JsonSerializer.Serialize(new
        {
            Format = "lotss-syougekiha-tracks-1", Passed = true, ParentSha256 = parentHash, ContentSha256 = HashFile(destination),
            InputManifestSha256 = Hash(manifestBytes), Inputs = inputs, CanonicalProfiles = published,
            OldTracks = originalTracks.Length, NewTracks = 100, NewClips = variants.Count, NewImages = 0, FramesRerendered = 0,
            CueOnlyVariantClips = variants.Select(pair => new { BaseClip = pair.Key, OddClip = pair.Value }).ToArray(),
            PictureArraysReusedExactly = true, ExistingTracksUnchanged = true, Existing17PriorityPreserved = true,
            AllImageEntriesUnchanged = true, OldAnimationPayloadPreserved = true,
            PreservedEntries = copied, FiniteCueKeys = cues.Order().ToArray(), BodyPairKeysAdded = 0, VenueKeysAdded = 0,
            RuntimeOwnerConnected = true, PublicNativeAcceptancePending = true, FiniteOddAudioAcceptancePending = true,
            RuntimeOutputOpened = false, OriginalCpuExecuted = false, CampaignComplete = false
        }, new JsonSerializerOptions { WriteIndented = true }));
    }

    private static Dictionary<int, PcMotionCue[]> ValidateParity(JsonElement basis, string basisHash, JsonElement parity)
    {
        if (parity.GetProperty("Format").GetString() != "lotss-selected-syougekiha-parity-source-1" ||
            !parity.GetProperty("Passed").GetBoolean() || parity.GetProperty("SourceCases").GetInt32() != 2 ||
            parity.GetProperty("Cases").GetArrayLength() != 2 || parity.GetProperty("NewSourceCases").GetInt32() != 2 ||
            parity.GetProperty("DeterministicRepeats").GetInt32() != 2 || parity.GetProperty("OriginalCpuExecuted").GetBoolean() ||
            parity.GetProperty("NativeLibraryCalls").GetInt32() != 0 ||
            parity.GetProperty("Actor").GetInt32() != basis.GetProperty("Actor").GetInt32() ||
            parity.GetProperty("NativeContextSha256").GetString() != basis.GetProperty("NativeContextSha256").GetString() ||
            parity.GetProperty("NativeCheckpointSha256").GetString() != basis.GetProperty("NativeCheckpointSha256").GetString())
            throw new InvalidDataException("Expected both opposite-parity source witnesses for this exact native class.");
        foreach (var field in new[] { "ReferenceSha256", "ReferenceAssemblySha256", "ReferenceCoreSha256", "CommonSnapshotSha256", "NormalizedContext" })
            if (!Equal(parity.GetProperty(field), basis.GetProperty(field)))
                throw new InvalidDataException("The parity source changed its original reference or native setup.");
        foreach (var field in new[] { "Actor", "Action", "Target", "Map", "Flags", "Air", "Encounter", "SourceClock51", "RawFlow14C7", "RawDamage", "Latch", "Staged", "ActualLocalResult" })
            if (!Equal(parity.GetProperty(field), basis.GetProperty(field)))
                throw new InvalidDataException("The parity source changed its held actual-cast fields.");
        // A retained strict negative may be qualified without rendering again.
        // Its original cases must remain exact, and the shared verifier below
        // reconstructs both original geometry digests before normalization.
        if (parity.TryGetProperty("RetainedProjectionProof", out var retainedPin))
        {
            using var retainedDocument = OpenPin(retainedPin, out _);
            var retained = retainedDocument.RootElement;
            if (!retainedPin.GetProperty("MetadataOnlyQualification").GetBoolean() ||
                retainedPin.GetProperty("SourceCasesRenderedAgain").GetInt32() != 0 ||
                !retainedPin.GetProperty("RawSourceCaseArraysPreserved").GetBoolean() ||
                retained.GetProperty("Format").GetString() != parity.GetProperty("Format").GetString() ||
                retained.GetProperty("Passed").GetBoolean() ||
                !Equal(retained.GetProperty("Cases"), parity.GetProperty("Cases")))
                throw new InvalidDataException("The retained parity qualification changed its original source cases.");
        }
        var basisPin = parity.GetProperty("EvenBasisProof");
        if (basisPin.GetProperty("Sha256").GetString() != basisHash || HashFile(basisPin.GetProperty("Path").GetString()!) != basisHash)
            throw new InvalidDataException("The parity witnesses lost their pinned even-clock basis.");
        var primary = parity.GetProperty("MarkerPrimaryProof");
        const string primarySha = "3C542F73F817DBF16FF978DA17DA70FF11BCBD2B84DA621399D479FDE496E068";
        if (primary.GetProperty("Sha256").GetString() != primarySha || HashFile(primary.GetProperty("Path").GetString()!) != primarySha ||
            primary.GetProperty("SourceAddress").GetInt32() != 0x8595F6 || primary.GetProperty("MarkerCaller").GetInt32() != 0x85DF60)
            throw new InvalidDataException("The original marker parity instruction proof changed.");

        var context = basis.GetProperty("NormalizedContext");
        var originalClock = context.GetProperty("SourceClock4F").GetInt32();
        var projectedClock = (originalClock + 1) & 65535;
        var heldClock = context.GetProperty("SourceClock51").GetInt32();
        var projection = parity.GetProperty("TimingProjection");
        if ((originalClock & 1) != 0 || parity.GetProperty("SourceClock4F").GetInt32() != originalClock ||
            projection.GetProperty("OriginalClock4F").GetInt32() != originalClock || projection.GetProperty("ProjectionClock4F").GetInt32() != projectedClock ||
            projection.GetProperty("HeldClock51").GetInt32() != heldClock || projection.GetProperty("NativePacketModified").GetBoolean() ||
            projection.GetProperty("ExtraNativeClockTicks").GetInt32() != 0 || projection.GetProperty("NewNativeCasts").GetInt32() != 0 ||
            projection.GetProperty("HeldRawDamage").GetInt32() != context.GetProperty("RawDamage").GetInt32() ||
            projection.GetProperty("HeldLatch").GetInt32() != context.GetProperty("Latch").GetInt32() ||
            projection.GetProperty("HeldStaged").GetInt32() != context.GetProperty("Staged").GetInt32())
            throw new InvalidDataException("Only the offline source entry parity may change.");
        var projectedContext = JsonNode.Parse(context.GetRawText())!.AsObject();
        projectedContext["SourceClock4F"] = projectedClock;
        if (!Equal(JsonSerializer.SerializeToElement(projectedContext), projection.GetProperty("NormalizedContext")))
            throw new InvalidDataException("The source parity projection changed another working field.");

        var rows = basis.GetProperty("Cases").EnumerateArray().ToArray();
        var fixedProfiles = parity.GetProperty("FixedCueProfiles").EnumerateArray().Select(Profile).Order().ToArray();
        if (!parity.GetProperty("FixedCueProfilesExecuteNoMarker22").GetBoolean() ||
            !fixedProfiles.SequenceEqual(new[] { (0, 0, 1), (1, 0, 0), (1, 2, 0) }))
            throw new InvalidDataException("Missing unchanged-cue source profiles.");
        foreach (var profile in fixedProfiles)
            if (rows.Single(row => Profile(row) == profile).GetProperty("SourceCommandSites").EnumerateArray()
                .Any(command => command.GetProperty("Command").GetInt32() == 0x22))
                throw new InvalidDataException("A supposedly fixed cue profile executes the parity marker.");

        var comparisons = parity.GetProperty("Comparisons").EnumerateArray().ToArray();
        if (comparisons.Length != 2) throw new InvalidDataException("Both marker-bearing raw ranks need parity witnesses.");
        string[] exactFields = ["Actor", "Action", "Target", "Map", "Flags", "Air", "Encounter", "PlayerIndex", "EnemyIndex", "BackgroundIndex",
            "RawHits", "Hits", "Rank", "Modifier", "RawDamage", "Latch", "Staged", "Flow14C7", "SourceClock51",
            "Frames", "FrameHashes", "MotionFields", "PlaneChanges", "PaletteEvents", "VramTransfers",
            "SourceCommandSites", "ExecutedHitCountConsumerOpcodes", "MaximumSprites", "CompleteOam", "OpaqueSourceArena",
            "BodyOnlyTransparentRasters", "GroupedCast", "DamageRulesExecuted", "InputGates"];
        var result = new Dictionary<int, PcMotionCue[]>();
        foreach (var rank in new[] { 1, 3 })
        {
            var even = rows.Single(row => Profile(row) == (1, rank, 0));
            var odd = parity.GetProperty("Cases").EnumerateArray().Single(row => Profile(row) == (1, rank, 0));
            var comparison = comparisons.Single(row => Profile(row) == (1, rank, 0));
            var fields = even.TryGetProperty("PaletteCopies", out _) ? exactFields.Append("PaletteCopies").ToArray() : exactFields;
            var paletteQualification = PcSyougekihaParityPalette.Validate(even, odd);
            if (!Equal(paletteQualification, comparison.GetProperty("ClockMirrorPaletteQualification")))
                throw new InvalidDataException("The parity palette qualification differs from its exact raw source reconstruction.");
            if (!comparison.GetProperty("Passed").GetBoolean() || comparison.GetProperty("DifferentFields").GetArrayLength() != 0 ||
                !comparison.GetProperty("ExactFields").Deserialize<string[]>()!.SequenceEqual(fields) ||
                !comparison.GetProperty("NonClockDrawComponentsEqual").GetBoolean() || !comparison.GetProperty("NonClockSetupEqual").GetBoolean() ||
                !comparison.GetProperty("SourcePixelsGeometryMotionPalettesBodiesEqual").GetBoolean() ||
                !comparison.GetProperty("OrderedCuesOnly29To28AtFrame235").GetBoolean() ||
                comparison.GetProperty("MarkerOpcode").GetInt32() != 0x22 || comparison.GetProperty("MarkerFrame").GetInt32() != 235 ||
                comparison.GetProperty("SourceMarkerCommandCount").GetInt32() != 1 ||
                comparison.GetProperty("SelectedCasterPose").GetInt32() is 6 or 7 or 15 or 12 or 13 or 16 ||
                comparison.GetProperty("OriginalClock4F").GetInt32() != originalClock || comparison.GetProperty("ProjectionClock4F").GetInt32() != projectedClock ||
                comparison.GetProperty("HeldClock51").GetInt32() != heldClock ||
                comparison.GetProperty("HeldRawDamage").GetInt32() != context.GetProperty("RawDamage").GetInt32() ||
                comparison.GetProperty("HeldLatch").GetInt32() != context.GetProperty("Latch").GetInt32() ||
                comparison.GetProperty("HeldStaged").GetInt32() != context.GetProperty("Staged").GetInt32() ||
                odd.GetProperty("SourceClock4F").GetInt32() != projectedClock ||
                fields.Any(field => !Equal(even.GetProperty(field), odd.GetProperty(field))) ||
                !Equal(PcSyougekihaParityPalette.NormalizeDraws(even), PcSyougekihaParityPalette.NormalizeDraws(odd)) || !Equal(WithoutSetupClock(even), WithoutSetupClock(odd)))
                throw new InvalidDataException("Opposite entry parity changed more than the source-owned marker cue.");
            var markers = even.GetProperty("SourceCommandSites").EnumerateArray()
                .Where(command => command.GetProperty("Command").GetInt32() == 0x22).ToArray();
            var evenCues = even.GetProperty("Sounds").Deserialize<PcMotionCue[]>()!;
            var oddCues = odd.GetProperty("Sounds").Deserialize<PcMotionCue[]>()!;
            var expected = evenCues.Select(cue => cue.Frame == 235 && cue.Command == 29 ? new PcMotionCue(235, 28) : cue).ToArray();
            if (markers.Length != 1 || markers[0].GetProperty("Frame").GetInt32() != 235 ||
                evenCues.Count(cue => cue.Frame == 235 && cue.Command == 29) != 1 || !oddCues.SequenceEqual(expected))
                throw new InvalidDataException("The source parity phrase changed another cue or marker timing.");
            foreach (var draw in odd.GetProperty("DrawComponents").EnumerateArray())
                if (draw.GetProperty("SourceClock4F").GetInt32() != ((projectedClock + draw.GetProperty("Frame").GetInt32()) & 65535) ||
                    draw.GetProperty("Components").GetProperty("PaletteState").GetProperty("Clock4F").GetInt32() != draw.GetProperty("SourceClock4F").GetInt32())
                    throw new InvalidDataException("The source projection lost its independent per-frame clock history.");
            result.Add(rank, oddCues);
        }
        return result;
    }

    private static JsonElement WithoutSetupClock(JsonElement row)
    {
        var setup = JsonNode.Parse(row.GetProperty("Setup").GetRawText())!.AsObject();
        if (!setup.Remove("SourceClock4F")) throw new InvalidDataException("Missing explicit source setup clock.");
        return JsonSerializer.SerializeToElement(setup);
    }
    private static bool Equal(JsonElement left, JsonElement right) => JsonSerializer.Serialize(left) == JsonSerializer.Serialize(right);

    private static void ValidateSource(JsonElement source, PcGameData data, int palette)
    {
        if (!source.GetProperty("Passed").GetBoolean() || source.GetProperty("Format").GetString() != "lotss-selected-syougekiha-source-1" ||
            source.GetProperty("SourceCases").GetInt32() != 9 || source.GetProperty("Cases").GetArrayLength() != 9 ||
            source.GetProperty("NewSourceCases").GetInt32() != 8 || source.GetProperty("RetainedActualCases").GetInt32() != 1 ||
            source.GetProperty("DeterministicRepeats").GetInt32() != 3 || source.GetProperty("RetainedActualDeterministicRepeats").GetInt32() != 1 ||
            !source.GetProperty("ActualObservedProfileIncluded").GetBoolean() || source.GetProperty("ActualProfileRenderedAgain").GetBoolean() ||
            source.GetProperty("OriginalCpuExecuted").GetBoolean() || source.GetProperty("NativeLibraryCalls").GetInt32() != 0 ||
            source.GetProperty("RawFlow14C7").GetInt32() != 0 || source.GetProperty("Action").GetInt32() != 1 ||
            source.GetProperty("Flags").GetInt32() != 1 || source.GetProperty("Air").GetBoolean() ||
            source.GetProperty("ReferenceSha256").GetString() != "F5226E5174E8EEE85FF4700A99BE8E35759F41419C97295C73DD33B3CD16010C" ||
            source.GetProperty("ReferenceAssemblySha256").GetString() != "1B2380B964A501BFA0EA66998CB21C6A027E1B76B3237AE276F4CBB375E2F953" ||
            source.GetProperty("ReferenceCoreSha256").GetString() != "533A1603FFBC8D9FFA25893B980EDA6D56A55D03095100ED99F4EADBB5587D85")
            throw new InvalidDataException("Expected the pinned modern raw1 basis and actual-cast provenance.");
        var actor = source.GetProperty("Actor").GetInt32();
        var target = source.GetProperty("Target").GetInt32();
        if (!PcSyougekihaContext.Bodies(data, actor, target) || data.BattleArtwork!.Motion!.Visuals!.PaletteStyles[actor] != palette)
            throw new InvalidDataException("The actual source body metadata differs from this palette/geometry class.");
        var closure = source.GetProperty("SourceCommandClosure");
        if (closure.GetProperty("Effect").GetInt32() != 0x20 ||
            !closure.GetProperty("ExecutedResultConsumers").EnumerateArray().Select(value => value.GetInt32()).SequenceEqual(new[] { 0x2E }) ||
            !closure.GetProperty("NoMagnitudeHitConsumerExecuted").GetBoolean() || closure.GetProperty("Command1CExecuted").GetBoolean() ||
            !closure.GetProperty("RawRank3And4CompleteDrawEqual").GetBoolean() || !closure.GetProperty("MissRank0And4CompleteDrawEqual").GetBoolean())
            throw new InvalidDataException("Raw1 hit/rank reuse lost its source consumer closure.");
        var rows = source.GetProperty("Cases").EnumerateArray().ToArray();
        if (rows.Select(Profile).Distinct().Count() != rows.Length || rows.Any(row =>
            row.GetProperty("SourceCommandSites").EnumerateArray().Any(command => command.GetProperty("Command").GetInt32() is 0x79 or 0x7A)))
            throw new InvalidDataException("Duplicate raw1 source profiles or unqualified magnitude-hit consumers.");
        var actual = source.GetProperty("ActualLocalResult");
        var actualRank = actual.GetProperty("Rank").GetInt32();
        var actualHits = actual.GetProperty("Hits").GetInt32();
        var expected = new[] { ((1, actualRank, 0), (actualHits, actualRank, 0)), ((1, actualRank, 0), (4, actualRank, 0)),
            ((1, 3, 0), (1, 4, 0)), ((0, 0, 1), (0, 4, 1)) };
        var aliases = source.GetProperty("AliasComparisons").EnumerateArray().ToArray();
        if (aliases.Length != expected.Length) throw new InvalidDataException("Missing raw1 source aliases.");
        string[] fields = ["Frames", "FrameHashes", "DrawGeometryPaletteHashes", "MotionFields", "DrawComponents", "Sounds", "PlaneChanges", "PaletteEvents", "VramTransfers"];
        if (rows[0].TryGetProperty("PaletteCopies", out _)) fields = [.. fields, "PaletteCopies"];
        foreach (var (from, to) in expected)
        {
            var alias = aliases.Single(alias => Profile(alias.GetProperty("Source")) == from && Profile(alias.GetProperty("Alias")) == to);
            if (!alias.GetProperty("Passed").GetBoolean() || !alias.GetProperty("Fields").Deserialize<string[]>()!.SequenceEqual(fields))
                throw new InvalidDataException("Incomplete full-state raw1 alias comparison.");
            var left = rows.Single(row => Profile(row) == from);
            var right = rows.Single(row => Profile(row) == to);
            if (fields.Any(field => JsonSerializer.Serialize(left.GetProperty(field)) != JsonSerializer.Serialize(right.GetProperty(field))))
                throw new InvalidDataException("Raw1 aliases differ in their complete source clock, drawing or sound.");
        }
    }

    private static void ValidateComponentAndNative(JsonElement source, string sourceHash, JsonElement component, string componentHash,
        string contentHash, JsonElement native, string contentIdentity)
    {
        if (!component.GetProperty("Passed").GetBoolean() || component.GetProperty("ContentSha256").GetString() != contentHash ||
            component.GetProperty("SourceProofSha256").GetString() != sourceHash || component.GetProperty("ActualTracksAdded").GetInt32() != 0 ||
            !component.GetProperty("ExistingOwnerTracksUnchanged").GetBoolean() || !component.GetProperty("OldAnimationPayloadPreserved").GetBoolean() ||
            component.GetProperty("CompleteActorSpritesBaked").GetInt32() != 0 || component.GetProperty("CompleteArenaImagesBaked").GetInt32() != 0 ||
            component.GetProperty("SourceComparisons").EnumerateArray().Any(row => !row.GetProperty("Passed").GetBoolean()))
            throw new InvalidDataException("The source component package changed or lacks exact preflight acceptance.");
        var frames = source.GetProperty("Cases").EnumerateArray().Sum(row => row.GetProperty("Frames").GetInt32());
        if (!native.GetProperty("Passed").GetBoolean() || native.GetProperty("ContentSha256").GetString() != contentHash ||
            native.GetProperty("ContentIdentity").GetString() != contentIdentity || native.GetProperty("SourceProofSha256").GetString() != sourceHash ||
            native.GetProperty("ComponentManifestSha256").GetString() != componentHash ||
            native.GetProperty("NativeContextSha256").GetString() != source.GetProperty("NativeContextSha256").GetString() ||
            native.GetProperty("StrictNativeSourceFrames").GetInt32() != frames ||
            native.GetProperty("IsolatedBodyRgbaComparisons").GetInt32() != frames * 2 || native.GetProperty("SourcePoseOffsetComparisons").GetInt32() != frames * 2 ||
            native.GetProperty("CompleteActorSpritesBaked").GetInt32() != 0 || native.GetProperty("CompleteArenaImagesBaked").GetInt32() != 0 ||
            native.GetProperty("ActualTracksAdded").GetInt32() != 0 || native.GetProperty("OriginalCpuExecuted").GetBoolean())
            throw new InvalidDataException("Every component frame needs exact native body, offset and venue acceptance.");
    }

    private static (int Hits, int Rank, int Modifier) Profile(JsonElement row)
        => (row.GetProperty("Hits").GetInt32(), row.GetProperty("Rank").GetInt32(), row.GetProperty("Modifier").GetInt32());

    private static JsonDocument OpenPin(JsonElement pin, out string sha)
    {
        var bytes = File.ReadAllBytes(pin.GetProperty("Path").GetString()!);
        sha = Hash(bytes);
        if (!SameHash(sha, pin.GetProperty("Sha256").GetString())) throw new InvalidDataException("A pinned Syougekiha acceptance input changed.");
        return JsonDocument.Parse(bytes);
    }

    private static bool SameImage(PcImage left, PcImage right)
        => left.Id == right.Id && left.Entry == right.Entry && left.Width == right.Width && left.Height == right.Height &&
           left.OriginX == right.OriginX && left.OriginY == right.OriginY && left.Sha256 == right.Sha256 &&
           SameMask(left.Priority, right.Priority) && SameMask(left.Columns, right.Columns);
    private static bool SameMask(byte[]? left, byte[]? right) => left is null ? right is null : right is not null && left.SequenceEqual(right);
    private static bool SameHash(string left, string? right) => string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
    private static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));
    private static string HashFile(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream));
    }
    private static byte[] ReadAnimation(string path)
    {
        using var zip = ZipFile.OpenRead(path);
        using var entry = zip.GetEntry(PcSkillBankCodec.Entry)!.Open();
        using var memory = new MemoryStream();
        entry.CopyTo(memory);
        return memory.ToArray();
    }
}
