using System.Buffers.Binary;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

public static class PcNativeFiniteAudioPublisher
{
    private sealed record Descriptor(string Id, string Entry, int Frames,
        int? LoopStart, int? LoopEnd, string Sha256);
    private sealed record Phrase(string Id, int AnimationFrames, PcMotionCue[] Cues);

    public static void Upgrade(string previous, string audioPack, string audioExportReceipt, string destination)
    {
        var partial = destination + ".partial";
        var report = destination + ".native-finite-audio.json";
        if (File.Exists(destination) || File.Exists(partial) || File.Exists(report))
            throw new IOException("Choose fresh native finite audio outputs.");
        var audioHash = FileHash(audioPack);
        using var receipt = JsonDocument.Parse(File.ReadAllBytes(audioExportReceipt));
        var proof = receipt.RootElement;
        if (!proof.GetProperty("Passed").GetBoolean() ||
            !audioHash.Equals(proof.GetProperty("PackSha256").GetString(), StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Finite audio receipt and PCM archive differ.");
        var phrases = proof.GetProperty("SourceMotionAudio").Deserialize<Phrase[]>()
            ?? throw new InvalidDataException("Missing finite source schedules.");
        using var pcm = ZipFile.OpenRead(audioPack);
        var manifestEntry = pcm.GetEntry("audio.json") ?? throw new InvalidDataException("Missing PCM manifest.");
        JsonNode manifest;
        using (var stream = manifestEntry.Open())
            manifest = JsonNode.Parse(stream) ?? throw new InvalidDataException("Invalid PCM manifest.");
        if (manifest["Format"]?.GetValue<string>() != "lotss-pc-audio-1" ||
            manifest["SampleRate"]?.GetValue<int>() != PcAudioBank.SampleRate ||
            manifest["Channels"]?.GetValue<int>() != 2 || manifest["Bits"]?.GetValue<int>() != 16)
            throw new InvalidDataException("Unsupported finite PCM bank format.");
        if (!JsonNode.DeepEquals(manifest, JsonNode.Parse(proof.GetProperty("Manifest").GetRawText())))
            throw new InvalidDataException("Finite audio manifest and receipt differ.");
        var descriptors = manifest["Clips"]?.Deserialize<Descriptor[]>()
            ?? throw new InvalidDataException("Missing finite PCM descriptors.");
        var byId = descriptors.ToDictionary(item => item.Id, StringComparer.Ordinal);
        var entries = new List<PcNativeFiniteAudioEntry>();
        byte[] Samples(Descriptor descriptor)
        {
            var entry = pcm.GetEntry(descriptor.Entry) ?? throw new InvalidDataException("Missing finite PCM samples.");
            if (descriptor.Frames is < 1 or > PcAudioBank.SampleRate * 600 ||
                entry.Length != checked((long)descriptor.Frames * 4))
                throw new InvalidDataException("Finite PCM sample length differs.");
            using var stream = entry.Open();
            using var buffer = new MemoryStream();
            stream.CopyTo(buffer);
            var raw = buffer.ToArray();
            if (!Hash(raw).Equals(descriptor.Sha256, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Finite PCM checksum differs.");
            return raw;
        }
        var groups = phrases.GroupBy(phrase => PcBattleAudioPlayback.Key(0, phrase.Cues)).ToArray();
        var rejectedGroups = new List<string>();
        foreach (var group in groups)
        {
            var ordered = group.Select(phrase => (Phrase: phrase, Descriptor: byId[phrase.Id]))
                .OrderByDescending(item => item.Descriptor.Frames).ThenBy(item => item.Phrase.Id, StringComparer.Ordinal).ToArray();
            var longest = Samples(ordered[0].Descriptor);
            var equalPrefix = true;
            var pending = new List<PcNativeFiniteAudioEntry>();
            foreach (var item in ordered)
            {
                var descriptor = item.Descriptor;
                var raw = item.Phrase.Id == ordered[0].Phrase.Id ? longest : Samples(descriptor);
                if (descriptor.LoopStart is not null || descriptor.LoopEnd is not null ||
                    item.Phrase.Id != PcBattleAudioPlayback.Key(item.Phrase.AnimationFrames, item.Phrase.Cues))
                    throw new InvalidDataException("Invalid finite source phrase owner.");
                equalPrefix &= longest.AsSpan(0, raw.Length).SequenceEqual(raw);
                var nonzeroEnd = raw.Length / 4;
                while (nonzeroEnd > 0 &&
                    BinaryPrimitives.ReadInt16LittleEndian(raw.AsSpan((nonzeroEnd - 1) * 4)) == 0 &&
                    BinaryPrimitives.ReadInt16LittleEndian(raw.AsSpan((nonzeroEnd - 1) * 4 + 2)) == 0)
                    nonzeroEnd--;
                pending.Add(new(item.Phrase.Id, item.Phrase.AnimationFrames, item.Phrase.Cues,
                    descriptor.Frames, nonzeroEnd, descriptor.Sha256.ToUpperInvariant(), false));
            }
            if (!equalPrefix) rejectedGroups.Add(group.Key);
            entries.AddRange(pending.Select(entry => entry with { CueOnlyReuse = equalPrefix }));
        }
        var catalogue = new PcNativeFiniteAudioData { Entries = entries.OrderBy(entry => entry.Cue, StringComparer.Ordinal).ToArray() };
        catalogue.Validate();
        byte[] previousJson;
        using (var archive = ZipFile.OpenRead(previous))
        using (var stream = (archive.GetEntry("game.json") ?? throw new InvalidDataException("Missing PC game manifest.")).Open())
        using (var buffer = new MemoryStream())
        {
            stream.CopyTo(buffer);
            previousJson = buffer.ToArray();
        }
        var previousIdentity = Hash(previousJson);
        var data = JsonNode.Parse(previousJson) as JsonObject ?? throw new InvalidDataException("Invalid PC game manifest.");
        if (data["NativeFiniteAudio"] is { } previousCatalogue)
        {
            var retained = previousCatalogue.Deserialize<PcNativeFiniteAudioData>()
                ?? throw new InvalidDataException("Invalid previous finite catalogue.");
            retained.Validate();
            foreach (var earlier in retained.Entries)
            {
                var current = catalogue.Entries.SingleOrDefault(entry => entry.Cue == earlier.Cue);
                if (current is null || PcNativeFiniteAudioData.Select(current) != PcNativeFiniteAudioData.Select(earlier) ||
                    current.SourceFrames != earlier.SourceFrames || !current.Cues.SequenceEqual(earlier.Cues) ||
                    earlier.CueOnlyReuse && !current.CueOnlyReuse)
                    throw new InvalidDataException("An older finite PCM schedule was not retained.");
            }
        }
        data["NativeFiniteAudio"] = JsonSerializer.SerializeToNode(catalogue);
        var ancestors = data["PreviousContentIdentities"]?.Deserialize<string[]>() ?? [];
        data["PreviousContentIdentities"] = JsonSerializer.SerializeToNode(
            ancestors.Append(previousIdentity).Distinct(StringComparer.Ordinal).ToArray());
        var nextJson = JsonSerializer.SerializeToUtf8Bytes(data);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        try
        {
            File.Copy(previous, partial);
            using (var archive = ZipFile.Open(partial, ZipArchiveMode.Update))
            {
                (archive.GetEntry("game.json") ?? throw new InvalidDataException("Missing copied PC manifest.")).Delete();
                using var stream = archive.CreateEntry("game.json", CompressionLevel.Fastest).Open();
                stream.Write(nextJson);
            }
            using (var loaded = new PcContent(partial))
            {
                if (loaded.Data.NativeFiniteAudio?.Entries.Length != catalogue.Entries.Length ||
                    !loaded.Data.PreviousContentIdentities.Contains(previousIdentity))
                    throw new InvalidDataException("Native finite audio content did not reload.");
            }
            if (FileHash(audioPack) != audioHash)
                throw new InvalidDataException("The unchanged PCM input changed during publication.");
            File.Move(partial, destination);
        }
        catch
        {
            if (File.Exists(partial)) File.Delete(partial);
            throw;
        }
        File.WriteAllText(report, JsonSerializer.Serialize(new
        {
            Passed = true, ParentSha256 = FileHash(previous), ContentSha256 = FileHash(destination),
            ParentIdentity = previousIdentity, ContentIdentity = Hash(nextJson),
            AudioPackSha256 = audioHash, AudioReceiptSha256 = FileHash(audioExportReceipt),
            SourcePhrases = phrases.Length, CueOnlyClasses = groups.Length,
            CueOnlyReusableClasses = groups.Length - rejectedGroups.Count,
            RejectedPrefixClasses = rejectedGroups, NewPcmClips = 0, NewPcmFrames = 0,
            OldArchivePayloadEntriesPreserved = true, ExactFinitePhrasesRetained = true,
            RuntimeSpcRequired = false, SourceFilmRerun = false
        }, new JsonSerializerOptions { WriteIndented = true }));
    }

    private static string Hash(ReadOnlySpan<byte> bytes) => Convert.ToHexString(SHA256.HashData(bytes));
    private static string FileHash(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream));
    }
}
