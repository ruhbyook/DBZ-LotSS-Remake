using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

// Independent source preflight followed by an additive, unused component clip.
// Publishing Scene22 tracks requires separate native body/venue acceptance.
public static class PcSyougekihaComponentConverter
{
    public static void Upgrade(string reference, string previous, string nativeContext, string sourceProof,
        string expectedProofSha256, string destination)
    {
        var reportPath = destination + ".syougekiha-components.json";
        if (File.Exists(destination) || File.Exists(destination + ".partial") || File.Exists(reportPath))
            throw new IOException("Choose fresh Syougekiha component outputs.");

        var rom = File.ReadAllBytes(reference);
        if (Hash(rom) != "F5226E5174E8EEE85FF4700A99BE8E35759F41419C97295C73DD33B3CD16010C")
            throw new InvalidDataException("Reference input changed.");
        var contextBytes = File.ReadAllBytes(nativeContext);
        var proofBytes = File.ReadAllBytes(sourceProof);
        if (!string.Equals(Hash(proofBytes), expectedProofSha256, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Expected the pinned actual Syougekiha context and independent source proof.");
        using var nativeDocument = JsonDocument.Parse(contextBytes);
        using var proofDocument = JsonDocument.Parse(proofBytes);
        var native = nativeDocument.RootElement;
        var proof = proofDocument.RootElement;
        ValidateProof(proof, Hash(rom), Hash(contextBytes));
        ValidateRetainedActual(proof);
        var checkpointPath = native.GetProperty("NativeCheckpoint").GetString()!;
        var checkpointHash = Hash(File.ReadAllBytes(checkpointPath));
        if (checkpointHash != native.GetProperty("NativeCheckpointSha256").GetString() ||
            checkpointHash != proof.GetProperty("NativeCheckpointSha256").GetString())
            throw new InvalidDataException("The actual selected-record checkpoint changed.");

        var context = proof.GetProperty("NormalizedContext");
        var rows = proof.GetProperty("Cases").EnumerateArray().ToArray();
        var observed = native.GetProperty("ActualLocalResult");
        if (!rows.Any(row => row.GetProperty("Hits").GetInt32() == observed.GetProperty("Hits").GetInt32() &&
                            row.GetProperty("Rank").GetInt32() == observed.GetProperty("Rank").GetInt32() &&
                            row.GetProperty("Modifier").GetInt32() == observed.GetProperty("Modifier").GetInt32()) ||
            rows.Select(row => (row.GetProperty("Hits").GetInt32(), row.GetProperty("Rank").GetInt32(), row.GetProperty("Modifier").GetInt32())).Distinct().Count() != rows.Length)
            throw new InvalidDataException("The source profiles must include the actual cast and retain unique raw result selectors.");
        using var parent = new PcContent(previous);
        var data = parent.Data;
        var bank = data.BattleArtwork?.Skills ?? throw new InvalidDataException("The parent requires an existing skill bank.");
        if (bank.BinaryBank is null || data.ImageMasks is null)
            throw new InvalidDataException("The parent requires its qualified native animation and image-mask banks.");
        var clips = bank.Clips.ToList();
        var oldClips = clips.Count;
        var oldImages = data.Images.ToArray();
        var oldTracks = bank.Tracks.ToArray();
        var added = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        var known = data.Images.ToDictionary(image => image.Id, StringComparer.Ordinal);
        var comparisons = new List<object>();
        var contexts = new List<object>();
        var clipKeys = new Dictionary<string, int>(StringComparer.Ordinal);
        var cueKeys = new HashSet<string>(StringComparer.Ordinal);
        var source = new OriginalEffectData(rom);
        var graphics = new OriginalBattleGraphics(rom);
        var actor = proof.GetProperty("Actor").GetInt32();
        var target = proof.GetProperty("Target").GetInt32();
        var rawDamage = context.GetProperty("RawDamage").GetInt32();
        var latch = context.GetProperty("Latch").GetInt32();
        var staged = context.GetProperty("Staged").GetInt32();
        var clock4F = context.GetProperty("SourceClock4F").GetInt32();
        var clock51 = context.GetProperty("SourceClock51").GetInt32();

        string Texture(byte[] pixels, int size, byte[]? priority)
        {
            using var digest = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            digest.AppendData(pixels);
            if (priority is not null) digest.AppendData(priority);
            var id = "battle/resolved-skills/" + Convert.ToHexString(digest.GetHashAndReset());
            var height = priority is null ? size : 128;
            if (known.TryGetValue(id, out var existing))
            {
                if (existing.Width != size || existing.Height != height || existing.Sha256 != Hash(pixels) ||
                    !(existing.Priority ?? []).SequenceEqual(priority ?? []) || existing.Columns is not null)
                    throw new InvalidDataException("Resolved texture identity differs from the existing image.");
                return id;
            }
            var image = new PcImage(id, "images/" + id + ".rgba", size, height, 0, 0, Hash(pixels), priority);
            known.Add(id, image);
            data.Images.Add(image);
            added.Add(id, pixels);
            return id;
        }

        foreach (var row in rows)
        {
            ValidateCase(native, proof, context, row);
            var hits = row.GetProperty("Hits").GetInt32();
            var rank = row.GetProperty("Rank").GetInt32();
            var modifier = row.GetProperty("Modifier").GetInt32();
            (PcSkillClip Clip, PcResolvedSkillComponentReference.Evidence Proof) built;
            try
            {
                built = PcSyougekihaReference.Build(source, graphics, context,
                    hits, rank, modifier, Texture);
            }
            catch (Exception error) when (error is InvalidDataException or NotSupportedException)
            {
                WriteFailure("UnrepresentableComponent", error.Message);
                throw;
            }

            var expectedFrames = row.GetProperty("FrameHashes").Deserialize<string[]>()!;
            var expectedGeometry = row.GetProperty("DrawGeometryPaletteHashes").Deserialize<string[]>()!;
            var expectedMotion = row.GetProperty("MotionFields").Deserialize<PcMotionFrame[]>()!;
            var expectedCues = row.GetProperty("Sounds").Deserialize<PcMotionCue[]>()!;
            var rgbaEqual = expectedFrames.SequenceEqual(built.Proof.SourceFrameHashes);
            var geometryEqual = expectedGeometry.SequenceEqual(built.Proof.DrawGeometryPaletteHashes);
            var motionEqual = expectedMotion.SequenceEqual(built.Clip.Motion.Frames);
            var cuesEqual = expectedCues.SequenceEqual(built.Clip.Motion.Cues);
            var passed = row.GetProperty("Frames").GetInt32() == built.Proof.Frames &&
                         rgbaEqual && geometryEqual && motionEqual && cuesEqual &&
                         built.Proof.CompleteActorSpritesBaked == 0 && built.Proof.CompleteArenaImagesBaked == 0;
            var firstDifferent = Enumerable.Range(0, Math.Min(expectedFrames.Length, built.Proof.SourceFrameHashes.Length))
                .FirstOrDefault(frame => expectedFrames[frame] != built.Proof.SourceFrameHashes[frame], -1);
            comparisons.Add(new
            {
                Actor = actor, Target = target, Action = 1, Map = 24, Flags = 1, BackgroundIndex = 0,
                Hits = hits, Rank = rank, Modifier = modifier, RawDamage = rawDamage, Latch = latch, Staged = staged,
                Passed = passed, Frames = built.Proof.Frames, FirstDifferentFrame = firstDifferent,
                SourceRgbaEqual = rgbaEqual, CompleteDrawStateEqual = geometryEqual,
                MotionFieldsEqual = motionEqual, CuesEqual = cuesEqual
            });
            if (!passed)
            {
                WriteFailure("IndependentSourcePreflight", "The component producer differs from the independent actual raw1 projection.");
                throw new InvalidDataException("Syougekiha component source preflight failed.");
            }

            var clipKey = Hash(JsonSerializer.SerializeToUtf8Bytes(built.Clip));
            if (!clipKeys.TryGetValue(clipKey, out var nativeClip))
            {
                nativeClip = clips.Count;
                clips.Add(built.Clip);
                clipKeys.Add(clipKey, nativeClip);
            }
            cueKeys.Add(PcBattleAudioPlayback.Key(built.Clip.Motion));
            contexts.Add(new
            {
                NativeContext = Path.GetFullPath(nativeContext), NativeContextSha256 = Hash(contextBytes), NativeCheckpointSha256 = checkpointHash,
                SourceProof = Path.GetFullPath(sourceProof), SourceProofSha256 = Hash(proofBytes),
                Actor = actor, Target = target, Action = 1, Map = 24, Flags = 1, Air = false, BackgroundIndex = 0,
                PlayerIndex = context.GetProperty("PlayerIndex").GetInt32(), EnemyIndex = context.GetProperty("SelectedEnemyIndex").GetInt32(),
                Hits = hits, Rank = rank, Modifier = modifier, RawDamage = rawDamage, Latch = latch, Staged = staged,
                SourceClock4F = clock4F, SourceClock51 = clock51, Frames = built.Proof.Frames, NativeClip = nativeClip,
                FrameHashes = built.Proof.SourceFrameHashes, DrawGeometryPaletteHashes = built.Proof.DrawGeometryPaletteHashes,
                MotionFields = built.Clip.Motion.Frames, Sounds = built.Clip.Motion.Cues,
                built.Proof.Components, built.Proof.MaximumNonbodySprites,
                built.Proof.CompleteActorSpritesBaked, built.Proof.CompleteArenaImagesBaked, SourceEqual = true
            });
        }
        bank.Clips = clips.ToArray();
        if (!oldTracks.SequenceEqual(bank.Tracks) || !oldImages.SequenceEqual(data.Images.Take(oldImages.Length)))
            throw new InvalidDataException("Existing owner tracks or image descriptors changed.");
        data.PreviousContentIdentities = data.PreviousContentIdentities.Append(parent.Identity).Distinct().ToArray();
        var nativeBytes = PcSkillBankCodec.Write(bank.Clips, data.Images);
        using var previousZip = ZipFile.OpenRead(previous);
        using var priorStream = previousZip.GetEntry(PcSkillBankCodec.Entry)!.Open();
        using var memory = new MemoryStream();
        priorStream.CopyTo(memory);
        var oldNative = memory.ToArray();
        // The two counts in the18-byte header grow. Existing clip bytes and
        // their image indices retain their exact prefix after that header.
        if (!oldNative.AsSpan(18).SequenceEqual(nativeBytes.AsSpan(18, oldNative.Length - 18)))
            throw new InvalidDataException("Existing animation payload changed.");
        bank.BinaryBank = new(PcSkillBankCodec.Entry, Hash(nativeBytes), clips.Count,
            clips.Select(clip => new PcSkillAudioClock(clip.Motion.Frames.Length, clip.Motion.Cues)).ToArray());
        var masks = PcImageMaskCodec.Write(data.Images);
        data.ImageMasks = new(PcImageMaskCodec.Entry, Hash(masks), data.Images.Count);

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        var preserved = 0;
        using (var output = ZipFile.Open(destination + ".partial", ZipArchiveMode.Create))
        {
            foreach (var entry in previousZip.Entries)
            {
                if (entry.FullName is "game.json" || entry.FullName == PcSkillBankCodec.Entry || entry.FullName == PcImageMaskCodec.Entry) continue;
                using var input = entry.Open();
                using var copy = output.CreateEntry(entry.FullName, CompressionLevel.Fastest).Open();
                input.CopyTo(copy);
                preserved++;
            }
            foreach (var (id, pixels) in added)
            {
                using var image = output.CreateEntry("images/" + id + ".rgba", CompressionLevel.Fastest).Open();
                image.Write(pixels);
            }
            using (var entry = output.CreateEntry(PcSkillBankCodec.Entry, CompressionLevel.Fastest).Open()) entry.Write(nativeBytes);
            using (var entry = output.CreateEntry(PcImageMaskCodec.Entry, CompressionLevel.Fastest).Open()) entry.Write(masks);
            var fullClips = bank.Clips;
            var fullImages = data.Images;
            bank.Clips = [];
            data.Images = fullImages.Select(image => image with { Priority = null, Columns = null }).ToList();
            try
            {
                using var entry = output.CreateEntry("game.json", CompressionLevel.Fastest).Open();
                JsonSerializer.Serialize(entry, data);
            }
            finally
            {
                bank.Clips = fullClips;
                data.Images = fullImages;
            }
        }
        File.Move(destination + ".partial", destination);
        File.WriteAllText(reportPath, JsonSerializer.Serialize(new
        {
            Format = "lotss-syougekiha-unused-components-1", Passed = true,
            ParentSha256 = Hash(File.ReadAllBytes(previous)), ContentSha256 = Hash(File.ReadAllBytes(destination)),
            NativeContext = Path.GetFullPath(nativeContext), NativeContextSha256 = Hash(contextBytes),
            SourceProof = Path.GetFullPath(sourceProof), SourceProofSha256 = Hash(proofBytes),
            OldClips = oldClips, NewClips = clipKeys.Count, OldImages = oldImages.Length, NewImages = added.Count,
            PreservedOtherEntries = preserved, SourceComparisons = comparisons, Contexts = contexts,
            FiniteCueKeys = cueKeys.Order().ToArray(), SourceOutcomeProjectionCases = true,
            ActualTracksAdded = 0, ExistingOwnerTracksUnchanged = true, OldAnimationPayloadPreserved = true,
            ExistingImageDescriptorsAndMasksUnchanged = true, CompleteActorSpritesBaked = 0, CompleteArenaImagesBaked = 0,
            RuntimeOwnerConnected = false, NativeCompositionAcceptancePending = true, OriginalCpuExecuted = false
        }, new JsonSerializerOptions { WriteIndented = true }));

        void WriteFailure(string stage, string reason)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(reportPath))!);
            File.WriteAllText(reportPath, JsonSerializer.Serialize(new
            {
                Passed = false, Stage = stage, Reason = reason, SourceComparisons = comparisons,
                NativeContextSha256 = Hash(contextBytes), SourceProofSha256 = Hash(proofBytes),
                ActualTracksAdded = 0, RuntimeOwnerConnected = false, OriginalCpuExecuted = false
            }, new JsonSerializerOptions { WriteIndented = true }));
        }
    }

    private static void ValidateProof(JsonElement proof, string romHash, string contextHash)
    {
        if (proof.GetProperty("Format").GetString() != "lotss-selected-syougekiha-source-1" ||
            !proof.GetProperty("Passed").GetBoolean() || proof.GetProperty("OriginalCpuExecuted").GetBoolean() ||
            proof.GetProperty("NativeLibraryCalls").GetInt32() != 0 || proof.GetProperty("DeterministicRepeats").GetInt32() < 1 ||
            proof.GetProperty("SourceCases").GetInt32() < 1 || proof.GetProperty("Cases").GetArrayLength() != proof.GetProperty("SourceCases").GetInt32() ||
            proof.GetProperty("NativeContextSha256").GetString() != contextHash || proof.GetProperty("ReferenceSha256").GetString() != romHash ||
            proof.GetProperty("ReferenceAssemblySha256").GetString() != "1B2380B964A501BFA0EA66998CB21C6A027E1B76B3237AE276F4CBB375E2F953" ||
            proof.GetProperty("ReferenceCoreSha256").GetString() != "533A1603FFBC8D9FFA25893B980EDA6D56A55D03095100ED99F4EADBB5587D85" ||
            proof.GetProperty("RawFlow14C7").GetInt32() != 0 || proof.GetProperty("OrdinaryPhase").GetInt32() != 2 ||
            !proof.GetProperty("OrdinaryTier5Unconditional").GetBoolean() || !proof.GetProperty("SetupNmiOutsideMovie").GetBoolean() ||
            !proof.GetProperty("CommonSnapshotUsed").GetBoolean() || !proof.GetProperty("CommonInitializerSourcePinned").GetBoolean() ||
            proof.GetProperty("DamageRulesExecuted").GetBoolean() || proof.GetProperty("RuntimeOwnerConnected").GetBoolean() ||
            proof.GetProperty("PerEventActualProfileInferred").GetBoolean() || !proof.GetProperty("PostRoundRetainedGlobalIgnored").GetBoolean())
            throw new InvalidDataException("Expected the strict modern independent actual Syougekiha proof.");
    }

    private static void ValidateRetainedActual(JsonElement proof)
    {
        if (proof.GetProperty("SourceCases").GetInt32() == 1)
        {
            if (proof.GetProperty("DeterministicRepeats").GetInt32() != 1)
                throw new InvalidDataException("The actual Syougekiha source requires its deterministic repeat.");
            return;
        }
        if (proof.GetProperty("SourceCases").GetInt32() != 9 || proof.GetProperty("NewSourceCases").GetInt32() != 8 ||
            proof.GetProperty("RetainedActualCases").GetInt32() != 1 || proof.GetProperty("DeterministicRepeats").GetInt32() != 3 ||
            proof.GetProperty("RetainedActualDeterministicRepeats").GetInt32() != 1 ||
            !proof.GetProperty("ActualObservedProfileIncluded").GetBoolean() || proof.GetProperty("ActualProfileRenderedAgain").GetBoolean())
            throw new InvalidDataException("Expected the explicit bounded Syougekiha basis and retained actual source receipt.");
        var pin = proof.GetProperty("RetainedActualProof");
        var bytes = File.ReadAllBytes(pin.GetProperty("Path").GetString()!);
        if (Hash(bytes) != pin.GetProperty("Sha256").GetString())
            throw new InvalidDataException("The retained actual Syougekiha source proof changed.");
        using var actualDocument = JsonDocument.Parse(bytes);
        var actual = actualDocument.RootElement;
        ValidateProof(actual, proof.GetProperty("ReferenceSha256").GetString()!, proof.GetProperty("NativeContextSha256").GetString()!);
        if (!actual.GetProperty("Passed").GetBoolean() || actual.GetProperty("SourceCases").GetInt32() != 1 ||
            actual.GetProperty("DeterministicRepeats").GetInt32() != 1 ||
            actual.GetProperty("NativeCheckpointSha256").GetString() != proof.GetProperty("NativeCheckpointSha256").GetString())
            throw new InvalidDataException("The retained actual Syougekiha proof is incomplete.");
        var local = proof.GetProperty("ActualLocalResult");
        var retained = proof.GetProperty("Cases").EnumerateArray().Single(row =>
            row.GetProperty("Hits").GetInt32() == local.GetProperty("Hits").GetInt32() &&
            row.GetProperty("Rank").GetInt32() == local.GetProperty("Rank").GetInt32() &&
            row.GetProperty("Modifier").GetInt32() == local.GetProperty("Modifier").GetInt32());
        var original = actual.GetProperty("Cases")[0];
        foreach (var name in new[] { "Frames", "FrameHashes", "DrawGeometryPaletteHashes", "MotionFields", "DrawComponents", "Sounds", "PlaneChanges", "PaletteEvents", "VramTransfers", "SourceCommandSites" })
            if (JsonSerializer.Serialize(retained.GetProperty(name)) != JsonSerializer.Serialize(original.GetProperty(name)))
                throw new InvalidDataException("The bounded basis changed its retained actual Syougekiha source fields.");
    }

    private static void ValidateCase(JsonElement native, JsonElement proof, JsonElement context, JsonElement row)
    {
        var actor = PcSyougekihaReference.Selected(context, false).GetProperty("CardId").GetInt32();
        var target = PcSyougekihaReference.Selected(context, true).GetProperty("CardId").GetInt32();
        var observed = native.GetProperty("ActualLocalResult");
        if (proof.GetProperty("Actor").GetInt32() != actor || proof.GetProperty("Target").GetInt32() != target ||
            proof.GetProperty("Action").GetInt32() != 1 || proof.GetProperty("Map").GetInt32() != 24 ||
            proof.GetProperty("Flags").GetInt32() != 1 || proof.GetProperty("Air").GetBoolean() ||
            proof.GetProperty("Encounter").GetInt32() != 86 ||
            row.GetProperty("Actor").GetInt32() != actor || row.GetProperty("Target").GetInt32() != target ||
            row.GetProperty("Action").GetInt32() != 1 || row.GetProperty("Map").GetInt32() != 24 ||
            row.GetProperty("Flags").GetInt32() != 1 || row.GetProperty("Air").GetBoolean() ||
            row.GetProperty("Encounter").GetInt32() != 86 || row.GetProperty("BackgroundIndex").GetInt32() != 0 ||
            row.GetProperty("Hits").GetInt32() != row.GetProperty("RawHits").GetInt32() ||
            row.GetProperty("RawDamage").GetInt32() != observed.GetProperty("RawDamage").GetInt32() ||
            row.GetProperty("Latch").GetInt32() != observed.GetProperty("Latch").GetInt32() ||
            row.GetProperty("Staged").GetInt32() != observed.GetProperty("Staged").GetInt32() || row.GetProperty("Flow14C7").GetInt32() != 0 ||
            row.GetProperty("SourceClock4F").GetInt32() != context.GetProperty("SourceClock4F").GetInt32() ||
            row.GetProperty("SourceClock51").GetInt32() != context.GetProperty("SourceClock51").GetInt32() ||
            row.GetProperty("GroupedCast").GetBoolean() || !row.GetProperty("CompleteOam").GetBoolean() ||
            !row.GetProperty("OpaqueSourceArena").GetBoolean() || !row.GetProperty("BodyOnlyTransparentRasters").GetBoolean() ||
            row.GetProperty("DamageRulesExecuted").GetBoolean() || row.GetProperty("InputGates").GetArrayLength() != 0 ||
            context.GetProperty("RawDamage").GetInt32() != observed.GetProperty("RawDamage").GetInt32() ||
            context.GetProperty("Latch").GetInt32() != observed.GetProperty("Latch").GetInt32() ||
            context.GetProperty("Staged").GetInt32() != observed.GetProperty("Staged").GetInt32() ||
            context.GetProperty("SourceClock4F").GetInt32() != native.GetProperty("SourceClock4F").GetInt32() ||
            context.GetProperty("SourceClock51").GetInt32() != native.GetProperty("SourceClock51").GetInt32() ||
            context.GetProperty("PlayerIndex").GetInt32() != native.GetProperty("PlayerIndex").GetInt32() ||
            context.GetProperty("SelectedEnemyIndex").GetInt32() != native.GetProperty("SelectedEnemyIndex").GetInt32())
            throw new InvalidDataException("The actual selected Syougekiha result, source clocks or venue changed.");
        var original = proof.GetProperty("ActualLocalResult");
        if (original.GetProperty("Hits").GetInt32() != observed.GetProperty("Hits").GetInt32() ||
            original.GetProperty("Rank").GetInt32() != observed.GetProperty("Rank").GetInt32() ||
            original.GetProperty("Modifier").GetInt32() != observed.GetProperty("Modifier").GetInt32() ||
            original.GetProperty("RawDamage").GetInt32() != observed.GetProperty("RawDamage").GetInt32() ||
            original.GetProperty("Latch").GetInt32() != observed.GetProperty("Latch").GetInt32() ||
            original.GetProperty("Staged").GetInt32() != observed.GetProperty("Staged").GetInt32())
            throw new InvalidDataException("The fixed public native cast no longer matches its source profile.");
        PcSyougekihaReference.ValidateInput(context, row.GetProperty("Hits").GetInt32(), row.GetProperty("Rank").GetInt32(), row.GetProperty("Modifier").GetInt32());
    }

    private static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));
}
