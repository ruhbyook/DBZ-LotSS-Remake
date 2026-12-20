using System.Buffers.Binary;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

public static class PcGroupedExplosionIndexedPublisher
{
    public static void Upgrade(string previous, string componentPublication, string indexedDirectory,
        string clockSourceProof, string expectedClockProofSha256, string destination)
    {
        var reportPath = destination + ".grouped-explosion-indexed.json";
        if (File.Exists(destination) || File.Exists(destination + ".partial") || File.Exists(reportPath))
            throw new IOException("Choose fresh indexed grouped Explosion outputs.");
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
        var publicationBytes = File.ReadAllBytes(componentPublication);
        var indexedBytes = File.ReadAllBytes(IndexedFile("palette-projection.json"));
        var clockBytes = File.ReadAllBytes(clockSourceProof);
        if (Hash(indexedBytes) != "584A63F3A0CBC3853E07327CCEF64305226F761684DC03F293B1DFF12A2B8EBF" ||
            !Hash(clockBytes).Equals(expectedClockProofSha256, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("An explicitly qualified indexed or independent clock proof changed.");
        using var publicationDocument = JsonDocument.Parse(publicationBytes);
        using var indexedDocument = JsonDocument.Parse(indexedBytes);
        using var clockDocument = JsonDocument.Parse(clockBytes);
        var publication = publicationDocument.RootElement;
        var indexed = indexedDocument.RootElement;
        var clocks = clockDocument.RootElement;
        var packetHash = indexed.GetProperty("NativeContextSha256").GetString();
        if (!publication.GetProperty("Passed").GetBoolean() ||
            publication.GetProperty("Format").GetString() != "lotss-grouped-explosion-archive-1" ||
            publication.GetProperty("ContentSha256").GetString() != FileHash(previous) ||
            publication.GetProperty("ActualTracksAdded").GetInt32() != 0 ||
            !publication.GetProperty("OldAnimationPayloadPreserved").GetBoolean() ||
            !publication.GetProperty("ExistingPalettePayloadPreserved").GetBoolean() ||
            publication.GetProperty("NativeContextSha256").GetString() != packetHash ||
            packetHash != "264AE537AF43A7ED5C5BFEB314E1142CB465363CBB3DBB17CDD2EA678F213DDA" ||
            !indexed.GetProperty("Passed").GetBoolean() ||
            indexed.GetProperty("Format").GetString() != "lotss-grouped-explosion-indexed-projection-1" ||
            indexed.GetProperty("CompletedGeometryProjections").GetInt32() != 16 ||
            indexed.GetProperty("CompletedLocalClips").GetInt32() != 2 || !indexed.GetProperty("LocalClipIndices").GetBoolean() ||
            indexed.GetProperty("SourceProofSha256").GetString() != publication.GetProperty("SourceProofSha256").GetString() ||
            !clocks.GetProperty("Passed").GetBoolean() ||
            clocks.GetProperty("Format").GetString() != "lotss-grouped-explosion-clock-source-1" ||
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
        if (bank.BinaryBank is null || data.ImageMasks is null || bank.Tracks.Any(track => track.Scene == PcGroupedExplosionContext.Scene))
            throw new InvalidDataException("Expected the unused-component parent before grouped indexed tracks.");
        var publicationContexts = publication.GetProperty("Contexts").EnumerateArray().ToArray();
        if (publicationContexts.Length != 2) throw new InvalidDataException("The qualified component mapping changed.");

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
        var seenClockRows = new HashSet<(int Ordinal, int Clock4F, int Clock51)>();
        foreach (var witness in witnessRows)
        {
            var ordinal = witness.GetProperty("GroupOrdinal").GetInt32();
            var clock4F = witness.GetProperty("SourceClock4F").GetInt32();
            var clock51 = witness.GetProperty("SourceClock51").GetInt32();
            if (!seenClockRows.Add((ordinal, clock4F, clock51))) throw new InvalidDataException("Duplicate independent clock witness.");
            var phase = incoming.Clips.Single(clip => clip.Clip == ordinal).Phases.Single(item => item.Phase == (clock4F & 7));
            var expectedMotion = witness.GetProperty("MotionFields").Deserialize<PcMotionFrame[]>()!;
            var expectedCues = witness.GetProperty("Sounds").Deserialize<PcMotionCue[]>()!;
            var nativeClip = publicationContexts.Single(context => context.GetProperty("GroupOrdinal").GetInt32() == ordinal)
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
                        throw new InvalidDataException($"Independent visible color differs at contact{ordinal}/4F{clock4F}/51{clock51}/frame{frame}/color{color}.");
                    wordChecks++;
                }
            }
            clockComparisons.Add(new { GroupOrdinal = ordinal, SourceClock4F = clock4F, SourceClock51 = clock51,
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
            var row = publicationContexts.Single(context => context.GetProperty("GroupOrdinal").GetInt32() == item.Clip);
            var nativeClip = row.GetProperty("NativeClip").GetInt32();
            if (oldPaletteData.HasClip(nativeClip) || item.Phases.Length != 8 ||
                !item.Phases.Select(phase => phase.Phase).Order().SequenceEqual(Enumerable.Range(0, 8)))
                throw new InvalidDataException("The new grouped palette clip has conflicting ownership or missing phases.");
            paletteClips.Add(new PcSkillPaletteClip(nativeClip, Remap(item.Frames))
            {
                Phases = item.Phases.Select(phase => new PcSkillPalettePhase(phase.Phase, phase.Motion, Remap(phase.Frames))).ToArray()
            });
            var hits = row.GetProperty("RawHits").GetInt32();
            var rank = row.GetProperty("Rank").GetInt32();
            var modifier = row.GetProperty("Modifier").GetInt32();
            var ordinal = row.GetProperty("GroupOrdinal").GetInt32();
            var count = row.GetProperty("GroupCount").GetInt32();
            var player = row.GetProperty("PlayerIndex").GetInt32();
            var target = row.GetProperty("Target").GetInt32();
            var context = PcGroupedExplosionContext.Create(hits, rank, modifier, ordinal, count, player);
            var result = PcGroupedExplosionContext.Result(hits, rank);
            tracks.Add(new PcSkillTrack(14, 28, true, false, 0, result, nativeClip)
                { Scene = PcGroupedExplosionContext.Scene, Context = context, Target = target });
            contexts.Add(new { Actor = 14, Target = target, Action = 28, Enemy = true, Air = false, Flags = 0,
                GroupOrdinal = ordinal, GroupCount = count, PlayerIndex = player,
                EnemyIndex = row.GetProperty("EnemyIndex").GetInt32(), Formation = row.GetProperty("Formation").GetInt32(),
                Map = 5, Encounter = 20, BackgroundIndex = row.GetProperty("BackgroundIndex").GetInt32(),
                RawHits = hits, Rank = rank, Modifier = modifier, RawDamage = row.GetProperty("RawDamage").GetInt32(),
                Latch = row.GetProperty("Latch").GetInt32(), Staged = row.GetProperty("Staged").GetInt32(),
                SourceClock4F = row.GetProperty("SourceClock4F").GetInt32(), SourceClock51 = row.GetProperty("SourceClock51").GetInt32(),
                Flow14C7 = row.GetProperty("Flow14C7").GetInt32(), Context = context, Result = result,
                NativeClip = nativeClip, Frames = item.Frames.Length, RequiredPhases = Enumerable.Range(0, 8).ToArray(),
                FiniteCueKey = PcBattleAudioPlayback.Key(bank.Clips[nativeClip].Motion) });
        }
        bank.PaletteAnimations = new PcSkillPaletteData { Images = images.ToArray(), Clips = paletteClips.ToArray(), Palettes = paletteRows.ToArray() };
        bank.Tracks = tracks.ToArray();
        foreach (var track in bank.Tracks.Skip(oldTracks.Length))
            if (!bank.PaletteAnimations.HasClip(track.Clip) ||
                !PcGroupedExplosionContext.Valid(track.Actor, track.Target, track.Enemy, track.Air, track.Flags, track.Action, track.Result, track.Context) ||
                !PcSkillPaletteData.RequiredPhases(bank, track.Clip).SequenceEqual(Enumerable.Range(0, 8)))
                throw new InvalidDataException("The runtime does not admit this fully indexed, actual-target group owner.");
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
            Format = "lotss-grouped-explosion-indexed-archive-1", Passed = true,
            ParentSha256 = FileHash(previous), ContentSha256 = FileHash(destination),
            ComponentPublication = Path.GetFullPath(componentPublication), ComponentPublicationSha256 = Hash(publicationBytes),
            IndexedProjection = IndexedFile("palette-projection.json"), IndexedProjectionSha256 = Hash(indexedBytes),
            IndexedDataSha256 = indexed.GetProperty("DataSha256").GetString(),
            NativeContext = packetPath, NativeContextSha256 = packetHash,
            SourceProof = actualSourcePath, SourceProofSha256 = indexed.GetProperty("SourceProofSha256").GetString(),
            ClockSourceProof = Path.GetFullPath(clockSourceProof), ClockSourceProofSha256 = Hash(clockBytes),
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
