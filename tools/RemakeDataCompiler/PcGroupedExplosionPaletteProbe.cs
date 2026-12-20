using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

// Standalone offline diagnostic. Local clip indices are unrelated to an archive.
public static class PcGroupedExplosionPaletteProbe
{
    public static void Run(string reference, string nativePacket, string componentDirectory,
        string independentProof, string expectedIndependentSha256, string destination)
    {
        var output = Path.GetFullPath(destination);
        if (Directory.Exists(output) || File.Exists(output))
            throw new IOException("Choose a fresh grouped Explosion indexed projection directory.");
        string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));
        string FileHash(string path)
        {
            using var input = File.OpenRead(path);
            return Convert.ToHexString(SHA256.HashData(input));
        }
        var componentRoot = Path.GetFullPath(componentDirectory);
        string ComponentFile(string relative)
        {
            if (Path.IsPathRooted(relative)) throw new InvalidDataException("Expected a relative component entry.");
            var full = Path.GetFullPath(Path.Combine(componentRoot, relative));
            var within = Path.GetRelativePath(componentRoot, full);
            if (within == ".." || within.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal))
                throw new InvalidDataException("A component entry escapes its qualified directory.");
            return full;
        }
        var packetBytes = File.ReadAllBytes(nativePacket);
        var proofBytes = File.ReadAllBytes(independentProof);
        var componentBytes = File.ReadAllBytes(ComponentFile("projection.json"));
        var packetHash = Hash(packetBytes);
        if (!Hash(proofBytes).Equals(expectedIndependentSha256, StringComparison.OrdinalIgnoreCase) ||
            packetHash != "264AE537AF43A7ED5C5BFEB314E1142CB465363CBB3DBB17CDD2EA678F213DDA" ||
            Hash(componentBytes) != "CF087D15FA7CF16F06456F1ED4F60FD7989C0F4F11BE86396CADF10F241B997C")
            throw new InvalidDataException("A qualified grouped source packet or component projection changed.");
        using var packetDocument = JsonDocument.Parse(packetBytes);
        using var proofDocument = JsonDocument.Parse(proofBytes);
        using var componentDocument = JsonDocument.Parse(componentBytes);
        var packet = packetDocument.RootElement;
        var proof = proofDocument.RootElement;
        var component = componentDocument.RootElement;
        var rom = File.ReadAllBytes(reference);
        if (proof.GetProperty("Format").GetString() != "lotss-grouped-explosion-source-1" ||
            !proof.GetProperty("Passed").GetBoolean() || proof.GetProperty("NativeContextSha256").GetString() != packetHash ||
            proof.GetProperty("ReferenceSha256").GetString() != Hash(rom) ||
            proof.GetProperty("Cases").GetArrayLength() != 2 || proof.GetProperty("DeterministicRepeats").GetInt32() != 2 ||
            proof.GetProperty("OriginalCpuExecuted").GetBoolean() || proof.GetProperty("NativeLibraryCalls").GetInt32() != 0 ||
            !component.GetProperty("Passed").GetBoolean() || component.GetProperty("NativePacketSha256").GetString() != packetHash)
            throw new InvalidDataException("Expected the independent two-contact source and completed component projection.");
        foreach (var prefix in new[] { "NativeCheckpoint", "AfterCheckpoint" })
            if (FileHash(Path.GetFullPath(packet.GetProperty(prefix).GetString()!)) != packet.GetProperty(prefix + "Sha256").GetString())
                throw new InvalidDataException("An actual public-order checkpoint changed.");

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
        Directory.CreateDirectory(output);
        Directory.CreateDirectory(Path.Combine(output, "textures"));

        string Texture(byte[] pixels, int width, int height, byte[]? priority, byte[] indices)
        {
            if (indices.Length != checked(width * height) || pixels.Length != checked(indices.Length * 4) ||
                priority is not null && priority.Length != indices.Length)
                throw new InvalidDataException("An indexed component has inconsistent texture geometry.");
            using var digest = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            digest.AppendData(Encoding.UTF8.GetBytes($"{width}/{height}/{priority is not null}/"));
            digest.AppendData(pixels);
            if (priority is not null) digest.AppendData(priority);
            digest.AppendData(indices);
            var key = Convert.ToHexString(digest.GetHashAndReset());
            var id = "probe/grouped-explosion-indexed/" + key;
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
        void Report(bool passed, string? error, string? dataSha256)
        {
            Write("palette-projection.json", new
            {
                Format = "lotss-grouped-explosion-indexed-projection-1", Passed = passed,
                NativeContext = Path.GetFullPath(nativePacket), NativeContextSha256 = packetHash,
                SourceProof = Path.GetFullPath(independentProof), SourceProofSha256 = Hash(proofBytes),
                Components = ComponentFile("projection.json"), ComponentsSha256 = Hash(componentBytes),
                ReferenceSha256 = Hash(rom), RequestedContacts = 2, GeometryEntryPhases = 8, PaletteEntryPhases = 256,
                CompletedGeometryProjections = comparisons.Count, CompletedLocalClips = clips.Count,
                Data = dataSha256 is null ? null : "palette-data.json", DataSha256 = dataSha256,
                LocalClipIndices = true, Textures = textures, PaletteRows = palettes.Count,
                Contexts = contexts, Comparisons = comparisons, Error = error,
                ActualSourceAnchorPhase4F = 0, ActualSourceAnchorPhase51 = 0,
                OtherPhasesAreDeclaredClockOnlyProjections = true, NativePacketModified = false,
                IndependentOtherClockMoviesRendered = 0, FullSourceMoviesPerInitial51Phase = false,
                ExistingPaletteClipsModified = 0, ContentArchivePublished = false, RuntimeOwnerConnected = false,
                AssistedNativeComponent = true, EarnedCampaignCheckpoint = false, OriginalCpuExecuted = false
            });
        }

        try
        {
            var contacts = packet.GetProperty("GroupedContacts").EnumerateArray().ToArray();
            var sourceCases = proof.GetProperty("Cases").EnumerateArray().ToArray();
            var componentCases = component.GetProperty("Cases").EnumerateArray().ToArray();
            if (contacts.Length != 2 || componentCases.Length != 2)
                throw new InvalidDataException("Expected the qualified first/later actual contacts.");
            for (var ordinal = 0; ordinal < contacts.Length; ordinal++)
            {
                var actual = contacts[ordinal].GetProperty("NormalizedContext");
                var sourceCase = sourceCases.Single(row => row.GetProperty("GroupOrdinal").GetInt32() == ordinal);
                var componentCase = componentCases.Single(row => row.GetProperty("GroupOrdinal").GetInt32() == ordinal);
                var componentClipBytes = File.ReadAllBytes(ComponentFile(componentCase.GetProperty("Clip").GetString()!));
                if (Hash(componentClipBytes) != componentCase.GetProperty("ClipSha256").GetString())
                    throw new InvalidDataException("The qualified basis clip changed.");
                var basis = JsonSerializer.Deserialize<PcSkillClip>(componentClipBytes) ?? throw new InvalidDataException("Missing qualified component clip.");
                var expectedFrames = sourceCase.GetProperty("FrameHashes").Deserialize<string[]>()!;
                var expectedGeometry = sourceCase.GetProperty("DrawGeometryPaletteHashes").Deserialize<string[]>()!;
                var expectedMotion = sourceCase.GetProperty("MotionFields").Deserialize<PcMotionFrame[]>()!;
                var expectedCues = sourceCase.GetProperty("Sounds").Deserialize<PcMotionCue[]>()!;
                if (actual.GetProperty("SourceClock4F").GetInt32() != 0 || actual.GetProperty("SourceClock51").GetInt32() != 0 ||
                    !expectedCues.SequenceEqual(basis.Motion.Cues) || actual.GetProperty("RawHits").GetInt32() != 3 ||
                    actual.GetProperty("RawRank").GetInt32() != 2 || actual.GetProperty("GroupOrdinal").GetInt32() != ordinal)
                    throw new InvalidDataException("Expected the actual H3/R2 first/later clock0/0 basis.");
                var phases = new List<PcSkillPalettePhase>();
                for (var phase = 0; phase < 8; phase++)
                {
                    var fields = actual.EnumerateObject().ToDictionary(property => property.Name, property => property.Value);
                    fields["SourceClock4F"] = JsonSerializer.SerializeToElement(phase);
                    var context = JsonSerializer.SerializeToElement(fields);
                    var built = PcOrdinaryBarrageBackgroundReference.Build(source, graphics, context,
                        28, 3, 2, actual.GetProperty("EffectiveModifier").GetInt32(), Texture, basis);
                    var evidence = JsonSerializer.SerializeToElement(built.Evidence);
                    var anchored = phase == 0;
                    var rgbaEqual = expectedFrames.SequenceEqual(built.SourceFrameHashes);
                    var geometryEqual = expectedGeometry.SequenceEqual(evidence.GetProperty("DrawGeometryPaletteHashes").Deserialize<string[]>()!);
                    var motionEqual = expectedMotion.SequenceEqual(built.Motion.Frames);
                    var cuesEqual = expectedCues.SequenceEqual(built.Motion.Cues);
                    if (built.Frames.Length != expectedFrames.Length || !cuesEqual ||
                        anchored && (!rgbaEqual || !geometryEqual || !motionEqual))
                        throw new InvalidDataException($"Grouped indexed projection differs at ordinal{ordinal}/004Fphase{phase}.");
                    var mapping = new int[built.Palettes.Length];
                    for (var index = 0; index < built.Palettes.Length; index++)
                    {
                        var row = built.Palettes[index];
                        if (row.Length != 512) throw new InvalidDataException("A projected source palette must contain512 bytes.");
                        var key = Hash(row);
                        if (!paletteLookup.TryGetValue(key, out var global))
                        {
                            global = palettes.Count;
                            palettes.Add(row);
                            paletteLookup.Add(key, global);
                        }
                        else if (!palettes[global].AsSpan().SequenceEqual(row))
                            throw new InvalidDataException("A projected palette hash collision changed source colors.");
                        mapping[index] = global;
                    }
                    var frames = built.Frames.Select(frame => frame with
                        { Palettes = frame.Palettes.Select(index => mapping[index]).ToArray() }).ToArray();
                    phases.Add(new PcSkillPalettePhase(phase, built.Motion.Frames, frames));
                    foreach (var image in built.Images)
                    {
                        if (indexedImages.TryGetValue(image.Image, out var retained) && !retained.Indices.SequenceEqual(image.Indices))
                            throw new InvalidDataException("An indexed texture changed its exact source color indices.");
                        indexedImages[image.Image] = image;
                    }
                    var evidenceEntry = $"contact-{ordinal}.phase-{phase}.evidence.json";
                    Write(evidenceEntry, built.Evidence);
                    comparisons.Add(new
                    {
                        GroupOrdinal = ordinal, Phase = phase, SourceClock4F = phase, SourceClock51 = 0,
                        ActualSourceAnchor = anchored, ClockOnlyProjection = !anchored, Passed = true,
                        Frames = frames.Length, FrameCountStable = true, CuesEqual = cuesEqual,
                        SourceRgbaEqualToActualPhase = rgbaEqual, SourceGeometryEqualToActualPhase = geometryEqual,
                        SourceMotionEqualToActualPhase = motionEqual, Evidence = evidenceEntry,
                        EvidenceSha256 = FileHash(Path.Combine(output, evidenceEntry)), Sounds = built.Motion.Cues
                    });
                    Report(false, "Projection is still running.", null);
                }
                var localClip = clips.Count;
                clips.Add(new PcSkillPaletteClip(localClip, phases[0].Frames) { Phases = phases.ToArray() });
                contexts.Add(new
                {
                    GroupOrdinal = ordinal, GroupCount = 2, LocalClip = localClip,
                    BasisClipFile = componentCase.GetProperty("Clip").GetString(),
                    Actor = 14, Target = actual.GetProperty("Recipient").GetInt32(), Action = 28,
                    ActualSourceClock4F = 0, ActualSourceClock51 = 0, RawHits = 3, Rank = 2,
                    Modifier = actual.GetProperty("EffectiveModifier").GetInt32(), RawDamage = actual.GetProperty("RawDamage").GetInt32(),
                    Frames = expectedFrames.Length, CueClock = basis.Motion.Cues
                });
            }
            var data = new PcSkillPaletteData
                { Images = indexedImages.Values.ToArray(), Clips = clips.ToArray(), Palettes = palettes.ToArray() };
            Write("palette-data.json", data);
            Report(true, null, FileHash(Path.Combine(output, "palette-data.json")));
        }
        catch (Exception error)
        {
            Report(false, error.ToString(), null);
            throw;
        }
    }
}
