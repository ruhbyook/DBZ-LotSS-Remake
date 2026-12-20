using System.Buffers.Binary;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

public static class PcPsychoBeamIndexedPublisher
{
    public static void Upgrade(string previous, string componentPublication, string indexedDirectory, string expectedIndexedSha256,
        string clockSourceProof, string expectedClockProofSha256, string clockDomainProof, string destination)
    {
        var reportPath = destination + ".psycho-beam-indexed.json";
        if (File.Exists(destination) || File.Exists(destination + ".partial") || File.Exists(reportPath))
            throw new IOException("Choose fresh indexed Psycho outputs.");
        string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));
        string FileHash(string path)
        {
            using var input = File.OpenRead(path);
            return Convert.ToHexString(SHA256.HashData(input));
        }
        var indexedRoot = Path.GetFullPath(indexedDirectory);
        string IndexedFile(string relative)
        {
            if (Path.IsPathRooted(relative)) throw new InvalidDataException("Expected a relative indexed component entry.");
            var full = Path.GetFullPath(Path.Combine(indexedRoot, relative));
            var within = Path.GetRelativePath(indexedRoot, full);
            if (within == ".." || within.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal))
                throw new InvalidDataException("An indexed entry escapes its qualified directory.");
            return full;
        }
        var clockBytes = File.ReadAllBytes(clockSourceProof);
        var clockHash = Hash(clockBytes);
        var domainBytes = File.ReadAllBytes(clockDomainProof);
        if (Hash(domainBytes) != "ECF452D9F8F3B00AC29B47B9E6E65FC2AFFE8AC5F8A3EC8D169C6882331662F5")
            throw new InvalidDataException("The independently reviewed Psycho clock domain changed.");
        using var domainDocument = JsonDocument.Parse(domainBytes);
        var domain = domainDocument.RootElement;
        if (domain.GetProperty("Format").GetString() != "lotss-psycho-beam-clock-domain-1" ||
            !domain.GetProperty("Passed").GetBoolean() ||
            domain.GetProperty("OriginalCpuExecuted").GetBoolean() || domain.GetProperty("NativeLibraryCalls").GetInt32() != 0 ||
            domain.GetProperty("Word51HandlerE7FFReached").GetBoolean() ||
            domain.GetProperty("Byte51HandlerE9A2Reached").GetBoolean() ||
            !domain.GetProperty("AllCameraFlagsAndC0Zero").GetBoolean() ||
            !domain.GetProperty("AllBodyPaletteKindsZero").GetBoolean() ||
            domain.GetProperty("AuxiliaryLaneReached").GetBoolean() ||
            !domain.GetProperty("ProjectionMotionCuesAndCommandsEqual").GetBoolean() ||
            !domain.GetProperty("FourFOnlyFullRgbaBodyBackgroundEffectsEqual").GetBoolean() ||
            domain.GetProperty("EncodedGeometryPhases").GetInt32() != 8 ||
            domain.GetProperty("EncodedPalettePhases").GetInt32() != 256 ||
            domain.GetProperty("CueParitySplitRequired").GetBoolean())
            throw new InvalidDataException("The two-profile clock domain does not admit this indexed table.");
        foreach (var input in domain.GetProperty("Inputs").EnumerateArray())
            if (FileHash(input.GetProperty("Path").GetString()!) != input.GetProperty("Sha256").GetString())
                throw new InvalidDataException("A clock-domain source or primary input changed.");
        if (!domain.GetProperty("Inputs").EnumerateArray().Any(input =>
            input.GetProperty("Sha256").GetString() == clockHash))
            throw new InvalidDataException("The reviewed clock domain belongs to another witness report.");

        var publicationBytes = File.ReadAllBytes(componentPublication);
        var indexedBytes = File.ReadAllBytes(IndexedFile("palette-projection.json"));
        if (!Hash(indexedBytes).Equals(expectedIndexedSha256, StringComparison.OrdinalIgnoreCase) ||
            !clockHash.Equals(expectedClockProofSha256, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("An explicitly qualified indexed or independent clock proof changed.");
        using var publicationDocument = JsonDocument.Parse(publicationBytes);
        using var indexedDocument = JsonDocument.Parse(indexedBytes);
        using var clockDocument = JsonDocument.Parse(clockBytes);
        var publication = publicationDocument.RootElement;
        var indexed = indexedDocument.RootElement;
        var clocks = clockDocument.RootElement;
        var packetHash = indexed.GetProperty("NativeContextSha256").GetString();
        if (!publication.GetProperty("Passed").GetBoolean() ||
            publication.GetProperty("Format").GetString() != "lotss-psycho-beam-components-1" ||
            publication.GetProperty("ContentSha256").GetString() != FileHash(previous) ||
            publication.GetProperty("ContentSha256").GetString() != "05F04DEA9750EF2A93B354A2CE5FFC1F9F794DC6460B545E34BC58A555DA800A" ||
            publication.GetProperty("SourceProofSha256").GetString() != "7A08A14E1EB47630DD18A0DDDD4D79D8A7C7AC8CA77DBC97F8B4F5E2056A07AC" ||
            publication.GetProperty("ActualTracksAdded").GetInt32() != 0 ||
            !publication.GetProperty("OldAnimationPayloadPreserved").GetBoolean() ||
            !publication.GetProperty("ExistingPalettePayloadPreserved").GetBoolean() ||
            publication.GetProperty("NativeContextSha256").GetString() != packetHash ||
            packetHash != "38E26599B3746DF61637E5BD92CD97E36D1DE678D2FB661AD447446C85303D7D" ||
            !indexed.GetProperty("Passed").GetBoolean() ||
            indexed.GetProperty("Format").GetString() != "lotss-psycho-beam-indexed-projection-1" ||
            indexed.GetProperty("CompletedGeometryProjections").GetInt32() != 16 ||
            indexed.GetProperty("CompletedLocalClips").GetInt32() != 2 || !indexed.GetProperty("LocalClipIndices").GetBoolean() ||
            indexed.GetProperty("SourceProofSha256").GetString() != publication.GetProperty("SourceProofSha256").GetString() ||
            !clocks.GetProperty("Passed").GetBoolean() ||
            clocks.GetProperty("Format").GetString() != "lotss-selected-psycho-beam-clock-source-1" ||
            !clocks.GetProperty("ScopeClockOnly").GetBoolean() || clocks.GetProperty("NativePacketModified").GetBoolean() ||
            clocks.GetProperty("NativeContextSha256").GetString() != packetHash ||
            clocks.GetProperty("SourceCases").GetInt32() != 10 || clocks.GetProperty("DeterministicRepeats").GetInt32() != 10 ||
            clocks.GetProperty("Failures").GetArrayLength() != 0 || clocks.GetProperty("NativeLibraryCalls").GetInt32() != 0 ||
            clocks.GetProperty("OriginalCpuExecuted").GetBoolean() ||
            clocks.GetProperty("RetainedActualProof").GetProperty("Sha256").GetString() != indexed.GetProperty("SourceProofSha256").GetString())
            throw new InvalidDataException("Expected the qualified unused components, indexed table and independent clock witnesses.");
        var packetPath = indexed.GetProperty("NativeContext").GetString()!;
        var actualSourcePath = indexed.GetProperty("SourceProof").GetString()!;
        if (FileHash(packetPath) != packetHash || FileHash(actualSourcePath) != indexed.GetProperty("SourceProofSha256").GetString())
            throw new InvalidDataException("A retained actual packet or source anchor changed.");
        using var packetDocument = JsonDocument.Parse(File.ReadAllBytes(packetPath));
        using var actualSourceDocument = JsonDocument.Parse(File.ReadAllBytes(actualSourcePath));
        var packet = packetDocument.RootElement;
        foreach (var prefix in new[] { "NativeCheckpoint", "AfterCheckpoint" })
            if (FileHash(Path.GetFullPath(packet.GetProperty(prefix).GetString()!)) != packet.GetProperty(prefix + "Sha256").GetString())
                throw new InvalidDataException("An actual public-order checkpoint changed.");
        var indexedDataPath = IndexedFile(indexed.GetProperty("Data").GetString()!);
        if (FileHash(indexedDataPath) != indexed.GetProperty("DataSha256").GetString())
            throw new InvalidDataException("The standalone indexed palette data changed.");
        PcSkillPaletteData incoming;
        using (var input = File.OpenRead(indexedDataPath))
            incoming = JsonSerializer.Deserialize<PcSkillPaletteData>(input) ?? throw new InvalidDataException("Missing indexed data.");
        if (incoming.Clips.Length != 2 || !incoming.Clips.Select(clip => clip.Clip).Order().SequenceEqual(new[] { 0, 1 }) ||
            incoming.Palettes.Any(row => row.Length != 512) || incoming.Palettes.Length != indexed.GetProperty("PaletteRows").GetInt32())
            throw new InvalidDataException("The local indexed palette domain changed.");

        using var parent = new PcContent(previous);
        var data = parent.Data;
        var bank = data.BattleArtwork?.Skills ?? throw new InvalidDataException("Missing native skill bank.");
        var oldPaletteData = bank.PaletteAnimations ?? throw new InvalidDataException("Missing hydrated indexed data.");
        var oldPaletteAsset = bank.PaletteBank ?? throw new InvalidDataException("Expected the retained packed palette bank.");
        var oldImages = data.Images.ToArray();
        var oldTracks = bank.Tracks;
        var oldClips = bank.Clips;
        if (bank.BinaryBank is null || data.ImageMasks is null || bank.Tracks.Any(track => track.Scene == 21 && track.Action == 49))
            throw new InvalidDataException("Expected the unused-component parent before Psycho indexed tracks.");
        var publicationContexts = publication.GetProperty("Contexts").EnumerateArray().ToArray();
        if (publicationContexts.Length != 2 ||
            !publicationContexts.Select(row => row.GetProperty("Hits").GetInt32()).Order().SequenceEqual(new[] { 0, 1 }) ||
            indexed.GetProperty("Contexts").GetArrayLength() != 2 ||
            !indexed.GetProperty("Contexts").EnumerateArray().All(row => publicationContexts.Any(binding =>
                binding.GetProperty("Hits").GetInt32() == row.GetProperty("Hits").GetInt32() &&
                binding.GetProperty("NativeClip").GetInt32() == row.GetProperty("NativeClip").GetInt32())))
            throw new InvalidDataException("The qualified component mapping changed.");

        var pixelsByIncomingId = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        var priorityByIncomingId = new Dictionary<string, byte[]?>(StringComparer.Ordinal);
        var textureRows = indexed.GetProperty("Textures").EnumerateArray().ToDictionary(row => row.GetProperty("Id").GetString()!, StringComparer.Ordinal);
        var incomingImages = incoming.Images.ToDictionary(image => image.Image, StringComparer.Ordinal);
        if (textureRows.Count != incomingImages.Count) throw new InvalidDataException("Indexed image descriptors differ from their payload set.");
        foreach (var (id, row) in textureRows)
        {
            var pixels = File.ReadAllBytes(IndexedFile(row.GetProperty("Entry").GetString()!));
            var indices = File.ReadAllBytes(IndexedFile(row.GetProperty("IndicesEntry").GetString()!));
            var width = row.GetProperty("Width").GetInt32();
            var height = row.GetProperty("Height").GetInt32();
            byte[]? priority = null;
            if (row.GetProperty("PriorityEntry").ValueKind != JsonValueKind.Null)
            {
                priority = File.ReadAllBytes(IndexedFile(row.GetProperty("PriorityEntry").GetString()!));
                if (Hash(priority) != row.GetProperty("PrioritySha256").GetString() || priority.Length != checked(width * height))
                    throw new InvalidDataException("An indexed image depth mask changed.");
            }
            if (Hash(pixels) != row.GetProperty("Sha256").GetString() || pixels.Length != checked(width * height * 4) ||
                Hash(indices) != row.GetProperty("IndicesSha256").GetString() || indices.Length != width * height ||
                !indices.SequenceEqual(incomingImages[id].Indices))
                throw new InvalidDataException("An indexed RGBA image or exact CGRAM index mask changed.");
            pixelsByIncomingId.Add(id, pixels);
            priorityByIncomingId.Add(id, priority);
        }

        // Compare every referenced nonbody color against independently captured
        // CGRAM. Unused RAM mirrors never stand in for visible color evidence.
        var opaqueIndices = incoming.Images.ToDictionary(image => image.Image, image =>
            Enumerable.Range(0, image.Indices.Length).Where(pixel => pixelsByIncomingId[image.Image][pixel * 4 + 3] != 0)
                .Select(pixel => image.Indices[pixel]).Distinct().ToArray(), StringComparer.Ordinal);
        var clockComparisons = new List<object>();
        var witnessRows = actualSourceDocument.RootElement.GetProperty("Cases").EnumerateArray()
            .Concat(clocks.GetProperty("Cases").EnumerateArray()).ToArray();
        var seenClockRows = new HashSet<(int Hits, int Clock4F, int Clock51)>();
        foreach (var witness in witnessRows)
        {
            var hits = witness.GetProperty("Hits").GetInt32();
            var clock4F = witness.GetProperty("SourceClock4F").GetInt32();
            var clock51 = witness.GetProperty("SourceClock51").GetInt32();
            if (!seenClockRows.Add((hits, clock4F, clock51))) throw new InvalidDataException("Duplicate independent clock witness.");
            var phase = incoming.Clips.Single(clip => clip.Clip == hits).Phases.Single(item => item.Phase == (clock4F & 7));
            var expectedMotion = witness.GetProperty("MotionFields").Deserialize<PcMotionFrame[]>()!;
            var expectedCues = witness.GetProperty("Sounds").Deserialize<PcMotionCue[]>()!;
            var nativeClip = publicationContexts.Single(context => context.GetProperty("Hits").GetInt32() == hits)
                .GetProperty("NativeClip").GetInt32();
            if (!phase.Motion.SequenceEqual(expectedMotion) || !bank.Clips[nativeClip].Motion.Cues.SequenceEqual(expectedCues) ||
                phase.Frames.Length != witness.GetProperty("Frames").GetInt32())
                throw new InvalidDataException("An independent clock witness changed source geometry or finite cues.");
            var draws = witness.GetProperty("DrawComponents").EnumerateArray().ToArray();
            if (draws.Length != phase.Frames.Length) throw new InvalidDataException("Incomplete independent clock palette captures.");
            long wordChecks = 0;
            for (var frame = 0; frame < phase.Frames.Length; frame++)
            {
                var plan = phase.Frames[frame];
                var cgram = draws[frame].GetProperty("Components").GetProperty("PaletteState").GetProperty("Cgram").GetBytesFromBase64();
                if (cgram.Length != 512) throw new InvalidDataException("Incomplete independent CGRAM row.");
                var expected = incoming.Palettes[plan.Palettes[clock51 & 255]];
                var used = new HashSet<byte>();
                foreach (var image in plan.Front.Concat(plan.Back).Select(sprite => sprite.Image).Distinct(StringComparer.Ordinal))
                    used.UnionWith(opaqueIndices[image]);
                if (plan.Background.Image is { } background) used.UnionWith(opaqueIndices[background]);
                if (plan.Background.Fill is not null) used.Add(0);
                foreach (var color in used)
                {
                    var at = color * 2;
                    if (((expected[at] | expected[at + 1] << 8) & 0x7FFF) != ((cgram[at] | cgram[at + 1] << 8) & 0x7FFF))
                        throw new InvalidDataException($"Independent visible color differs at profile{hits}/4F{clock4F}/51{clock51}/frame{frame}/color{color}.");
                    wordChecks++;
                }
            }
            clockComparisons.Add(new { Hits = hits, SourceClock4F = clock4F, SourceClock51 = clock51,
                Passed = true, Frames = phase.Frames.Length, MotionEqual = true, CuesEqual = true, ReferencedColorWordChecks = wordChecks });
        }
        if (clockComparisons.Count != 12) throw new InvalidDataException("Incomplete actual and independent clock witness coverage.");

        var images = oldPaletteData.Images.ToList();
        var paletteClips = oldPaletteData.Clips.ToList();
        var paletteRows = oldPaletteData.Palettes.ToList();
        var rowLookup = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var index = 0; index < paletteRows.Count; index++) rowLookup.TryAdd(Hash(paletteRows[index]), index);
        var mapping = new int[incoming.Palettes.Length];
        for (var index = 0; index < incoming.Palettes.Length; index++)
        {
            var row = incoming.Palettes[index];
            var key = Hash(row);
            if (!rowLookup.TryGetValue(key, out var global))
            {
                global = paletteRows.Count;
                paletteRows.Add(row);
                rowLookup.Add(key, global);
            }
            else if (!paletteRows[global].SequenceEqual(row)) throw new InvalidDataException("Palette hash collision.");
            mapping[index] = global;
        }
        var catalogue = data.Images.ToDictionary(image => image.Id, StringComparer.Ordinal);
        string ImageKey(PcImage image, byte[] indices)
            => $"{image.Width}/{image.Height}/{image.OriginX}/{image.OriginY}/{image.Sha256}/{(image.Priority is null ? "null" : Hash(image.Priority))}/{(image.Columns is null ? "null" : Hash(image.Columns))}/{Hash(indices)}";
        var imageLookup = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var image in oldPaletteData.Images) imageLookup.TryAdd(ImageKey(catalogue[image.Image], image.Indices), image.Image);
        var aliases = new Dictionary<string, string>(StringComparer.Ordinal);
        var added = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        foreach (var image in incoming.Images)
        {
            var descriptor = textureRows[image.Image];
            var pixels = pixelsByIncomingId[image.Image];
            var candidate = new PcImage(image.Image, "images/" + image.Image + ".rgba",
                descriptor.GetProperty("Width").GetInt32(), descriptor.GetProperty("Height").GetInt32(),
                0, 0, Hash(pixels), priorityByIncomingId[image.Image]);
            var key = ImageKey(candidate, image.Indices);
            if (imageLookup.TryGetValue(key, out var retained))
            {
                var retainedPixels = added.TryGetValue(catalogue[retained].Entry, out var newPixels) ? newPixels : parent.Pixels(retained);
                if (!retainedPixels.SequenceEqual(pixels) ||
                    !images.Single(item => item.Image == retained).Indices.SequenceEqual(image.Indices))
                    throw new InvalidDataException("Indexed image hash collision.");
                aliases.Add(image.Image, retained);
                continue;
            }
            if (catalogue.ContainsKey(image.Image)) throw new InvalidDataException("An indexed image identity has another existing owner.");
            data.Images.Add(candidate);
            catalogue.Add(candidate.Id, candidate);
            images.Add(image);
            added.Add(candidate.Entry, pixels);
            imageLookup.Add(key, image.Image);
            aliases.Add(image.Image, image.Image);
        }
        PcSkillPaletteFrame[] Remap(PcSkillPaletteFrame[] frames) => frames.Select(frame => frame with
        {
            Background = frame.Background with { Image = frame.Background.Image is { } image ? aliases[image] : null },
            Front = frame.Front.Select(sprite => sprite with { Image = aliases[sprite.Image] }).ToArray(),
            Back = frame.Back.Select(sprite => sprite with { Image = aliases[sprite.Image] }).ToArray(),
            Palettes = frame.Palettes.Select(index => mapping[index]).ToArray()
        }).ToArray();
        var contexts = new List<object>();
        var tracks = oldTracks.ToList();
        foreach (var item in incoming.Clips.OrderBy(clip => clip.Clip))
        {
            var row = publicationContexts.Single(context => context.GetProperty("Hits").GetInt32() == item.Clip);
            var nativeClip = row.GetProperty("NativeClip").GetInt32();
            if (oldPaletteData.HasClip(nativeClip) || item.Phases.Length != 8 ||
                !item.Phases.Select(phase => phase.Phase).Order().SequenceEqual(Enumerable.Range(0, 8)))
                throw new InvalidDataException("The new Psycho palette clip has conflicting ownership or missing phases.");
            paletteClips.Add(new PcSkillPaletteClip(nativeClip, Remap(item.Frames))
            {
                Phases = item.Phases.Select(phase => new PcSkillPalettePhase(phase.Phase, phase.Motion, Remap(phase.Frames))).ToArray()
            });
            var hits = row.GetProperty("Hits").GetInt32();
            var rank = row.GetProperty("Rank").GetInt32();
            var modifier = row.GetProperty("Modifier").GetInt32();
            if (hits != item.Clip || rank != 2 || modifier != (hits == 0 ? 1 : 0))
                throw new InvalidDataException("The Psycho profile-to-clip mapping changed.");
            var result = hits == 0 ? 0 : 3;
            tracks.Add(new PcSkillTrack(56, 49, true, false, 1, result, nativeClip)
                { Scene = 21, Context = 0, Target = null });
            contexts.Add(new
            {
                Actor = 56, Target = (int?)null, PlayerIdentity = 59, EnemyIdentity = 56,
                Action = 49, Enemy = true, Air = false, Flags = 1, Scene = 21, Context = 0, Result = result,
                Map = 24, Encounter = 86, BackgroundIndex = 0,
                Hits = hits, Rank = rank, Modifier = modifier, RawDamage = row.GetProperty("RawDamage").GetInt32(),
                Latch = row.GetProperty("Latch").GetInt32(), Staged = row.GetProperty("Staged").GetInt32(),
                SourceClock4F = row.GetProperty("SourceClock4F").GetInt32(), SourceClock51 = row.GetProperty("SourceClock51").GetInt32(),
                Flow14C7 = row.GetProperty("Flow14C7").GetInt32(),
                ActualObservedProfile = hits == 0, VisualResultProjection = hits != 0,
                NativeClip = nativeClip, Frames = item.Frames.Length, RequiredPhases = Enumerable.Range(0, 8).ToArray(),
                FiniteCueKey = PcBattleAudioPlayback.Key(bank.Clips[nativeClip].Motion)
            });
        }
        bank.PaletteAnimations = new PcSkillPaletteData { Images = images.ToArray(), Clips = paletteClips.ToArray(), Palettes = paletteRows.ToArray() };
        bank.Tracks = tracks.ToArray();
        foreach (var track in bank.Tracks.Skip(oldTracks.Length))
            if (!bank.PaletteAnimations.HasClip(track.Clip) ||
                !PcPsychoBeamContext.Valid(track.Actor, track.Target, track.Enemy, track.Air, track.Flags, track.Action, track.Result, track.Context) ||
                !PcSkillPaletteData.RequiredPhases(bank, track.Clip).SequenceEqual(Enumerable.Range(0, 8)))
                throw new InvalidDataException("The runtime does not admit both fully indexed Psycho owners.");
        data.PreviousContentIdentities = data.PreviousContentIdentities.Append(parent.Identity).Distinct(StringComparer.Ordinal).ToArray();

        using var original = ZipFile.OpenRead(previous);
        byte[] ReadEntry(string entry)
        {
            using var input = (original.GetEntry(entry) ?? throw new InvalidDataException("Missing retained native entry.")).Open();
            using var buffer = new MemoryStream();
            input.CopyTo(buffer);
            return buffer.ToArray();
        }
        var animation = ReadEntry(PcSkillBankCodec.Entry);
        if (Hash(animation) != bank.BinaryBank!.Sha256 || BinaryPrimitives.ReadInt32LittleEndian(animation.AsSpan(14, 4)) != oldImages.Length)
            throw new InvalidDataException("The existing SK1 catalogue changed.");
        string AnimationPayloadHash(byte[] bytes)
        {
            using var digest = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            digest.AppendData(bytes.AsSpan(0, 14));
            digest.AppendData(bytes.AsSpan(18));
            return Convert.ToHexString(digest.GetHashAndReset());
        }
        var animationPayloadHash = AnimationPayloadHash(animation);
        BinaryPrimitives.WriteInt32LittleEndian(animation.AsSpan(14, 4), data.Images.Count);
        if (AnimationPayloadHash(animation) != animationPayloadHash) throw new InvalidDataException("An existing SK1 clip changed.");
        bank.BinaryBank = bank.BinaryBank with { Sha256 = Hash(animation) };
        var masks = PcImageMaskCodec.Write(data.Images);
        data.ImageMasks = new(PcImageMaskCodec.Entry, Hash(masks), data.Images.Count);
        var paletteBytes = PcSkillPaletteBankCodec.Write(bank.PaletteAnimations, data.Images);
        bank.PaletteBank = new(PcSkillPaletteBankCodec.Entry, Hash(paletteBytes), data.Images.Count,
            images.Count, paletteClips.Count, paletteRows.Count);
        var partial = destination + ".partial";
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        File.Copy(previous, partial);
        using (var archive = ZipFile.Open(partial, ZipArchiveMode.Update))
        {
            void Replace(string entry, byte[] bytes)
            {
                archive.GetEntry(entry)?.Delete();
                using var stream = archive.CreateEntry(entry, CompressionLevel.Fastest).Open();
                stream.Write(bytes);
            }
            foreach (var (entry, pixels) in added)
            {
                if (archive.GetEntry(entry) is not null) throw new InvalidDataException("A new indexed image replaces an old entry.");
                Replace(entry, pixels);
            }
            Replace(PcSkillBankCodec.Entry, animation);
            Replace(PcImageMaskCodec.Entry, masks);
            Replace(PcSkillPaletteBankCodec.Entry, paletteBytes);
            var hydratedClips = bank.Clips;
            var hydratedImages = data.Images;
            var hydratedPalettes = bank.PaletteAnimations;
            try
            {
                bank.Clips = [];
                data.Images = hydratedImages.Select(image => image with { Priority = null, Columns = null }).ToList();
                bank.PaletteAnimations = null;
                archive.GetEntry("game.json")!.Delete();
                using var json = archive.CreateEntry("game.json", CompressionLevel.Fastest).Open();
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
            var decoded = verified.Data.BattleArtwork!.Skills!;
            if (!decoded.Tracks.SequenceEqual(bank.Tracks) || !decoded.Tracks.Take(oldTracks.Length).SequenceEqual(oldTracks) ||
                decoded.Clips.Length != oldClips.Length || decoded.PaletteBank != bank.PaletteBank)
                throw new InvalidDataException("The final archive changed existing or new motion ownership.");
            EqualRetainedPalettes(oldPaletteData, decoded.PaletteAnimations!);
            bool SameMask(byte[]? a, byte[]? b) => a is null ? b is null : b is not null && a.AsSpan().SequenceEqual(b);
            for (var index = 0; index < oldImages.Length; index++)
            {
                var before = oldImages[index];
                var after = verified.Data.Images[index];
                if ((before with { Priority = null, Columns = null }) != (after with { Priority = null, Columns = null }) ||
                    !SameMask(before.Priority, after.Priority) || !SameMask(before.Columns, after.Columns))
                    throw new InvalidDataException("A retained image descriptor or mask changed.");
            }
        }
        File.Move(partial, destination);
        File.WriteAllText(reportPath, JsonSerializer.Serialize(new
        {
            Format = "lotss-psycho-beam-indexed-archive-1", Passed = true,
            ParentSha256 = FileHash(previous), ContentSha256 = FileHash(destination),
            ComponentPublication = Path.GetFullPath(componentPublication), ComponentPublicationSha256 = Hash(publicationBytes),
            IndexedProjection = IndexedFile("palette-projection.json"), IndexedProjectionSha256 = Hash(indexedBytes),
            IndexedDataSha256 = indexed.GetProperty("DataSha256").GetString(),
            NativeContext = packetPath, NativeContextSha256 = packetHash,
            SourceProof = actualSourcePath, SourceProofSha256 = indexed.GetProperty("SourceProofSha256").GetString(),
            ClockSourceProof = Path.GetFullPath(clockSourceProof), ClockSourceProofSha256 = clockHash,
            ClockDomainProof = Path.GetFullPath(clockDomainProof), ClockDomainProofSha256 = Hash(domainBytes),
            OldClips = oldClips.Length, NewClips = 0, OldTracks = oldTracks.Length, NewTracks = 2,
            OldImages = oldImages.Length, NewImages = added.Count,
            OldPaletteClips = oldPaletteData.Clips.Length, NewPaletteClips = 2,
            OldPaletteRows = oldPaletteData.Palettes.Length, NewPaletteRows = paletteRows.Count - oldPaletteData.Palettes.Length,
            OldIndexedImages = oldPaletteData.Images.Length, NewIndexedImages = images.Count - oldPaletteData.Images.Length,
            ExistingOwnerTracksPreserved = true, OldAnimationPayloadPreserved = true, AnimationPayloadSha256 = animationPayloadHash,
            ExistingPaletteMetadataPreserved = true, ExistingImageDescriptorsAndMasksPreserved = true,
            Contexts = contexts, IndependentClockComparisons = clockComparisons,
            SourceRendersRun = 0, WaveformsRendered = 0, OriginalCpuExecuted = false,
            NativeClockRasterAcceptancePending = true, PublicPlaybackAcceptancePending = true, FiniteAudioAcceptancePending = true,
            AssistedNativeComponent = true, EarnedCampaignCheckpoint = false, CampaignComplete = false
        }, new JsonSerializerOptions { WriteIndented = true }));
    }

    private static void EqualRetainedPalettes(PcSkillPaletteData before, PcSkillPaletteData after)
    {
        if (after.Images.Length < before.Images.Length || after.Clips.Length < before.Clips.Length || after.Palettes.Length < before.Palettes.Length)
            throw new InvalidDataException("Retained indexed metadata was removed.");
        for (var index = 0; index < before.Images.Length; index++)
            if (before.Images[index].Image != after.Images[index].Image || !before.Images[index].Indices.SequenceEqual(after.Images[index].Indices))
                throw new InvalidDataException("A retained indexed color mask changed.");
        for (var index = 0; index < before.Palettes.Length; index++)
            if (!before.Palettes[index].SequenceEqual(after.Palettes[index]))
                throw new InvalidDataException("A retained source palette row changed.");
        void Frames(PcSkillPaletteFrame[] a, PcSkillPaletteFrame[] b)
        {
            if (a.Length != b.Length) throw new InvalidDataException("A retained indexed frame count changed.");
            for (var frame = 0; frame < a.Length; frame++)
                if (a[frame].Background != b[frame].Background || a[frame].Body != b[frame].Body ||
                    !a[frame].Front.SequenceEqual(b[frame].Front) || !a[frame].Back.SequenceEqual(b[frame].Back) ||
                    !a[frame].Palettes.SequenceEqual(b[frame].Palettes))
                    throw new InvalidDataException("A retained indexed frame, body plan or palette reference changed.");
        }
        for (var index = 0; index < before.Clips.Length; index++)
        {
            var a = before.Clips[index];
            var b = after.Clips[index];
            if (a.Clip != b.Clip || a.Phases.Length != b.Phases.Length) throw new InvalidDataException("A retained indexed clip changed.");
            Frames(a.Frames, b.Frames);
            for (var phase = 0; phase < a.Phases.Length; phase++)
            {
                if (a.Phases[phase].Phase != b.Phases[phase].Phase || !a.Phases[phase].Motion.SequenceEqual(b.Phases[phase].Motion))
                    throw new InvalidDataException("A retained indexed geometry phase changed.");
                Frames(a.Phases[phase].Frames, b.Phases[phase].Frames);
            }
        }
    }
}
