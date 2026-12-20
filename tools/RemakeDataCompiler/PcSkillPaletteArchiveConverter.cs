using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

public static class PcSkillPaletteArchiveConverter
{
    public static void Pack(string previous, string destination)
    {
        previous = Path.GetFullPath(previous);
        destination = Path.GetFullPath(destination);
        var partial = destination + ".partial";
        var report = destination + ".palette-bank.json";
        var partialReport = report + ".partial";
        if (string.Equals(previous, destination, StringComparison.OrdinalIgnoreCase) ||
            new[] { destination, partial, report, partialReport }.Any(File.Exists))
            throw new IOException("Choose a fresh native palette-bank output.");

        var parentSha = FileSha(previous);
        using var parent = new PcContent(previous);
        var data = parent.Data;
        var skills = data.BattleArtwork?.Skills ?? throw new InvalidDataException("Missing native skill metadata.");
        var palettes = skills.PaletteAnimations ?? throw new InvalidDataException("Missing decoded skill palette metadata.");
        var bytes = PcSkillPaletteBankCodec.Write(palettes, data.Images);
        var asset = new PcSkillPaletteBankAsset(PcSkillPaletteBankCodec.Entry, Sha(bytes), data.Images.Count,
            palettes.Images.Length, palettes.Clips.Length, palettes.Palettes.Length);
        var decoded = PcSkillPaletteBankCodec.Read(bytes, asset, data.Images);
        EqualPalettes(palettes, decoded);
        var paletteJsonSha = JsonSha(palettes);
        if (JsonSha(decoded) != paletteJsonSha)
            throw new InvalidDataException("Native palette decoding changed serialized metadata.");
        var otherMetadataSha = GameMetadataSha(data);
        var history = data.PreviousContentIdentities.Append(parent.Identity).Distinct(StringComparer.Ordinal).ToArray();
        using var original = ZipFile.OpenRead(previous);
        var oldJsonBytes = original.GetEntry("game.json")!.Length;
        var oldBank = original.GetEntry(PcSkillPaletteBankCodec.Entry);
        if (oldBank is not null && EntrySha(oldBank) != asset.Sha256)
            throw new InvalidDataException("The existing palette-bank entry differs from decoded metadata.");

        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        // Updating a byte copy leaves unopened asset entries compressed as-is.
        // Only the JSON owner and the new palette-bank entry are written.
        File.Copy(previous, partial, false);
        using (var output = ZipFile.Open(partial, ZipArchiveMode.Update))
        {
            output.GetEntry("game.json")!.Delete();
            if (oldBank is null)
            {
                using var bankStream = output.CreateEntry(PcSkillPaletteBankCodec.Entry, CompressionLevel.Fastest).Open();
                bankStream.Write(bytes);
            }
            using var jsonStream = output.CreateEntry("game.json", CompressionLevel.Fastest).Open();
            WriteGameJson(jsonStream, data, asset, history);
        }

        long jsonBytes;
        var preserved = 0;
        using (var packed = ZipFile.OpenRead(partial))
        {
            var expectedEntries = original.Entries.Count + (oldBank is null ? 1 : 0);
            if (packed.Entries.Count != expectedEntries)
                throw new InvalidDataException("Packing changed the archive entry count unexpectedly.");
            foreach (var entry in original.Entries)
            {
                if (entry.FullName == "game.json") continue;
                var retained = packed.GetEntry(entry.FullName) ?? throw new InvalidDataException("An existing archive entry disappeared.");
                if (retained.Length != entry.Length || retained.CompressedLength != entry.CompressedLength ||
                    retained.LastWriteTime != entry.LastWriteTime || retained.ExternalAttributes != entry.ExternalAttributes ||
                    EntrySha(retained) != EntrySha(entry))
                    throw new InvalidDataException("An existing archive payload changed " + entry.FullName);
                preserved++;
            }
            var nativeBank = packed.GetEntry(PcSkillPaletteBankCodec.Entry)
                ?? throw new InvalidDataException("The native palette bank was not written.");
            if (EntrySha(nativeBank) != asset.Sha256)
                throw new InvalidDataException("The written palette bank differs from its descriptor.");
            var json = packed.GetEntry("game.json")!;
            jsonBytes = json.Length;
            using var jsonStream = json.Open();
            using var jsonDocument = JsonDocument.Parse(jsonStream);
            var savedSkills = jsonDocument.RootElement.GetProperty("BattleArtwork").GetProperty("Skills");
            if (savedSkills.TryGetProperty("PaletteAnimations", out var inline) && inline.ValueKind != JsonValueKind.Null ||
                savedSkills.GetProperty("PaletteBank").Deserialize<PcSkillPaletteBankAsset>() != asset)
                throw new InvalidDataException("Packed JSON has inconsistent palette ownership.");
        }

        string identity;
        using (var check = new PcContent(partial))
        {
            var restored = check.Data.BattleArtwork!.Skills!.PaletteAnimations
                ?? throw new InvalidDataException("The native loader did not restore palette metadata.");
            EqualPalettes(palettes, restored);
            if (JsonSha(restored) != paletteJsonSha || GameMetadataSha(check.Data) != otherMetadataSha ||
                !check.Data.PreviousContentIdentities.SequenceEqual(history))
                throw new InvalidDataException("Packing changed decoded metadata or save ancestry.");
            identity = check.Identity;
        }
        if (FileSha(previous) != parentSha)
            throw new InvalidDataException("The input archive changed during packing.");

        var packedSha = FileSha(partial);
        var receipt = new
        {
            Passed = true, ParentIdentity = parent.Identity, ParentSha256 = parentSha,
            ContentIdentity = identity, ContentSha256 = packedSha, Format = data.Format,
            PaletteBank = asset, PaletteBankBytes = bytes.Length, PaletteMetadataJsonSha256 = paletteJsonSha,
            OtherMetadataSha256 = otherMetadataSha, DecodedMetadataExact = true,
            OldGameJsonBytes = oldJsonBytes, PackedGameJsonBytes = jsonBytes,
            PreservedArchiveEntries = preserved, AddedPaletteBankEntry = oldBank is null,
            ExistingEntryPayloadsVerified = true, ExistingEntryCompressedLengthsRetained = true,
            ArchiveUpdatedFromByteCopy = true, OriginalSkillBankRetained = skills.BinaryBank?.Sha256,
            OriginalImageMasksRetained = data.ImageMasks?.Sha256, ParentSaveIdentityRetained = true,
            NewImages = 0, NewClips = 0, NewTracks = 0, NewAudio = 0,
            OriginalCpuExecuted = false, SourceVmExecuted = false, CampaignComplete = false
        };
        using (var reportStream = new FileStream(partialReport, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            JsonSerializer.Serialize(reportStream, receipt, new JsonSerializerOptions { WriteIndented = true });
        File.Move(partial, destination);
        File.Move(partialReport, report);
        Console.WriteLine($"Packed {palettes.Clips.Length} exact palette clips into {bytes.Length} native bytes.");
    }

    private static void EqualPalettes(PcSkillPaletteData expected, PcSkillPaletteData actual)
    {
        if (expected.Images.Length != actual.Images.Length || expected.Palettes.Length != actual.Palettes.Length ||
            expected.Clips.Length != actual.Clips.Length)
            throw new InvalidDataException("Native palette metadata counts changed.");
        for (var index = 0; index < expected.Images.Length; index++)
            if (expected.Images[index].Image != actual.Images[index].Image ||
                !expected.Images[index].Indices.AsSpan().SequenceEqual(actual.Images[index].Indices))
                throw new InvalidDataException("An indexed palette image changed.");
        for (var index = 0; index < expected.Palettes.Length; index++)
            if (!expected.Palettes[index].AsSpan().SequenceEqual(actual.Palettes[index]))
                throw new InvalidDataException("A raw palette row changed.");
        for (var index = 0; index < expected.Clips.Length; index++)
        {
            var before = expected.Clips[index];
            var after = actual.Clips[index];
            if (before.Clip != after.Clip || before.Phases.Length != after.Phases.Length)
                throw new InvalidDataException("A palette clip or its phase domain changed.");
            EqualFrames(before.Frames, after.Frames);
            for (var phase = 0; phase < before.Phases.Length; phase++)
            {
                var beforePhase = before.Phases[phase];
                var afterPhase = after.Phases[phase];
                if (beforePhase.Phase != afterPhase.Phase || !beforePhase.Motion.SequenceEqual(afterPhase.Motion))
                    throw new InvalidDataException("A palette clip's exact motion phase changed.");
                EqualFrames(beforePhase.Frames, afterPhase.Frames);
            }
        }
    }

    private static void EqualFrames(PcSkillPaletteFrame[] expected, PcSkillPaletteFrame[] actual)
    {
        if (expected.Length != actual.Length) throw new InvalidDataException("A palette frame count changed.");
        for (var frame = 0; frame < expected.Length; frame++)
        {
            var before = expected[frame];
            var after = actual[frame];
            if (before.Background != after.Background || before.Body != after.Body ||
                !before.Front.SequenceEqual(after.Front) || !before.Back.SequenceEqual(after.Back) ||
                !before.Palettes.AsSpan().SequenceEqual(after.Palettes))
                throw new InvalidDataException("A palette frame's images, fill, effects, body, shadows or palette indices changed.");
        }
    }

    private static void WriteGameJson(Stream output, PcGameData data, PcSkillPaletteBankAsset? asset, string[] history)
    {
        var skills = data.BattleArtwork!.Skills!;
        var palettes = skills.PaletteAnimations;
        var descriptor = skills.PaletteBank;
        var clips = skills.Clips;
        var images = data.Images;
        var previous = data.PreviousContentIdentities;
        try
        {
            skills.PaletteAnimations = null;
            skills.PaletteBank = asset;
            if (skills.BinaryBank is not null) skills.Clips = [];
            if (data.ImageMasks is not null) data.Images = images.Select(image => image with { Priority = null, Columns = null }).ToList();
            data.PreviousContentIdentities = history;
            JsonSerializer.Serialize(output, data);
        }
        finally
        {
            skills.PaletteAnimations = palettes;
            skills.PaletteBank = descriptor;
            skills.Clips = clips;
            data.Images = images;
            data.PreviousContentIdentities = previous;
        }
    }

    private static string GameMetadataSha(PcGameData data)
    {
        using var hash = SHA256.Create();
        using var output = new CryptoStream(Stream.Null, hash, CryptoStreamMode.Write);
        WriteGameJson(output, data, null, []);
        output.FlushFinalBlock();
        return Convert.ToHexString(hash.Hash!);
    }

    private static string JsonSha(PcSkillPaletteData data)
    {
        using var hash = SHA256.Create();
        using var output = new CryptoStream(Stream.Null, hash, CryptoStreamMode.Write);
        JsonSerializer.Serialize(output, data);
        output.FlushFinalBlock();
        return Convert.ToHexString(hash.Hash!);
    }

    private static string EntrySha(ZipArchiveEntry entry)
    {
        using var input = entry.Open();
        return Convert.ToHexString(SHA256.HashData(input));
    }

    private static string FileSha(string path)
    {
        using var input = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(input));
    }

    private static string Sha(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));
}
