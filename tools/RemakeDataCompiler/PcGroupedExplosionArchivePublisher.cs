using System.Buffers.Binary;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

public static class PcGroupedExplosionArchivePublisher
{
    public static void Upgrade(string previous, string nativePacket, string componentDirectory,
        string independentProof, string expectedIndependentSha256, string destination)
    {
        var reportPath = destination + ".grouped-explosion.json";
        if (File.Exists(destination) || File.Exists(destination + ".partial") || File.Exists(reportPath))
            throw new IOException("Choose fresh grouped Explosion archive and report paths.");
        string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));
        string FileHash(string path)
        {
            using var input = File.OpenRead(path);
            return Convert.ToHexString(SHA256.HashData(input));
        }
        bool Equal<T>(T value, JsonElement expected)
            => JsonNode.DeepEquals(JsonSerializer.SerializeToNode(value), JsonNode.Parse(expected.GetRawText()));
        bool Same(JsonElement left, JsonElement right)
            => JsonNode.DeepEquals(JsonNode.Parse(left.GetRawText()), JsonNode.Parse(right.GetRawText()));
        var directory = Path.GetFullPath(componentDirectory);
        string ComponentFile(string relative)
        {
            if (Path.IsPathRooted(relative)) throw new InvalidDataException("A component entry must be relative.");
            var path = Path.GetFullPath(Path.Combine(directory, relative));
            var within = Path.GetRelativePath(directory, path);
            if (within == ".." || within.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal))
                throw new InvalidDataException("A component entry escapes its pinned directory.");
            return path;
        }
        var packetBytes = File.ReadAllBytes(nativePacket);
        var sourceBytes = File.ReadAllBytes(independentProof);
        var projectionBytes = File.ReadAllBytes(ComponentFile("projection.json"));
        if (!Hash(sourceBytes).Equals(expectedIndependentSha256, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("The explicitly pinned independent source proof changed.");
        using var packetDocument = JsonDocument.Parse(packetBytes);
        using var sourceDocument = JsonDocument.Parse(sourceBytes);
        using var projectionDocument = JsonDocument.Parse(projectionBytes);
        var packet = packetDocument.RootElement;
        var source = sourceDocument.RootElement;
        var projection = projectionDocument.RootElement;
        var packetHash = Hash(packetBytes);
        if (packet.GetProperty("Format").GetString() != "lotss-native-grouped-explosion-context-1" ||
            !packet.GetProperty("AssistedNativeComponent").GetBoolean() || packet.GetProperty("EarnedCampaignCheckpoint").GetBoolean() ||
            packet.GetProperty("Actor").GetInt32() != 14 || packet.GetProperty("Action").GetInt32() != 28 ||
            !packet.GetProperty("EnemyCast").GetBoolean() || packet.GetProperty("OriginalCpuExecuted").GetBoolean() ||
            source.GetProperty("Format").GetString() != "lotss-grouped-explosion-source-1" ||
            !source.GetProperty("Passed").GetBoolean() || source.GetProperty("NativeContextSha256").GetString() != packetHash ||
            source.GetProperty("SourceCases").GetInt32() != 2 || source.GetProperty("DeterministicRepeats").GetInt32() != 2 ||
            source.GetProperty("Failures").GetArrayLength() != 0 || source.GetProperty("NativeLibraryCalls").GetInt32() != 0 ||
            source.GetProperty("OriginalCpuExecuted").GetBoolean() || !source.GetProperty("DamageRulesExecuted").GetBoolean() ||
            source.GetProperty("OriginalImmediateCalculationCountPerContact").GetInt32() != 1 ||
            source.GetProperty("SourceSide14C2").GetInt32() != 1 || source.GetProperty("SceneRequiredPhase").GetInt32() != 4 ||
            source.GetProperty("FirstFlow14C7").GetInt32() != 0x44 || source.GetProperty("LaterFlow14C7").GetInt32() != 0x54 ||
            source.GetProperty("OrdinaryTier5Queued").GetBoolean() ||
            source.GetProperty("ReferenceAssemblySha256").GetString() != "1B2380B964A501BFA0EA66998CB21C6A027E1B76B3237AE276F4CBB375E2F953" ||
            source.GetProperty("ReferenceCoreSha256").GetString() != "533A1603FFBC8D9FFA25893B980EDA6D56A55D03095100ED99F4EADBB5587D85" ||
            source.GetProperty("ReferenceSha256").GetString() != "F5226E5174E8EEE85FF4700A99BE8E35759F41419C97295C73DD33B3CD16010C" ||
            source.GetProperty("CommonSha256").GetString() != "EA4D08995D8B584FCB6D551BAF631A91E6A7EFA5EAD865F8BD6A12285A44ACEC" ||
            Hash(projectionBytes) != "CF087D15FA7CF16F06456F1ED4F60FD7989C0F4F11BE86396CADF10F241B997C" ||
            projection.GetProperty("Format").GetString() != "lotss-grouped-explosion-component-projection-1" ||
            !projection.GetProperty("Passed").GetBoolean() || projection.GetProperty("CompletedContacts").GetInt32() != 2 ||
            projection.GetProperty("RequestedContacts").GetInt32() != 2 || projection.GetProperty("NativePacketSha256").GetString() != packetHash ||
            projection.GetProperty("ReferenceSha256").GetString() != source.GetProperty("ReferenceSha256").GetString())
            throw new InvalidDataException("Expected the qualified independent and typed two-contact Nappa projections.");
        foreach (var prefix in new[] { "NativeCheckpoint", "AfterCheckpoint" })
        {
            var expected = packet.GetProperty(prefix + "Sha256").GetString();
            if (Hash(File.ReadAllBytes(Path.GetFullPath(packet.GetProperty(prefix).GetString()!))) != expected ||
                source.GetProperty(prefix + "Sha256").GetString() != expected)
                throw new InvalidDataException("The actual grouped public-order checkpoint changed.");
        }

        using var parent = new PcContent(previous);
        var data = parent.Data;
        var bank = data.BattleArtwork?.Skills ?? throw new InvalidDataException("Missing native skill bank.");
        if (bank.BinaryBank is null || bank.PaletteBank is null || bank.PaletteAnimations is null || data.ImageMasks is null)
            throw new InvalidDataException("Expected the packed native palette and animation parent.");
        var fixtureIdentity = packet.GetProperty("ContentIdentity").GetString();
        if (fixtureIdentity != parent.Identity && !data.PreviousContentIdentities.Contains(fixtureIdentity))
            throw new InvalidDataException("The actual fixture does not belong to the additive parent ancestry.");
        var oldClips = bank.Clips;
        var oldTracks = bank.Tracks;
        var oldImages = data.Images.ToArray();
        var clips = oldClips.ToList();
        var added = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        var known = data.Images.ToDictionary(image => image.Id, StringComparer.Ordinal);
        foreach (var texture in projection.GetProperty("Textures").EnumerateArray())
        {
            var id = texture.GetProperty("Id").GetString()!;
            if (!id.StartsWith("probe/grouped-explosion/", StringComparison.Ordinal))
                throw new InvalidDataException("Unexpected component texture identity.");
            var pixels = File.ReadAllBytes(ComponentFile(texture.GetProperty("Entry").GetString()!));
            var width = texture.GetProperty("Width").GetInt32();
            var height = texture.GetProperty("Height").GetInt32();
            byte[]? priority = null;
            if (texture.GetProperty("PriorityEntry").ValueKind != JsonValueKind.Null)
            {
                priority = File.ReadAllBytes(ComponentFile(texture.GetProperty("PriorityEntry").GetString()!));
                if (Hash(priority) != texture.GetProperty("PrioritySha256").GetString() || priority.Length != checked(width * height))
                    throw new InvalidDataException("A qualified component depth mask changed.");
            }
            if (Hash(pixels) != texture.GetProperty("Sha256").GetString() || pixels.Length != checked(width * height * 4) ||
                texture.GetProperty("OriginX").GetInt32() != 0 || texture.GetProperty("OriginY").GetInt32() != 0)
                throw new InvalidDataException("A qualified component texture changed.");
            if (known.TryGetValue(id, out var existing))
            {
                if (existing.Width != width || existing.Height != height || existing.OriginX != 0 || existing.OriginY != 0 ||
                    existing.Columns is not null || existing.Sha256 != Hash(pixels) ||
                    !((existing.Priority is null && priority is null) || existing.Priority is not null && priority is not null && existing.Priority.SequenceEqual(priority)))
                    throw new InvalidDataException("A retained image identity has different qualified pixels or depth.");
                continue;
            }
            var entry = "images/" + id + ".rgba";
            var image = new PcImage(id, entry, width, height, 0, 0, Hash(pixels), priority);
            data.Images.Add(image);
            known.Add(id, image);
            added.Add(entry, pixels);
        }

        var actualContacts = packet.GetProperty("GroupedContacts").EnumerateArray().ToArray();
        var projectedContacts = projection.GetProperty("Cases").EnumerateArray().ToArray();
        var sourceContacts = source.GetProperty("Cases").EnumerateArray().ToArray();
        if (actualContacts.Length != 2 || projectedContacts.Length != 2 || sourceContacts.Length != 2)
            throw new InvalidDataException("The qualified contact set changed.");
        var contexts = new List<object>();
        var comparisons = new List<object>();
        for (var ordinal = 0; ordinal < 2; ordinal++)
        {
            var actual = actualContacts[ordinal].GetProperty("NormalizedContext");
            var projected = projectedContacts[ordinal];
            var independent = sourceContacts[ordinal];
            if (actual.GetProperty("GroupOrdinal").GetInt32() != ordinal || actual.GetProperty("GroupCount").GetInt32() != 2 ||
                projected.GetProperty("GroupOrdinal").GetInt32() != ordinal || independent.GetProperty("GroupOrdinal").GetInt32() != ordinal ||
                !Same(actual, projected.GetProperty("NormalizedContext")))
                throw new InvalidDataException("The actual first/later contact identity changed.");
            foreach (var field in actual.EnumerateObject())
                if (!independent.GetProperty("NormalizedContext").TryGetProperty(field.Name, out var observed) || !Same(field.Value, observed))
                    throw new InvalidDataException("The independent source used different contact records or clocks.");
            var clipBytes = File.ReadAllBytes(ComponentFile(projected.GetProperty("Clip").GetString()!));
            var evidenceBytes = File.ReadAllBytes(ComponentFile(projected.GetProperty("Evidence").GetString()!));
            if (Hash(clipBytes) != projected.GetProperty("ClipSha256").GetString() ||
                Hash(evidenceBytes) != projected.GetProperty("EvidenceSha256").GetString())
                throw new InvalidDataException("A qualified native component clip or evidence file changed.");
            var clip = JsonSerializer.Deserialize<PcSkillClip>(clipBytes) ?? throw new InvalidDataException("Missing projected clip.");
            var evidence = JsonSerializer.Deserialize<PcResolvedSkillComponentReference.Evidence>(evidenceBytes)
                ?? throw new InvalidDataException("Missing projected evidence.");
            var rgbaEqual = Equal(evidence.SourceFrameHashes, independent.GetProperty("FrameHashes"));
            var geometryEqual = Equal(evidence.DrawGeometryPaletteHashes, independent.GetProperty("DrawGeometryPaletteHashes"));
            var motionEqual = Equal(clip.Motion.Frames, independent.GetProperty("MotionFields"));
            var cuesEqual = Equal(clip.Motion.Cues, independent.GetProperty("Sounds"));
            if (!rgbaEqual || !geometryEqual || !motionEqual || !cuesEqual ||
                evidence.Frames != independent.GetProperty("Frames").GetInt32() || evidence.Frames != clip.Motion.Frames.Length ||
                evidence.CompleteActorSpritesBaked != 0 || evidence.CompleteArenaImagesBaked != 0 ||
                !independent.GetProperty("OriginalImmediateResultMatchesNativeTrace").GetBoolean() ||
                independent.GetProperty("OriginalImmediateCalculationCount").GetInt32() != 1 ||
                !independent.GetProperty("CompleteOam").GetBoolean() || !independent.GetProperty("OpaqueSourceArena").GetBoolean())
                throw new InvalidDataException("Native components differ from the pinned full independent source projection.");
            int Read(string key) => actual.GetProperty(key).GetInt32();
            var hits = Read("RawHits");
            var rank = Read("RawRank");
            var modifier = Read("EffectiveModifier");
            var player = Read("SelectedPlayerIndex");
            var result = hits == 0 ? 0 : 1 + Math.Min(3, rank);
            var nativeClip = clips.Count;
            clips.Add(clip);
            var enemy = actual.GetProperty("Enemies").EnumerateArray()
                .Single(row => row.GetProperty("Index").GetInt32() == Read("SelectedEnemyIndex"));
            contexts.Add(new
            {
                GroupOrdinal = ordinal, GroupCount = 2, Actor = 14, Target = Read("Recipient"), Action = 28,
                Enemy = true, Air = false, Flags = 0, Map = 5, Encounter = 20, BackgroundIndex = Read("BackgroundIndex"),
                PlayerIndex = player, EnemyIndex = Read("SelectedEnemyIndex"), Formation = enemy.GetProperty("Formation").GetInt32(),
                Result = result, NativeClip = nativeClip, Frames = evidence.Frames,
                SourceClock4F = Read("SourceClock4F"), SourceClock51 = Read("SourceClock51"),
                RawHits = hits, Rank = rank, Modifier = modifier, RawDamage = Read("RawDamage"), Latch = Read("Latch"), Staged = Read("Staged"),
                Flow14C7 = Read("SourceFlow14C7"), FiniteCueKey = PcBattleAudioPlayback.Key(clip.Motion)
            });
            comparisons.Add(new { GroupOrdinal = ordinal, Passed = true, Frames = evidence.Frames,
                SourceRgbaEqual = rgbaEqual, CompleteDrawStateEqual = geometryEqual, MotionFieldsEqual = motionEqual, CuesEqual = cuesEqual });
        }

        bank.Clips = clips.ToArray();
        if (!bank.Tracks.SequenceEqual(oldTracks))
            throw new InvalidDataException("An existing owner track changed during unused clip conversion.");
        data.PreviousContentIdentities = data.PreviousContentIdentities.Append(parent.Identity).Distinct(StringComparer.Ordinal).ToArray();
        using var original = ZipFile.OpenRead(previous);
        byte[] ReadEntry(string entry)
        {
            using var input = (original.GetEntry(entry) ?? throw new InvalidDataException("Missing retained native archive entry.")).Open();
            using var buffer = new MemoryStream();
            input.CopyTo(buffer);
            return buffer.ToArray();
        }
        var nativeBytes = PcSkillBankCodec.Write(bank.Clips, data.Images);
        using (var prior = original.GetEntry(PcSkillBankCodec.Entry)!.Open())
        {
            var header = new byte[18];
            prior.ReadExactly(header);
            var buffer = new byte[64 * 1024];
            var position = 18;
            int count;
            while ((count = prior.Read(buffer)) != 0)
            {
                if (position > nativeBytes.Length - count || !buffer.AsSpan(0, count).SequenceEqual(nativeBytes.AsSpan(position, count)))
                    throw new InvalidDataException("A retained native animation payload changed.");
                position += count;
            }
        }
        bank.BinaryBank = new(PcSkillBankCodec.Entry, Hash(nativeBytes), bank.Clips.Length,
            bank.Clips.Select(clip => new PcSkillAudioClock(clip.Motion.Frames.Length, clip.Motion.Cues)).ToArray());
        var masks = PcImageMaskCodec.Write(data.Images);
        var maskAsset = new PcImageMaskBankAsset(PcImageMaskCodec.Entry, Hash(masks), data.Images.Count);
        var decodedMasks = PcImageMaskCodec.Read(masks, maskAsset,
            data.Images.Select(image => image with { Priority = null, Columns = null }).ToArray());
        bool SameMask(byte[]? before, byte[]? after)
            => before is null ? after is null : after is not null && before.AsSpan().SequenceEqual(after);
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
        string PalettePayloadHash(byte[] bytes)
        {
            using var digest = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            digest.AppendData(bytes.AsSpan(0, 14));
            digest.AppendData(bytes.AsSpan(18));
            return Convert.ToHexString(digest.GetHashAndReset());
        }
        var retainedPaletteHash = PalettePayloadHash(paletteBytes);
        BinaryPrimitives.WriteInt32LittleEndian(paletteBytes.AsSpan(14, 4), data.Images.Count);
        if (retainedPaletteHash != PalettePayloadHash(paletteBytes))
            throw new InvalidDataException("A retained palette record changed.");
        bank.PaletteBank = oldPaletteAsset with { CatalogueCount = data.Images.Count, Sha256 = Hash(paletteBytes) };

        var partial = destination + ".partial";
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        File.Copy(previous, partial);
        using (var output = ZipFile.Open(partial, ZipArchiveMode.Update))
        {
            void Replace(string entry, byte[] bytes)
            {
                output.GetEntry(entry)?.Delete();
                using var stream = output.CreateEntry(entry, CompressionLevel.Fastest).Open();
                stream.Write(bytes);
            }
            foreach (var (entry, pixels) in added)
            {
                if (output.GetEntry(entry) is not null) throw new InvalidDataException("A new component entry replaces a retained image.");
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
        // Exercise actual archive admission, palette hydration and all existing
        // game-data validators before exposing the fresh destination.
        using (var verified = new PcContent(partial))
        {
            var saved = verified.Data.BattleArtwork!.Skills!;
            if (!saved.Tracks.SequenceEqual(bank.Tracks) || saved.Clips.Length != oldClips.Length + 2 ||
                saved.PaletteBank != bank.PaletteBank || verified.Data.Images.Count != data.Images.Count)
                throw new InvalidDataException("The additive grouped archive changed its published ownership.");
        }
        File.Move(partial, destination);
        File.WriteAllText(reportPath, JsonSerializer.Serialize(new
        {
            Format = "lotss-grouped-explosion-archive-1", Passed = true,
            ParentSha256 = FileHash(previous), ContentSha256 = FileHash(destination),
            NativeContext = Path.GetFullPath(nativePacket), NativeContextSha256 = packetHash,
            SourceProof = Path.GetFullPath(independentProof), SourceProofSha256 = Hash(sourceBytes),
            Projection = ComponentFile("projection.json"), ProjectionSha256 = Hash(projectionBytes),
            OldClips = oldClips.Length, NewClips = 2, OldTracks = oldTracks.Length, NewTracks = 0,
            OldImages = oldImages.Length, NewImages = added.Count, SourceComparisons = comparisons, Contexts = contexts,
            OldAnimationPayloadPreserved = true, ExistingOwnerTracksPreserved = true, ExistingMasksPreserved = true,
            ExistingPalettePayloadPreserved = true, ExistingPalettePayloadSha256 = retainedPaletteHash,
            PackedPaletteCatalogueCountUpdated = true, PackedPaletteRowsAdded = 0,
            SourceRendersRun = 0, WaveformsRendered = 0, OriginalCpuExecuted = false,
            CompleteActorSpritesBaked = 0, CompleteArenaImagesBaked = 0,
            NativeRasterAcceptancePending = true, FiniteAudioAcceptancePending = true,
            RuntimeOwnerConnected = false, ActualTracksAdded = 0, IndexedClockPlanPending = true,
            AssistedNativeComponent = true, EarnedCampaignCheckpoint = false, CampaignComplete = false
        }, new JsonSerializerOptions { WriteIndented = true }));
    }
}
