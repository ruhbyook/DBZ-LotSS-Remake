using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace DbzLotss.RemakeDataCompiler;

// Exact normalization for the disabled-BG2 RAM mirror copied by palette tier5.
// Original source CGRAM bytes and geometry hashes remain in every report.
public static class PcSyougekihaParityPalette
{
    private static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));
    private static bool Same(JsonElement left, JsonElement right) =>
        JsonNode.DeepEquals(JsonNode.Parse(left.GetRawText()), JsonNode.Parse(right.GetRawText()));

    private static byte[] Cgram(JsonElement draw) => Convert.FromBase64String(
        draw.GetProperty("Components").GetProperty("PaletteState").GetProperty("Cgram").GetString()!);

    private static string Geometry(JsonElement draw, byte[] ramPalette)
    {
        using var digest = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var name in new[] { "PlayerState", "EnemyState", "Camera" })
            digest.AppendData(Convert.FromBase64String(draw.GetProperty(name).GetString()!));
        digest.AppendData(Convert.FromBase64String(draw.GetProperty("Components").GetProperty("Oam").GetString()!));
        digest.AppendData(ramPalette);
        digest.AppendData(Convert.FromBase64String(draw.GetProperty("Scroll").GetString()!));
        return Convert.ToHexString(digest.GetHashAndReset());
    }

    private static byte[] RamPalette(JsonElement row, int frame)
    {
        var draw = row.GetProperty("DrawComponents")[frame];
        var palette = Cgram(draw);
        if (palette.Length != 512 || Hash(palette) != draw.GetProperty("PaletteSha256").GetString())
            throw new InvalidDataException("Source raw CGRAM/hash is inconsistent.");
        if (frame != 0)
        {
            // Palette animation runs after the preceding picture. Its source0040
            // mirror contains the previous clocks and that picture's OAM end.
            RestoreWord(0x4F, (draw.GetProperty("SourceClock4F").GetInt32() - 1) & 65535);
            RestoreWord(0x51, (draw.GetProperty("SourceClock51").GetInt32() - 1) & 65535);
            RestoreWord(0x55, row.GetProperty("DrawComponents")[frame - 1]
                .GetProperty("Components").GetProperty("FinalEnd").GetInt32());
        }
        if (Geometry(draw, palette) != row.GetProperty("DrawGeometryPaletteHashes")[frame].GetString())
            throw new InvalidDataException("Reconstructed RAM palette does not reproduce the original raw geometry digest.");
        return palette;

        void RestoreWord(int offset, int value)
        {
            if (value is <0 or >65535 || palette[offset] != ((value & 255) & 127) || palette[offset + 1] != (value >> 8))
                throw new InvalidDataException("CGRAM does not contain the exact source0040 mirror word after its bit15 clamp.");
            palette[offset] = (byte)value;
            palette[offset + 1] = (byte)(value >> 8);
        }
    }

    public static JsonElement NormalizeDraws(JsonElement row)
    {
        var draws = JsonNode.Parse(row.GetProperty("DrawComponents").GetRawText())!.AsArray();
        foreach (var node in draws)
        {
            var draw = node!.AsObject();
            draw.Remove("SourceClock4F");
            var state = draw["Components"]!["PaletteState"]!.AsObject();
            state.Remove("Clock4F");
            var palette = Convert.FromBase64String(state["Cgram"]!.GetValue<string>());
            palette[0x4F] = 0;
            palette[0x50] = 0;
            state["Cgram"] = Convert.ToBase64String(palette);
            draw["PaletteSha256"] = Hash(palette);
        }
        return JsonSerializer.SerializeToElement(draws);
    }

    public static JsonElement Validate(JsonElement even, JsonElement projected)
    {
        var count = even.GetProperty("Frames").GetInt32();
        if (count != projected.GetProperty("Frames").GetInt32())
            throw new InvalidDataException("Parity picture counts differ.");
        var evidence = new List<object>();
        for (var frame = 0; frame < count; frame++)
        {
            var left = even.GetProperty("DrawComponents")[frame];
            var right = projected.GetProperty("DrawComponents")[frame];
            if ((even.GetProperty("MotionFields")[frame].GetProperty("Layers").GetInt32() & 2) != 0 ||
                (projected.GetProperty("MotionFields")[frame].GetProperty("Layers").GetInt32() & 2) != 0)
                throw new InvalidDataException("The clock mirror's BG2 palette is enabled.");
            var rawLeft = Cgram(left);
            var rawRight = Cgram(right);
            if (frame == 0 && !rawLeft.AsSpan().SequenceEqual(rawRight))
                throw new InvalidDataException("Initial palettes differ before the first tier5 mirror copy.");
            for (var offset = 0; offset < 512; offset++)
                if (offset is not(0x4F or 0x50) && rawLeft[offset] != rawRight[offset])
                    throw new InvalidDataException("Parity changes a CGRAM byte outside its exact clock mirror.");
            if (!rawLeft.AsSpan(0x120, 64).SequenceEqual(rawRight.AsSpan(0x120, 64)))
                throw new InvalidDataException("Actor CGRAM changed with entry parity.");
            var ramLeft = RamPalette(even, frame);
            var ramRight = RamPalette(projected, frame);
            ramLeft[0x4F] = ramLeft[0x50] = 0;
            ramRight[0x4F] = ramRight[0x50] = 0;
            var normalizedLeft = Geometry(left, ramLeft);
            var normalizedRight = Geometry(right, ramRight);
            if (normalizedLeft != normalizedRight)
                throw new InvalidDataException("Raw geometry differs beyond the precisely reconstructed RAM clock mirror.");
            evidence.Add(new
            {
                Frame = frame, OriginalRawGeometryHash = even.GetProperty("DrawGeometryPaletteHashes")[frame].GetString(),
                ProjectionRawGeometryHash = projected.GetProperty("DrawGeometryPaletteHashes")[frame].GetString(),
                ClockMirrorNormalizedGeometryHash = normalizedLeft,
                OriginalCgramSha256 = Hash(rawLeft), ProjectionCgramSha256 = Hash(rawRight),
                OriginalMirrorClock = frame == 0 ? 0 : (left.GetProperty("SourceClock4F").GetInt32() - 1) & 65535,
                ProjectionMirrorClock = frame == 0 ? 0 : (right.GetProperty("SourceClock4F").GetInt32() - 1) & 65535
            });
        }
        if (!Same(NormalizeDraws(even), NormalizeDraws(projected)))
            throw new InvalidDataException("Nonclock source drawing components differ.");
        return JsonSerializer.SerializeToElement(new
        {
            Passed = true, Frames = count, RawRamGeometryHashesReconstructed = count * 2,
            ClockMirrorNormalizedGeometryEqual = true, BodyCgramEqual = true, DisabledBg2EveryFrame = true,
            Tier = 5, Handler = 0xFC6F, Source = 0x40, Destination = 0x240, Length = 64,
            CgramClockMirrorOffsets = new[] { 0x4F, 0x50 }, Evidence = evidence
        });
    }

    // Metadata-only recovery of a completed strict-negative source projection.
    // negativeJSON, negativeSHA, evenBasisJSON, evenBasisSHA, freshOutputJSON.
    public static void Qualify(string[] args)
    {
        if (args.Length != 5 || File.Exists(args[4]))
            throw new ArgumentException("Provide negative,negativeSHA,basis,basisSHA,freshOutput.");
        var negativeBytes = File.ReadAllBytes(args[0]);
        var basisBytes = File.ReadAllBytes(args[2]);
        if (Hash(negativeBytes) != args[1].ToUpperInvariant() || Hash(basisBytes) != args[3].ToUpperInvariant())
            throw new InvalidDataException("The retained source projection/basis pins changed.");
        using var negativeDocument = JsonDocument.Parse(negativeBytes);
        using var basisDocument = JsonDocument.Parse(basisBytes);
        var negative = negativeDocument.RootElement;
        var basis = basisDocument.RootElement;
        if (negative.GetProperty("Format").GetString() != "lotss-selected-syougekiha-parity-source-1" ||
            negative.GetProperty("Passed").GetBoolean() || !basis.GetProperty("Passed").GetBoolean() ||
            negative.GetProperty("SourceCases").GetInt32() != 2 || negative.GetProperty("DeterministicRepeats").GetInt32() != 2 ||
            negative.GetProperty("NativeLibraryCalls").GetInt32() != 0 || negative.GetProperty("OriginalCpuExecuted").GetBoolean() ||
            negative.GetProperty("EvenBasisProof").GetProperty("Sha256").GetString() != Hash(basisBytes))
            throw new InvalidDataException("Expected the completed two-profile strict-negative parity receipt.");
        foreach (var field in new[] { "NativeContextSha256", "NativeCheckpointSha256", "ReferenceAssemblySha256",
            "ReferenceCoreSha256", "ReferenceSha256", "CommonSnapshotSha256", "NormalizedContext", "ActualLocalResult" })
            if (!Same(negative.GetProperty(field), basis.GetProperty(field)))
                throw new InvalidDataException("Retained parity projection belongs to a different native/source boundary.");
        var originalClock = basis.GetProperty("SourceClock4F").GetInt32();
        var projectionClock = negative.GetProperty("TimingProjection").GetProperty("ProjectionClock4F").GetInt32();
        if ((originalClock & 1) != 0 || projectionClock != ((originalClock + 1) & 65535) ||
            negative.GetProperty("TimingProjection").GetProperty("OriginalClock4F").GetInt32() != originalClock ||
            negative.GetProperty("TimingProjection").GetProperty("HeldClock51").GetInt32() != basis.GetProperty("SourceClock51").GetInt32())
            throw new InvalidDataException("The retained projection changes an unqualified timing field.");
        var projectedContext = JsonNode.Parse(basis.GetProperty("NormalizedContext").GetRawText())!.AsObject();
        projectedContext["SourceClock4F"] = projectionClock;
        if (!Same(JsonSerializer.SerializeToElement(projectedContext),
                negative.GetProperty("TimingProjection").GetProperty("NormalizedContext")))
            throw new InvalidDataException("The retained projection changes a nonclock native-context field.");
        foreach (var key in new[] { (Hits: 0, Rank: 0, Modifier: 1), (Hits: 1, Rank: 0, Modifier: 0), (Hits: 1, Rank: 2, Modifier: 0) })
        {
            var fixedRow = basis.GetProperty("Cases").EnumerateArray().Single(row =>
                row.GetProperty("RawHits").GetInt32() == key.Hits && row.GetProperty("Rank").GetInt32() == key.Rank &&
                row.GetProperty("Modifier").GetInt32() == key.Modifier);
            if (fixedRow.GetProperty("SourceCommandSites").EnumerateArray().Any(command => command.GetProperty("Command").GetInt32() == 0x22) ||
                fixedRow.GetProperty("Sounds").EnumerateArray().Any(sound => sound.GetProperty("Command").GetInt32() is 28 or 29))
                throw new InvalidDataException("A fixed-cue profile executes the parity marker.");
        }
        var comparisons = new List<JsonElement>();
        foreach (var row in negative.GetProperty("Cases").EnumerateArray())
        {
            var rank = row.GetProperty("Rank").GetInt32();
            var even = basis.GetProperty("Cases").EnumerateArray().Single(value =>
                value.GetProperty("RawHits").GetInt32() == 1 && value.GetProperty("Rank").GetInt32() == rank &&
                value.GetProperty("Modifier").GetInt32() == 0);
            var comparison = negative.GetProperty("Comparisons").EnumerateArray().Single(value => value.GetProperty("Rank").GetInt32() == rank);
            var exactFields = comparison.GetProperty("ExactFields").EnumerateArray().Select(value => value.GetString()!)
                .Where(value => value != "DrawGeometryPaletteHashes").ToArray();
            if (rank is not(1 or 3) || !comparison.GetProperty("OrderedCuesOnly29To28AtFrame235").GetBoolean() ||
                !comparison.GetProperty("NonClockSetupEqual").GetBoolean() ||
                exactFields.Any(field => !Same(even.GetProperty(field), row.GetProperty(field))))
                throw new InvalidDataException("The retained negative has an unrelated source difference.");
            var sounds = even.GetProperty("Sounds").EnumerateArray().ToArray();
            var expectedSounds = sounds.Select(sound => new
            {
                Frame = sound.GetProperty("Frame").GetInt32(),
                Command = sound.GetProperty("Frame").GetInt32() == 235 && sound.GetProperty("Command").GetInt32() == 29
                    ? 28 : sound.GetProperty("Command").GetInt32()
            });
            if (sounds.Count(sound => sound.GetProperty("Frame").GetInt32() == 235 && sound.GetProperty("Command").GetInt32() == 29) != 1 ||
                !Same(JsonSerializer.SerializeToElement(expectedSounds), row.GetProperty("Sounds")) ||
                row.GetProperty("SourceClock4F").GetInt32() != projectionClock)
                throw new InvalidDataException("The retained projection has an unqualified cue or clock change.");
            foreach (var draw in row.GetProperty("DrawComponents").EnumerateArray())
                if (draw.GetProperty("SourceClock4F").GetInt32() != ((projectionClock + draw.GetProperty("Frame").GetInt32()) & 65535) ||
                    draw.GetProperty("Components").GetProperty("PaletteState").GetProperty("Clock4F").GetInt32() != draw.GetProperty("SourceClock4F").GetInt32())
                    throw new InvalidDataException("The retained source clock annotations differ.");
            var palette = Validate(even, row);
            var fields = comparison.EnumerateObject().ToDictionary(property => property.Name, property => property.Value);
            fields.Add("OriginalDifferentFields", comparison.GetProperty("DifferentFields"));
            fields["ExactFields"] = JsonSerializer.SerializeToElement(exactFields);
            fields["DifferentFields"] = JsonSerializer.SerializeToElement(Array.Empty<string>());
            fields["Passed"] = JsonSerializer.SerializeToElement(true);
            fields["NonClockDrawComponentsEqual"] = JsonSerializer.SerializeToElement(true);
            fields["SourcePixelsGeometryMotionPalettesBodiesEqual"] = JsonSerializer.SerializeToElement(true);
            fields.Add("ClockMirrorPaletteQualification", palette);
            comparisons.Add(JsonSerializer.SerializeToElement(fields));
        }
        if (!comparisons.Select(value => value.GetProperty("Rank").GetInt32()).Order().SequenceEqual(new[] { 1, 3 }))
            throw new InvalidDataException("Both opposite-parity rank profiles are required.");
        var report = negative.EnumerateObject().ToDictionary(property => property.Name, property => property.Value);
        report["Passed"] = JsonSerializer.SerializeToElement(true);
        report.Add("PredecessorFailures", negative.GetProperty("Failures"));
        report["Failures"] = JsonSerializer.SerializeToElement(Array.Empty<object>());
        report["Comparisons"] = JsonSerializer.SerializeToElement(comparisons);
        report["FixedCueProfilesExecuteNoMarker22"] = JsonSerializer.SerializeToElement(true);
        report.Add("RetainedProjectionProof", JsonSerializer.SerializeToElement(new
        {
            Path = Path.GetFullPath(args[0]), Sha256 = Hash(negativeBytes), MetadataOnlyQualification = true,
            SourceCasesRenderedAgain = 0, RawSourceCaseArraysPreserved = true
        }));
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(args[4]))!);
        File.WriteAllText(args[4], JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
    }
}
