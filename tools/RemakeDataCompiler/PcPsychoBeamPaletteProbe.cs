using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

// Offline projection over the two unused, source-qualified Psycho clips.
public static class PcPsychoBeamPaletteProbe
{
    private const string PacketPin = "38E26599B3746DF61637E5BD92CD97E36D1DE678D2FB661AD447446C85303D7D";
    private const string SourcePin = "7A08A14E1EB47630DD18A0DDDD4D79D8A7C7AC8CA77DBC97F8B4F5E2056A07AC";
    private const string ParentPin = "05F04DEA9750EF2A93B354A2CE5FFC1F9F794DC6460B545E34BC58A555DA800A";

    public static void Run(string reference, string previous, string componentPublication,
        string independentProof, string expectedIndependentSha256, string destination)
    {
        var output = Path.GetFullPath(destination);
        if (Directory.Exists(output) || File.Exists(output))
            throw new IOException("Choose a fresh Psycho indexed projection directory.");
        static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));
        static string FileHash(string path)
        {
            using var stream = File.OpenRead(path);
            return Convert.ToHexString(SHA256.HashData(stream));
        }
        var publicationBytes = File.ReadAllBytes(componentPublication);
        var proofBytes = File.ReadAllBytes(independentProof);
        var rom = File.ReadAllBytes(reference);
        if (FileHash(previous) != ParentPin || Hash(proofBytes) != SourcePin ||
            !SourcePin.Equals(expectedIndependentSha256, StringComparison.OrdinalIgnoreCase) ||
            Hash(rom) != "F5226E5174E8EEE85FF4700A99BE8E35759F41419C97295C73DD33B3CD16010C")
            throw new InvalidDataException("The unused parent or independent source input changed.");
        using var publicationDocument = JsonDocument.Parse(publicationBytes);
        using var proofDocument = JsonDocument.Parse(proofBytes);
        var publication = publicationDocument.RootElement;
        var proof = proofDocument.RootElement;
        var nativePacket = publication.GetProperty("NativeContext").GetString()!;
        var packetBytes = File.ReadAllBytes(nativePacket);
        if (Hash(packetBytes) != PacketPin || !publication.GetProperty("Passed").GetBoolean() ||
            publication.GetProperty("Format").GetString() != "lotss-psycho-beam-components-1" ||
            publication.GetProperty("ContentSha256").GetString() != ParentPin ||
            publication.GetProperty("NativeContextSha256").GetString() != PacketPin ||
            publication.GetProperty("SourceProofSha256").GetString() != SourcePin ||
            publication.GetProperty("NewTracks").GetInt32() != 0 ||
            publication.GetProperty("RuntimeOwnerConnected").GetBoolean() ||
            !proof.GetProperty("Passed").GetBoolean() ||
            proof.GetProperty("Format").GetString() != "lotss-selected-psycho-beam-source-1" ||
            proof.GetProperty("NativeContextSha256").GetString() != PacketPin ||
            proof.GetProperty("SourceCases").GetInt32() != 2 ||
            proof.GetProperty("DeterministicRepeats").GetInt32() != 2 ||
            proof.GetProperty("NativeLibraryCalls").GetInt32() != 0 ||
            proof.GetProperty("OriginalCpuExecuted").GetBoolean())
            throw new InvalidDataException("Expected the two qualified unused Psycho component clips.");
        using var packetDocument = JsonDocument.Parse(packetBytes);
        var packet = packetDocument.RootElement;
        foreach (var prefix in new[] { "NativeCheckpoint", "AfterCheckpoint" })
            if (FileHash(packet.GetProperty(prefix).GetString()!) != packet.GetProperty(prefix + "Sha256").GetString())
                throw new InvalidDataException("The retained actual public contact changed.");
        var actual = proof.GetProperty("NormalizedContext");
        if (JsonSerializer.Serialize(actual) != JsonSerializer.Serialize(packet.GetProperty("NormalizedContext")))
            throw new InvalidDataException("The source anchor lost its immutable actual context.");

        using var parent = new PcContent(previous);
        var bank = parent.Data.BattleArtwork!.Skills!;
        var source = new OriginalEffectData(rom);
        var graphics = new OriginalBattleGraphics(rom);
        var options = new JsonSerializerOptions { WriteIndented = true };
        var palettes = new List<byte[]>();
        var paletteLookup = new Dictionary<string, int>(StringComparer.Ordinal);
        var indexedImages = new Dictionary<string, PcSkillPaletteImage>(StringComparer.Ordinal);
        var textures = new List<object>();
        var knownTextures = new HashSet<string>(StringComparer.Ordinal);
        var clips = new List<PcSkillPaletteClip>();
        var comparisons = new List<object>();
        var contexts = new List<object>();
        var actual4F = actual.GetProperty("SourceClock4F").GetInt32();
        var actual51 = actual.GetProperty("SourceClock51").GetInt32();
        var actualPhase = actual4F & 7;
        Directory.CreateDirectory(output);
        Directory.CreateDirectory(Path.Combine(output, "textures"));

        string Texture(byte[] pixels, int width, int height, byte[]? priority, byte[] indices)
        {
            if (indices.Length != checked(width * height) || pixels.Length != checked(indices.Length * 4) ||
                priority is not null && priority.Length != indices.Length)
                throw new InvalidDataException("Indexed component dimensions differ.");
            using var digest = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            digest.AppendData(Encoding.UTF8.GetBytes($"{width}/{height}/{priority is not null}/"));
            digest.AppendData(pixels);
            if (priority is not null) digest.AppendData(priority);
            digest.AppendData(indices);
            var key = Convert.ToHexString(digest.GetHashAndReset());
            var id = "probe/psycho-beam-indexed/" + key;
            if (knownTextures.Add(id))
            {
                var entry = "textures/" + key + ".rgba";
                var indexEntry = "textures/" + key + ".indices.bin";
                var priorityEntry = priority is null ? null : "textures/" + key + ".priority.bin";
                File.WriteAllBytes(Path.Combine(output, entry), pixels);
                File.WriteAllBytes(Path.Combine(output, indexEntry), indices);
                if (priorityEntry is not null) File.WriteAllBytes(Path.Combine(output, priorityEntry), priority!);
                textures.Add(new
                {
                    Id = id, Entry = entry, Width = width, Height = height, OriginX = 0, OriginY = 0,
                    Sha256 = Hash(pixels), IndicesEntry = indexEntry, IndicesSha256 = Hash(indices),
                    PriorityEntry = priorityEntry, PrioritySha256 = priority is null ? null : Hash(priority)
                });
            }
            return id;
        }
        void Write(string name, object value)
        {
            using var stream = File.Create(Path.Combine(output, name));
            JsonSerializer.Serialize(stream, value, value.GetType(), options);
        }
        void Report(bool passed, string? error, string? dataSha256) => Write("palette-projection.json", new
        {
            Format = "lotss-psycho-beam-indexed-projection-1", Passed = passed,
            Parent = Path.GetFullPath(previous), ParentSha256 = ParentPin,
            NativeContext = Path.GetFullPath(nativePacket), NativeContextSha256 = PacketPin,
            SourceProof = Path.GetFullPath(independentProof), SourceProofSha256 = SourcePin,
            ComponentPublication = Path.GetFullPath(componentPublication), ComponentPublicationSha256 = Hash(publicationBytes),
            ReferenceSha256 = Hash(rom), RequestedProfiles = 2, GeometryEntryPhases = 8, PaletteEntryPhases = 256,
            CompletedGeometryProjections = comparisons.Count, CompletedLocalClips = clips.Count,
            Data = dataSha256 is null ? null : "palette-data.json", DataSha256 = dataSha256,
            LocalClipIndices = true, Textures = textures, PaletteRows = palettes.Count,
            Contexts = contexts, Comparisons = comparisons, Error = error,
            ActualSourceAnchorClock4F = actual4F, ActualSourceAnchorClock51 = actual51,
            ActualSourceAnchorPhase4F = actualPhase, ActualSourceAnchorPhase51 = actual51 & 255,
            OtherPhasesAreDeclaredClockOnlyProjections = true, NativePacketModified = false,
            IndependentOtherClockMoviesRendered = 0, FullSourceMoviesPerInitial51Phase = false,
            ExistingPaletteClipsModified = 0, ContentArchivePublished = false, RuntimeOwnerConnected = false,
            AssistedNativeComponent = true, EarnedCampaignCheckpoint = false, OriginalCpuExecuted = false
        });

        try
        {
            var bindings = publication.GetProperty("Contexts").EnumerateArray().ToArray();
            var rows = proof.GetProperty("Cases").EnumerateArray().ToArray();
            if (bindings.Length != 2 || rows.Length != 2 ||
                !rows.Select(row => row.GetProperty("Hits").GetInt32()).Order().SequenceEqual(new[] { 0, 1 }))
                throw new InvalidDataException("Expected the independently qualified actual miss and projected hit.");
            foreach (var row in rows.OrderBy(row => row.GetProperty("Hits").GetInt32()))
            {
                var hits = row.GetProperty("Hits").GetInt32();
                var rank = row.GetProperty("Rank").GetInt32();
                var modifier = row.GetProperty("Modifier").GetInt32();
                var binding = bindings.Single(item => item.GetProperty("Hits").GetInt32() == hits);
                var nativeClip = binding.GetProperty("NativeClip").GetInt32();
                if (nativeClip < publication.GetProperty("OldClips").GetInt32() || nativeClip >= bank.Clips.Length ||
                    bank.Tracks.Any(track => track.Clip == nativeClip))
                    throw new InvalidDataException("The projection basis must remain an unused appended clip.");
                var basis = bank.Clips[nativeClip];
                var expectedFrames = row.GetProperty("FrameHashes").Deserialize<string[]>()!;
                var expectedGeometry = row.GetProperty("DrawGeometryPaletteHashes").Deserialize<string[]>()!;
                var expectedMotion = row.GetProperty("MotionFields").Deserialize<PcMotionFrame[]>()!;
                var expectedCues = row.GetProperty("Sounds").Deserialize<PcMotionCue[]>()!;
                if (!expectedCues.SequenceEqual(basis.Motion.Cues) || !expectedMotion.SequenceEqual(basis.Motion.Frames) ||
                    expectedFrames.Length != (hits == 0 ? 354 : 389) || rank != 2 || modifier != (hits == 0 ? 1 : 0))
                    throw new InvalidDataException("The unused basis changed its independently qualified source clock.");
                var phases = new List<PcSkillPalettePhase>();
                for (var phase = 0; phase < 8; phase++)
                {
                    var fields = actual.EnumerateObject().ToDictionary(property => property.Name, property => property.Value);
                    var projected4F = (actual4F & ~7) | phase;
                    fields["SourceClock4F"] = JsonSerializer.SerializeToElement(projected4F);
                    var context = JsonSerializer.SerializeToElement(fields);
                    var built = PcOrdinaryBarrageBackgroundReference.Build(source, graphics, context,
                        49, hits, rank, modifier, Texture, basis);
                    var evidence = JsonSerializer.SerializeToElement(built.Evidence);
                    var anchored = phase == actualPhase;
                    var rgbaEqual = expectedFrames.SequenceEqual(built.SourceFrameHashes);
                    var geometryEqual = expectedGeometry.SequenceEqual(evidence.GetProperty("DrawGeometryPaletteHashes").Deserialize<string[]>()!);
                    var motionEqual = expectedMotion.SequenceEqual(built.Motion.Frames);
                    var cuesEqual = expectedCues.SequenceEqual(built.Motion.Cues);
                    if (built.Frames.Length != expectedFrames.Length || !cuesEqual ||
                        anchored && (!rgbaEqual || !geometryEqual || !motionEqual))
                        throw new InvalidDataException($"Psycho indexed projection differs at h{hits}/r{rank}/m{modifier}/004Fphase{phase}.");
                    var mapping = new int[built.Palettes.Length];
                    for (var index = 0; index < built.Palettes.Length; index++)
                    {
                        var palette = built.Palettes[index];
                        if (palette.Length != 512) throw new InvalidDataException("Projected CGRAM must contain512 bytes.");
                        var key = Hash(palette);
                        if (!paletteLookup.TryGetValue(key, out var global))
                        {
                            global = palettes.Count;
                            palettes.Add(palette);
                            paletteLookup.Add(key, global);
                        }
                        else if (!palettes[global].AsSpan().SequenceEqual(palette))
                            throw new InvalidDataException("A palette hash collision changed source colors.");
                        mapping[index] = global;
                    }
                    var frames = built.Frames.Select(frame => frame with
                        { Palettes = frame.Palettes.Select(index => mapping[index]).ToArray() }).ToArray();
                    phases.Add(new PcSkillPalettePhase(phase, built.Motion.Frames, frames));
                    foreach (var image in built.Images)
                    {
                        if (indexedImages.TryGetValue(image.Image, out var retained) && !retained.Indices.SequenceEqual(image.Indices))
                            throw new InvalidDataException("An indexed image changed its exact CGRAM mask.");
                        indexedImages[image.Image] = image;
                    }
                    var evidenceEntry = $"profile-{hits}.phase-{phase}.evidence.json";
                    Write(evidenceEntry, built.Evidence);
                    comparisons.Add(new
                    {
                        Hits = hits, Rank = rank, Modifier = modifier, Phase = phase,
                        SourceClock4F = projected4F, SourceClock51 = actual51,
                        ActualSourceAnchor = anchored, ClockOnlyProjection = !anchored, Passed = true,
                        Frames = frames.Length, FrameCountStable = true, CuesEqual = cuesEqual,
                        SourceRgbaEqualToActualPhase = rgbaEqual, SourceGeometryEqualToActualPhase = geometryEqual,
                        SourceMotionEqualToActualPhase = motionEqual, Evidence = evidenceEntry,
                        EvidenceSha256 = FileHash(Path.Combine(output, evidenceEntry)), Sounds = built.Motion.Cues
                    });
                    Report(false, "Projection is still running.", null);
                }
                var localClip = clips.Count;
                clips.Add(new PcSkillPaletteClip(localClip, phases.Single(phase => phase.Phase == actualPhase).Frames)
                    { Phases = phases.ToArray() });
                contexts.Add(new
                {
                    LocalClip = localClip, NativeClip = nativeClip, Actor = 56, Target = 59, Action = 49,
                    ActualSourceClock4F = actual4F, ActualSourceClock51 = actual51,
                    Hits = hits, Rank = rank, Modifier = modifier, RawDamage = actual.GetProperty("RawDamage").GetInt32(),
                    ActualObservedProfile = hits == 0, VisualResultProjection = hits != 0,
                    Frames = expectedFrames.Length, CueClock = basis.Motion.Cues
                });
            }
            Write("palette-data.json", new PcSkillPaletteData
                { Images = indexedImages.Values.ToArray(), Clips = clips.ToArray(), Palettes = palettes.ToArray() });
            Report(true, null, FileHash(Path.Combine(output, "palette-data.json")));
        }
        catch (Exception error)
        {
            Report(false, error.ToString(), null);
            throw;
        }
    }
}
