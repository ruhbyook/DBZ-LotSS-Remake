using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

public static partial class PcOrdinaryBarrageAliasPublisher
{
    private const string Raw7AliasProofFormat = "lotss-ordinary-barrage-raw7-alias-proof-1";
    private static readonly string[] Raw7EqualFields =
    [
        "Frames", "FrameHashes", "DrawGeometryPaletteHashes", "MotionFields",
        "Sounds", "DrawComponents", "PlaneChanges", "PaletteEvents", "VramTransfers"
    ];

    private static void UpgradeRaw7Core(string previous, string proofReceipt, byte[] proofBytes, JsonElement proof, string destination)
    {
        string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));
        bool Equal(JsonElement a, JsonElement b) => JsonSerializer.Serialize(a) == JsonSerializer.Serialize(b);
        if (!proof.GetProperty("Passed").GetBoolean() || !proof.GetProperty("MetadataOnlyProofBuild").GetBoolean() ||
            proof.GetProperty("Action").GetInt32() != 7 || proof.GetProperty("Effect").GetInt32() != 38 || proof.GetProperty("Flags").GetInt32() != 1 ||
                proof.GetProperty("Palette").GetInt32() != 2 ||
            proof.GetProperty("OriginalCpuExecuted").GetBoolean() || !proof.GetProperty("GuardsPreserved").GetBoolean())
            throw new InvalidDataException("Changed bounded raw7 alias proof.");
        var inputs = proof.GetProperty("Inputs").EnumerateArray().ToArray();

        JsonDocument Open(string role, string? requiredHash = null)
        {
            var input = inputs.Single(i => i.GetProperty("Role").GetString() == role);
            var bytes = File.ReadAllBytes(input.GetProperty("Path").GetString()!);
            var hash = Hash(bytes);
            if (hash != input.GetProperty("Sha256").GetString() || requiredHash is not null && hash != requiredHash)
                throw new InvalidDataException("Changed raw7 proof input: " + role);
            return JsonDocument.Parse(bytes);
        }
        using var planDocument = Open("QualificationPlan", "D67BF1B4DCE370198B99FC1BE041DBB2F0148E317DBDEB419531C8B3AF19748E");
        var plan = planDocument.RootElement;
        foreach (var pin in plan.GetProperty("RequiredSourceInputs").EnumerateArray())
        {
            var matches = inputs.Where(i => i.GetProperty("Sha256").GetString() == pin.GetProperty("Sha256").GetString()).ToArray();
            if (matches.Length != 1)
                throw new InvalidDataException("Missing unique reviewed raw7 source/primary pin.");
            var input = matches[0];
            if (Hash(File.ReadAllBytes(input.GetProperty("Path").GetString()!)) != pin.GetProperty("Sha256").GetString())
                throw new InvalidDataException("A reviewed raw7 source/primary pin changed.");
        }
        using var basisDocument = Open("Basis");
        using var witnessesDocument = Open("Witnesses");
        var basis = basisDocument.RootElement;
        var witnesses = witnessesDocument.RootElement;
        foreach (var source in new[] { basis, witnesses })
        {
            if (!source.GetProperty("Passed").GetBoolean() || source.GetProperty("Failures").GetArrayLength() != 0 || source.GetProperty("DeterministicRepeats").GetInt32() != 2 ||
                source.GetProperty("Actor").GetInt32() != 61 || source.GetProperty("Target").GetInt32() != 38 || source.GetProperty("Action").GetInt32() != 7 ||
                    source.GetProperty("Map").GetInt32() != 22 || source.GetProperty("Flags").GetInt32() != 1 || source.GetProperty("Air").GetBoolean() ||
                    source.GetProperty("Encounter").GetInt32() != 68 ||
                source.GetProperty("NativeContextSha256").GetString() != "2D46C23723711B185BA1B7F0FE2906DBDD9C6ED59DA48693B5B22BAA6DACA7FE" ||
                source.GetProperty("OriginalCpuExecuted").GetBoolean() || source.GetProperty("NativeLibraryCalls").GetInt32() != 0 || source.GetProperty("DamageRulesExecuted").GetBoolean() ||
                source.GetProperty("RawFlow14C7").GetInt32() != 2 || !source.GetProperty("OrdinaryTier5Unconditional").GetBoolean() ||
                source.GetProperty("ReferenceAssemblySha256").GetString() != "1B2380B964A501BFA0EA66998CB21C6A027E1B76B3237AE276F4CBB375E2F953" ||
                source.GetProperty("ReferenceCoreSha256").GetString() != "533A1603FFBC8D9FFA25893B980EDA6D56A55D03095100ED99F4EADBB5587D85" ||
                source.GetProperty("ReferenceSha256").GetString() != "F5226E5174E8EEE85FF4700A99BE8E35759F41419C97295C73DD33B3CD16010C")
                throw new InvalidDataException("Changed actual raw7 source context.");
            var context = source.GetProperty("NormalizedContext");
            if (!Equal(context, basis.GetProperty("NormalizedContext")) || !context.GetProperty("SelectionFinish").GetBoolean() || context.GetProperty("RawDamage").GetInt32() != 423 ||
                context.GetProperty("Latch").GetInt32() != 144 || context.GetProperty("Staged").GetInt32() != 0)
                throw new InvalidDataException("Raw7 source profiles differ from their actual selection finish.");
        }

        JsonElement Row(JsonElement source, int hits, int rank, int modifier)
        {
            var row = source.GetProperty("Cases").EnumerateArray().Single(r => r.GetProperty("Hits").GetInt32() == hits && r.GetProperty("Rank").GetInt32() == rank &&
                r.GetProperty("Modifier").GetInt32() == modifier);
            if (row.GetProperty("Action").GetInt32() != 7 || row.GetProperty("Actor").GetInt32() != 61 || row.GetProperty("Target").GetInt32() != 38 ||
                row.GetProperty("Flags").GetInt32() != 1 ||
                row.GetProperty("RawDamage").GetInt32() != 423 || row.GetProperty("Latch").GetInt32() != 144 || row.GetProperty("Staged").GetInt32() != 0 ||
                row.GetProperty("GroupedCast").GetBoolean() || !row.GetProperty("CompleteOam").GetBoolean() || !row.GetProperty("OpaqueSourceArena").GetBoolean() ||
                row.GetProperty("Setup").GetProperty("Effect").GetInt32() != 38 || row.GetProperty("Setup").GetProperty("Modifier").GetInt32() != modifier ||
                    row.GetProperty("Setup").GetProperty("FlowFlags").GetInt32() != 2 || !row.GetProperty("NoMagnitudeHitConsumerExecuted").GetBoolean() ||
                row.GetProperty("ExecutedHitCountConsumerOpcodes").EnumerateArray().Any(v => v.GetInt32() is not(8 or 46)))
                throw new InvalidDataException("Unqualified raw7 alias profile.");
            var count = row.GetProperty("Frames").GetInt32();
            if (count < 1 || new[] { "FrameHashes", "DrawGeometryPaletteHashes", "MotionFields", "DrawComponents" }.Any(f => row.GetProperty(f).GetArrayLength() != count))
                throw new InvalidDataException("Incomplete raw7 source profile.");
            return row;
        }
        if (basis.GetProperty("Cases").GetArrayLength() != 17 || witnesses.GetProperty("Cases").GetArrayLength() != 4)
            throw new InvalidDataException("Expected the full17 raw7 basis and actual-plus-three witnesses.");
        _ = Row(basis, 0, 0, 1);
        foreach (var rank in new[] { 0, 1, 2, 3 })
            foreach (var modifier in new[] { 1, 2, 3, 4 })
                _ = Row(basis, 1, rank, modifier);
        foreach (var (hits, rank, referenceHits, referenceRank) in new[] { (4, 4, 1, 3), (0, 3, 0, 0), (0, 4, 0, 0), (1, 2, 1, 2) })
        {
            var a = Row(basis, referenceHits, referenceRank, 1);
            var b = Row(witnesses, hits, rank, 1);
            if (Raw7EqualFields.Any(field => !Equal(a.GetProperty(field), b.GetProperty(field))))
                throw new InvalidDataException("Raw7 source alias differs in a complete raster/component/cue field.");
        }
        using var legacyDocument = Open("Legacy", "6221D298C2C6712EFEC84302950F3E20BC2565B62E2E1864F528DA8CAAA85E30");
        var legacy = legacyDocument.RootElement.GetProperty("Cases").EnumerateArray().Where(r => r.GetProperty("Action").GetInt32() == 7).ToArray();
        foreach (var rank in new[] { 0, 1 })
            foreach (var modifier in new[] { 1, 2, 3, 4 })
        {
            var a = legacy.Single(r => r.GetProperty("Hits").GetInt32() == 1 && r.GetProperty("Rank").GetInt32() == rank && r.GetProperty("Modifier").GetInt32() == modifier);
            var b = legacy.Single(r => r.GetProperty("Hits").GetInt32() == 4 && r.GetProperty("Rank").GetInt32() == rank && r.GetProperty("Modifier").GetInt32() == modifier);
            if (new[] { "Frames", "FrameHashes", "DrawGeometryPaletteHashes", "Sounds" }.Any(f => !Equal(a.GetProperty(f), b.GetProperty(f))))
                throw new InvalidDataException("Retained raw7 hit-count control changed.");
        }
        var legacyMiss0 = legacy.Single(r => r.GetProperty("Hits").GetInt32() == 0 && r.GetProperty("Rank").GetInt32() == 0 && r.GetProperty("Modifier").GetInt32() == 1);
        var legacyMiss1 = legacy.Single(r => r.GetProperty("Hits").GetInt32() == 0 && r.GetProperty("Rank").GetInt32() == 1 && r.GetProperty("Modifier").GetInt32() == 1);
        if (new[] { "Frames", "FrameHashes", "DrawGeometryPaletteHashes", "Sounds" }.Any(f => !Equal(legacyMiss0.GetProperty(f), legacyMiss1.GetProperty(f))))
            throw new InvalidDataException("Retained raw7 miss-rank control changed.");
        using var parent = new PcContent(previous);
        var data = parent.Data;
        var bank = data.BattleArtwork!.Skills!;
        var original = bank.Tracks.ToArray();
        var canonical = original.Where(t => t.Scene == PcOrdinaryBarrageContext.Scene && t.Action == 7).ToArray();
        var sourceBasis = canonical.Where(t => IsSourceBasis(t) && PcOrdinaryBarrageContext.RawRank(t.Context) <= 3).ToArray();
        if (sourceBasis.Length != 17 || canonical.Any(t => t.Actor != 0 || t.Target is not null || t.Enemy || t.Air || t.Flags != 1 ||
            PcOrdinaryBarrageContext.Palette(t.Context) != 2))
            throw new InvalidDataException("Raw7 aliases require their complete flag1/palette2 canonical basis.");
        var sidecarPath = previous + ".ordinary-barrage-tracks.json";
        var sidecarBytes = File.ReadAllBytes(sidecarPath);
        using var sidecarDocument = JsonDocument.Parse(sidecarBytes);
        var sidecar = sidecarDocument.RootElement;
        if (!sidecar.GetProperty("Passed").GetBoolean() || sidecar.GetProperty("ContentSha256").GetString() != Hash(File.ReadAllBytes(previous)))
            throw new InvalidDataException("Raw7 basis package differs from its publication sidecar.");
        foreach (var track in sourceBasis)
        {
            if (!sidecar.GetProperty("CanonicalProfiles").EnumerateArray().Any(p => p.GetProperty("Action").GetInt32() == 7 && p.GetProperty("Palette").GetInt32() == 2 &&
                p.GetProperty("Flags").GetInt32() == 1 && p.GetProperty("Context").GetInt32() == track.Context && p.GetProperty("Result").GetInt32() == track.Result &&
                p.GetProperty("Clip").GetInt32() == track.Clip))
                throw new InvalidDataException("Raw7 alias basis has no qualified publication row.");
            var row = Row(basis, PcOrdinaryBarrageContext.Hits(track.Context), PcOrdinaryBarrageContext.RawRank(track.Context), PcOrdinaryBarrageContext.Modifier(track.Context));
            var clip = bank.Clips[track.Clip];
            if (row.GetProperty("Frames").GetInt32() != clip.Motion.Frames.Length || !Equal(row.GetProperty("Sounds"), JsonSerializer.SerializeToElement(clip.Motion.Cues)) ||
                !Equal(row.GetProperty("MotionFields"), JsonSerializer.SerializeToElement(clip.Motion.Frames)))
                throw new InvalidDataException("Raw7 canonical basis motion/cues differ from its exact source.");
        }
        var tracks = original.ToList();
        var aliases = new List<object>();
        void Alias(PcSkillTrack source, int hits, int rank)
        {
            var context = PcOrdinaryBarrageContext.Create(hits, rank, PcOrdinaryBarrageContext.Modifier(source.Context), 2);
            var result = PcOrdinaryBarrageContext.Result(hits, rank);
            var matches = tracks.Where(t => t.Scene == 20 && t.Action == 7 && t.Actor == 0 && t.Target is null && !t.Enemy && !t.Air &&
                t.Flags == 1 && t.Context == context && t.Result == result).ToArray();
            if (matches.Length > 1 || matches.Length == 1 && matches[0].Clip != source.Clip)
                throw new InvalidDataException("Conflicting retained raw7 alias.");
            if (matches.Length == 1)
                return;
            tracks.Add(source with
            {
                Context = context,
                Result = result
            });
            aliases.Add(new
            {
                Action = 7,
                Flags = 1,
                Palette = 2,
                SourceContext = source.Context,
                Context = context,
                RawHits = hits,
                RawRank = rank,
                Result = result,
                Clip = source.Clip,
                SameClip = true
            });
        }
        foreach (var modifier in new[] { 1, 2, 3, 4 })
            Alias(sourceBasis.Single(t => t.Context == PcOrdinaryBarrageContext.Create(1, 3, modifier, 2)), 1, 4);
        foreach (var source in tracks.Where(t => t.Scene == 20 && t.Action == 7 && IsSourceBasis(t)).ToArray())
        {
            if (PcOrdinaryBarrageContext.Hits(source.Context) == 1)
                foreach (var hits in new[] { 2, 3, 4 })
                    Alias(source, hits, PcOrdinaryBarrageContext.RawRank(source.Context));
            else
                foreach (var rank in new[] { 1, 2, 3, 4 })
                    Alias(source, 0, rank);
        }
        if (tracks.Count(t => t.Scene == 20 && t.Action == 7) != 85 || aliases.Count != 68)
            throw new InvalidDataException("Expected the complete85-key raw7 family from17 source basis keys.");
        bank.Tracks = tracks.ToArray();
        PcOrdinaryBarrageContext.Validate(data);
        if (!original.SequenceEqual(bank.Tracks.Take(original.Length)))
            throw new InvalidDataException("A retained raw3/raw7 selector changed.");
        data.PreviousContentIdentities = data.PreviousContentIdentities.Append(parent.Identity).Distinct().ToArray();
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        var preserved = 0;
        using (var input = ZipFile.OpenRead(previous))using (var output = ZipFile.Open(destination + ".partial", ZipArchiveMode.Create))
        {
            foreach (var entry in input.Entries)
            {
                if (entry.FullName == "game.json")
                    continue;
                using var from = entry.Open();
                using var to = output.CreateEntry(entry.FullName, CompressionLevel.Fastest).Open();
                from.CopyTo(to);
                preserved++;
            }
            var clips = bank.Clips;
            var images = data.Images;
            bank.Clips = [];
            data.Images = images.Select(i => i with
            {
                Priority = null,
                Columns = null
            }).ToList();
            try
            {
                using var entry = output.CreateEntry("game.json", CompressionLevel.Fastest).Open();
                JsonSerializer.Serialize(entry, data);
            }
            finally
            {
                bank.Clips = clips;
                data.Images = images;
            }
        }
        File.Move(destination + ".partial", destination);
        File.WriteAllText(destination + ".ordinary-barrage-aliases.json", JsonSerializer.Serialize(new
        {
            Passed = true,
            ParentSha256 = Hash(File.ReadAllBytes(previous)),
            ContentSha256 = Hash(File.ReadAllBytes(destination)),
            ProofReceipt = proofReceipt,
            ProofReceiptSha256 = Hash(proofBytes),
            BasisProof = sidecarPath,
            BasisProofSha256 = Hash(sidecarBytes),
            BasisProfilesVerified = 17,
            Action = 7,
            Flags = 1,
            Palette = 2,
            OldTracks = original.Length,
            NewTracks = aliases.Count,
            CanonicalProfiles = 85,
            Aliases = aliases,
            ExistingTrackPrefixUnchanged = true,
            AllImageAnimationAudioEntriesUnchanged = true,
            PreservedEntries = preserved,
            NewClips = 0,
            NewImages = 0,
            NewCueKeys = 0,
            FramesRerendered = 0,
            OriginalCpuExecuted = false,
            PublicNativeAcceptancePending = true
        }, new JsonSerializerOptions
        {
            WriteIndented = true
        }));
    }
}
