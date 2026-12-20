using System.Buffers.Binary;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

// The first component stage appends unused clips. A later native comparison
// and indexed-clock qualification must precede any connected gameplay owner.
public static class PcPsychoBeamComponentConverter
{
    private const string PacketPin = "38E26599B3746DF61637E5BD92CD97E36D1DE678D2FB661AD447446C85303D7D";
    private const string ProofPin = "7A08A14E1EB47630DD18A0DDDD4D79D8A7C7AC8CA77DBC97F8B4F5E2056A07AC";
    private const string RomPin = "F5226E5174E8EEE85FF4700A99BE8E35759F41419C97295C73DD33B3CD16010C";

    public static void Upgrade(string reference, string previous, string nativeContext,
        string sourceProof, string expectedProofSha256, string destination)
    {
        var reportPath = destination + ".psycho-beam-components.json";
        if (File.Exists(destination) || File.Exists(destination + ".partial") || File.Exists(reportPath))
            throw new IOException("Choose fresh Psycho Beam component outputs.");
        var rom = File.ReadAllBytes(reference);
        var packetBytes = File.ReadAllBytes(nativeContext);
        var proofBytes = File.ReadAllBytes(sourceProof);
        if (Hash(rom) != RomPin || Hash(packetBytes) != PacketPin || Hash(proofBytes) != ProofPin ||
            !ProofPin.Equals(expectedProofSha256, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("The explicitly qualified Psycho Beam inputs changed.");
        using var packetDocument = JsonDocument.Parse(packetBytes);
        using var proofDocument = JsonDocument.Parse(proofBytes);
        var packet = packetDocument.RootElement;
        var proof = proofDocument.RootElement;
        var context = proof.GetProperty("NormalizedContext");
        if (proof.GetProperty("Format").GetString() != "lotss-selected-psycho-beam-source-1" ||
            !proof.GetProperty("Passed").GetBoolean() || proof.GetProperty("SourceCases").GetInt32() != 2 ||
            proof.GetProperty("DeterministicRepeats").GetInt32() != 2 ||
            proof.GetProperty("NativeContextSha256").GetString() != PacketPin ||
            proof.GetProperty("OriginalCpuExecuted").GetBoolean() ||
            proof.GetProperty("NativeLibraryCalls").GetInt32() != 0 ||
            !proof.GetProperty("OrdinaryTier5Unconditional").GetBoolean() ||
            !proof.GetProperty("EffectEntryAfterHeader").GetBoolean() ||
            proof.GetProperty("StatusAppliedInsideFilm").GetBoolean() ||
            proof.GetProperty("SourceFlow14C7").GetInt32() != 0x40 ||
            proof.GetProperty("OriginalImmediateCalculationCountPerProfile").GetInt32() != 1 ||
            proof.GetProperty("HeaderWaitExecuted").GetBoolean() ||
            proof.GetProperty("HeaderClockTicksAdded").GetInt32() != 0 ||
            proof.GetProperty("ReferenceAssemblySha256").GetString() != "1B2380B964A501BFA0EA66998CB21C6A027E1B76B3237AE276F4CBB375E2F953" ||
            proof.GetProperty("ReferenceCoreSha256").GetString() != "533A1603FFBC8D9FFA25893B980EDA6D56A55D03095100ED99F4EADBB5587D85" ||
            proof.GetProperty("ReferenceSha256").GetString() != RomPin ||
            !Same(context, packet.GetProperty("NormalizedContext")))
            throw new InvalidDataException("Expected exact independent pre-status Psycho Beam miss/hit source qualification.");
        foreach (var prefix in new[] { "NativeCheckpoint", "AfterCheckpoint" })
        {
            var expected = packet.GetProperty(prefix + "Sha256").GetString();
            if (FileHash(packet.GetProperty(prefix).GetString()!) != expected ||
                proof.GetProperty(prefix + "Sha256").GetString() != expected)
                throw new InvalidDataException("The retained actual public Psycho Beam checkpoint changed.");
        }

        using var parent = new PcContent(previous);
        var data = parent.Data;
        var bank = data.BattleArtwork?.Skills ?? throw new InvalidDataException("Missing native skill bank.");
        if (bank.BinaryBank is null || bank.PaletteBank is null || bank.PaletteAnimations is null || data.ImageMasks is null)
            throw new InvalidDataException("Expected the existing packed native animation/palette parent.");
        var fixtureIdentity = packet.GetProperty("ContentIdentity").GetString();
        if (fixtureIdentity != parent.Identity && !data.PreviousContentIdentities.Contains(fixtureIdentity))
            throw new InvalidDataException("The actual Psycho Beam fixture is outside the additive parent ancestry.");
        var oldClips = bank.Clips;
        var oldTracks = bank.Tracks;
        var oldImages = data.Images.ToArray();
        var clips = oldClips.ToList();
        var known = data.Images.ToDictionary(image => image.Id, StringComparer.Ordinal);
        var added = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        var comparisons = new List<object>();
        var contexts = new List<object>();
        var source = new OriginalEffectData(rom);
        var graphics = new OriginalBattleGraphics(rom);

        string Texture(byte[] pixels, int size, byte[]? priority)
        {
            using var digest = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            digest.AppendData(pixels);
            if (priority is not null) digest.AppendData(priority);
            var id = "probe/psycho-beam/" + Convert.ToHexString(digest.GetHashAndReset());
            var width = size;
            var height = priority is null ? size : 128;
            if (pixels.Length != checked(width * height * 4) ||
                priority is not null && priority.Length != checked(width * height))
                throw new InvalidDataException("Invalid split Psycho Beam texture geometry.");
            if (known.TryGetValue(id, out var existing))
            {
                if (existing.Width != width || existing.Height != height || existing.Sha256 != Hash(pixels) ||
                    !SameMask(existing.Priority, priority))
                    throw new InvalidDataException("A split texture identity has different retained pixels or depth.");
                return id;
            }
            var entry = "images/" + id + ".rgba";
            var image = new PcImage(id, entry, width, height, 0, 0, Hash(pixels), priority);
            data.Images.Add(image);
            known.Add(id, image);
            added.Add(entry, pixels);
            return id;
        }

        void Refuse(string stage, string reason)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
            File.WriteAllText(reportPath, JsonSerializer.Serialize(new
            {
                Passed = false, Stage = stage, Reason = reason, SourceComparisons = comparisons,
                NativeContextSha256 = PacketPin, SourceProofSha256 = ProofPin,
                ActualTracksAdded = 0, RuntimeOwnerConnected = false, OriginalCpuExecuted = false
            }, new JsonSerializerOptions { WriteIndented = true }));
        }

        var rows = proof.GetProperty("Cases").EnumerateArray().ToArray();
        if (rows.Length != 2 || !rows.Select(row => row.GetProperty("Hits").GetInt32()).Order().SequenceEqual(new[] { 0, 1 }))
            throw new InvalidDataException("The two qualified Psycho Beam outcome profiles changed.");
        foreach (var row in rows)
        {
            var hits = row.GetProperty("Hits").GetInt32();
            var rank = row.GetProperty("Rank").GetInt32();
            var modifier = row.GetProperty("Modifier").GetInt32();
            var expectedFrames = hits == 0 ? 354 : 389;
            if (row.GetProperty("Actor").GetInt32() != 56 || row.GetProperty("Target").GetInt32() != 59 ||
                row.GetProperty("Action").GetInt32() != 49 || rank != 2 ||
                row.GetProperty("RawDamage").GetInt32() != context.GetProperty("RawDamage").GetInt32() ||
                row.GetProperty("Latch").GetInt32() != context.GetProperty("Latch").GetInt32() ||
                row.GetProperty("Staged").GetInt32() != 0 || row.GetProperty("Flow14C7").GetInt32() != 0x40 ||
                row.GetProperty("SourceClock4F").GetInt32() != context.GetProperty("SourceClock4F").GetInt32() ||
                row.GetProperty("SourceClock51").GetInt32() != context.GetProperty("SourceClock51").GetInt32() ||
                row.GetProperty("ActualObservedProfile").GetBoolean() != (hits == 0) ||
                row.GetProperty("VisualResultProjection").GetBoolean() != (hits != 0) ||
                row.GetProperty("OriginalImmediateCalculationCount").GetInt32() != 1 ||
                !row.GetProperty("OriginalImmediateResultMatchesNativeTrace").GetBoolean() ||
                row.GetProperty("StatusAppliedInsideFilm").GetBoolean() || row.GetProperty("GroupedCast").GetBoolean() ||
                !row.GetProperty("CompleteOam").GetBoolean() || !row.GetProperty("OpaqueSourceArena").GetBoolean())
                throw new InvalidDataException("A qualified Psycho Beam source profile changed its setup or provenance.");
            (PcSkillClip Clip, PcResolvedSkillComponentReference.Evidence Proof) built;
            try
            {
                built = PcPsychoBeamReference.Build(source, graphics, context, hits, rank, modifier, Texture);
            }
            catch (Exception error) when (error is InvalidDataException or NotSupportedException)
            {
                Refuse("UnrepresentableComponent", error.Message);
                throw;
            }
            var expectedHashes = row.GetProperty("FrameHashes").Deserialize<string[]>()!;
            var expectedGeometry = row.GetProperty("DrawGeometryPaletteHashes").Deserialize<string[]>()!;
            var expectedMotion = row.GetProperty("MotionFields").Deserialize<PcMotionFrame[]>()!;
            var expectedCues = row.GetProperty("Sounds").Deserialize<PcMotionCue[]>()!;
            var rgbaEqual = expectedHashes.SequenceEqual(built.Proof.SourceFrameHashes);
            var geometryEqual = expectedGeometry.SequenceEqual(built.Proof.DrawGeometryPaletteHashes);
            var motionEqual = expectedMotion.SequenceEqual(built.Clip.Motion.Frames);
            var cuesEqual = expectedCues.SequenceEqual(built.Clip.Motion.Cues);
            var passed = row.GetProperty("Frames").GetInt32() == expectedFrames &&
                built.Proof.Frames == expectedFrames && built.Clip.Motion.Frames.Length == expectedFrames &&
                built.Proof.CompleteActorSpritesBaked == 0 && built.Proof.CompleteArenaImagesBaked == 0 &&
                rgbaEqual && geometryEqual && motionEqual && cuesEqual;
            var first = Enumerable.Range(0, Math.Min(expectedHashes.Length, built.Proof.SourceFrameHashes.Length))
                .FirstOrDefault(frame => expectedHashes[frame] != built.Proof.SourceFrameHashes[frame], -1);
            comparisons.Add(new
            {
                Hits = hits, Rank = rank, Modifier = modifier, Passed = passed, Frames = built.Proof.Frames,
                SourceRgbaEqual = rgbaEqual, CompleteDrawStateEqual = geometryEqual,
                MotionFieldsEqual = motionEqual, CuesEqual = cuesEqual, FirstDifferentFrame = first
            });
            if (!passed)
            {
                Refuse("IndependentSourcePreflight", $"Split Psycho Beam differs at h{hits}/r{rank}/m{modifier}.");
                throw new InvalidDataException("Psycho Beam independent source preflight refused; no pack emitted.");
            }
            var index = clips.Count;
            clips.Add(built.Clip);
            contexts.Add(new
            {
                Actor = 56, Target = 59, Action = 49, Map = 24, Flags = 1, Air = false, Enemy = true,
                BackgroundIndex = 0, Hits = hits, Rank = rank, Modifier = modifier,
                RawDamage = context.GetProperty("RawDamage").GetInt32(),
                Latch = context.GetProperty("Latch").GetInt32(), Staged = 0, Flow14C7 = 0x40,
                SourceClock4F = context.GetProperty("SourceClock4F").GetInt32(),
                SourceClock51 = context.GetProperty("SourceClock51").GetInt32(),
                ActualObservedProfile = hits == 0, VisualResultProjection = hits != 0,
                Frames = built.Proof.Frames, NativeClip = index,
                FrameHashes = built.Proof.SourceFrameHashes,
                DrawGeometryPaletteHashes = built.Proof.DrawGeometryPaletteHashes,
                built.Proof.Components, built.Proof.MaximumNonbodySprites,
                built.Proof.CompleteActorSpritesBaked, built.Proof.CompleteArenaImagesBaked,
                FiniteCueKey = PcBattleAudioPlayback.Key(built.Clip.Motion), SourceEqual = true
            });
        }

        bank.Clips = clips.ToArray();
        if (!bank.Tracks.SequenceEqual(oldTracks))
            throw new InvalidDataException("An existing owner track changed during unused component conversion.");
        data.PreviousContentIdentities = data.PreviousContentIdentities.Append(parent.Identity).Distinct(StringComparer.Ordinal).ToArray();
        using var original = ZipFile.OpenRead(previous);
        byte[] ReadEntry(string entry)
        {
            using var input = (original.GetEntry(entry) ?? throw new InvalidDataException("Missing retained archive entry.")).Open();
            using var buffer = new MemoryStream();
            input.CopyTo(buffer);
            return buffer.ToArray();
        }
        var nativeBytes = PcSkillBankCodec.Write(bank.Clips, data.Images);
        var oldNative = ReadEntry(PcSkillBankCodec.Entry);
        if (nativeBytes.Length < oldNative.Length || !oldNative.AsSpan(18).SequenceEqual(nativeBytes.AsSpan(18, oldNative.Length - 18)))
            throw new InvalidDataException("A retained native animation payload changed.");
        bank.BinaryBank = new(PcSkillBankCodec.Entry, Hash(nativeBytes), bank.Clips.Length,
            bank.Clips.Select(clip => new PcSkillAudioClock(clip.Motion.Frames.Length, clip.Motion.Cues)).ToArray());
        var masks = PcImageMaskCodec.Write(data.Images);
        var maskAsset = new PcImageMaskBankAsset(PcImageMaskCodec.Entry, Hash(masks), data.Images.Count);
        var decodedMasks = PcImageMaskCodec.Read(masks, maskAsset,
            data.Images.Select(image => image with { Priority = null, Columns = null }).ToArray());
        for (var index = 0; index < oldImages.Length; index++)
        {
            var before = oldImages[index];
            var after = decodedMasks[index];
            if ((before with { Priority = null, Columns = null }) != (after with { Priority = null, Columns = null }) ||
                !SameMask(before.Priority, after.Priority) || !SameMask(before.Columns, after.Columns))
                throw new InvalidDataException("A retained image descriptor or native mask changed.");
        }
        data.ImageMasks = maskAsset;
        var oldPaletteAsset = bank.PaletteBank!;
        var paletteBytes = ReadEntry(oldPaletteAsset.Entry);
        if (Hash(paletteBytes) != oldPaletteAsset.Sha256 ||
            BinaryPrimitives.ReadInt32LittleEndian(paletteBytes.AsSpan(14, 4)) != oldImages.Length)
            throw new InvalidDataException("The retained packed palette catalogue changed.");
        var retainedPaletteHash = PalettePayloadHash(paletteBytes);
        BinaryPrimitives.WriteInt32LittleEndian(paletteBytes.AsSpan(14, 4), data.Images.Count);
        if (PalettePayloadHash(paletteBytes) != retainedPaletteHash)
            throw new InvalidDataException("A retained packed palette record changed.");
        bank.PaletteBank = oldPaletteAsset with { CatalogueCount = data.Images.Count, Sha256 = Hash(paletteBytes) };

        var partial = destination + ".partial";
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        File.Copy(previous, partial);
        using (var output = ZipFile.Open(partial, ZipArchiveMode.Update))
        {
            void Replace(string entry, byte[] value)
            {
                output.GetEntry(entry)?.Delete();
                using var stream = output.CreateEntry(entry, CompressionLevel.Fastest).Open();
                stream.Write(value);
            }
            foreach (var (entry, pixels) in added)
            {
                if (output.GetEntry(entry) is not null)
                    throw new InvalidDataException("A new component entry replaces a retained image.");
                Replace(entry, pixels);
            }
            Replace(PcSkillBankCodec.Entry, nativeBytes);
            Replace(PcImageMaskCodec.Entry, masks);
            Replace(oldPaletteAsset.Entry, paletteBytes);
            var hydratedClips = bank.Clips;
            var hydratedImages = data.Images;
            var hydratedPalettes = bank.PaletteAnimations;
            try
            {
                bank.Clips = [];
                data.Images = hydratedImages.Select(image => image with { Priority = null, Columns = null }).ToList();
                bank.PaletteAnimations = null;
                output.GetEntry("game.json")!.Delete();
                using var json = output.CreateEntry("game.json", CompressionLevel.Fastest).Open();
                JsonSerializer.Serialize(json, data);
            }
            finally
            {
                bank.Clips = hydratedClips;
                data.Images = hydratedImages;
                bank.PaletteAnimations = hydratedPalettes;
            }
        }
        using (var verified = new PcContent(partial))
        {
            var saved = verified.Data.BattleArtwork!.Skills!;
            if (!saved.Tracks.SequenceEqual(oldTracks) || saved.Clips.Length != oldClips.Length + 2 ||
                saved.PaletteBank != bank.PaletteBank || verified.Data.Images.Count != data.Images.Count)
                throw new InvalidDataException("The additive Psycho Beam archive changed its published ownership.");
        }
        File.Move(partial, destination);
        File.WriteAllText(reportPath, JsonSerializer.Serialize(new
        {
            Format = "lotss-psycho-beam-components-1", Passed = true,
            ParentSha256 = FileHash(previous), ContentSha256 = FileHash(destination),
            NativeContext = Path.GetFullPath(nativeContext), NativeContextSha256 = PacketPin,
            SourceProof = Path.GetFullPath(sourceProof), SourceProofSha256 = ProofPin,
            OldClips = oldClips.Length, NewClips = 2, OldTracks = oldTracks.Length, NewTracks = 0,
            OldImages = oldImages.Length, NewImages = added.Count, SourceComparisons = comparisons, Contexts = contexts,
            OldAnimationPayloadPreserved = true, ExistingOwnerTracksPreserved = true,
            ExistingPalettePayloadPreserved = true, ExistingPalettePayloadSha256 = retainedPaletteHash,
            ExistingMasksPreserved = true, PackedPaletteCatalogueCountUpdated = true, PackedPaletteRowsAdded = 0,
            ActualTracksAdded = 0, CompleteActorSpritesBaked = 0, CompleteArenaImagesBaked = 0,
            RuntimeOwnerConnected = false, NativeCompositionAcceptancePending = true,
            IndexedClockPlanPending = true, FiniteAudioAcceptancePending = true,
            OriginalCpuExecuted = false, EarnedCampaignCheckpoint = false, CampaignComplete = false
        }, new JsonSerializerOptions { WriteIndented = true }));
    }

    private static bool Same(JsonElement left, JsonElement right)
        => JsonNode.DeepEquals(JsonNode.Parse(left.GetRawText()), JsonNode.Parse(right.GetRawText()));

    private static bool SameMask(byte[]? before, byte[]? after)
        => before is null ? after is null : after is not null && before.AsSpan().SequenceEqual(after);

    private static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));

    private static string FileHash(string path)
    {
        using var input = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(input));
    }

    private static string PalettePayloadHash(byte[] bytes)
    {
        using var digest = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        digest.AppendData(bytes.AsSpan(0, 14));
        digest.AppendData(bytes.AsSpan(18));
        return Convert.ToHexString(digest.GetHashAndReset());
    }
}
