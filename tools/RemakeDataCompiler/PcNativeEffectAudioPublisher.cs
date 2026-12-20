using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

public static class PcNativeEffectAudioPublisher
{
    public static void Upgrade(string previous, string audioPack, string exportReceipt,
        string componentCatalogue, string destination, bool battleContext = false)
    {
        var partial = destination + ".partial";
        var report = destination + ".native-effect-audio.json";
        if (File.Exists(destination) || File.Exists(partial) || File.Exists(report))
            throw new IOException("Choose fresh component audio outputs.");
        using var receipt = JsonDocument.Parse(File.ReadAllBytes(exportReceipt));
        var proof = receipt.RootElement;
        var packHash = FileHash(audioPack);
        var catalogueHash = FileHash(componentCatalogue);
        if (!proof.GetProperty("Passed").GetBoolean() ||
            !packHash.Equals(proof.GetProperty("PackSha256").GetString(), StringComparison.OrdinalIgnoreCase) ||
            !catalogueHash.Equals(proof.GetProperty("ComponentCatalogueSha256").GetString(), StringComparison.OrdinalIgnoreCase) ||
            !proof.GetProperty("SourceVoiceWritesObserved").GetBoolean() ||
            proof.GetProperty("ContinuousDspHistoryIdentityClaimed").GetBoolean())
            throw new InvalidDataException("Component audio conversion proof differs.");
        var catalogue = JsonSerializer.Deserialize<PcNativeEffectAudioData>(File.ReadAllBytes(componentCatalogue))
            ?? throw new InvalidDataException("Missing component catalogue.");
        catalogue.Validate();
        if (catalogue.Commands.Length == 0) throw new InvalidDataException("Empty converted component catalogue.");
        var bank = new PcAudioBank(audioPack, deferSamples: true);
        catalogue.ValidateBank(bank);
        // The receipt hashes the whole bank. Decode/check the actual component
        // payloads referenced here without reloading every unrelated old clip.
        foreach (var part in catalogue.Commands.SelectMany(command => command.Parts).DistinctBy(part => part.Cue))
            _ = bank.Clip(part.Cue).Samples;
        byte[] json;
        using (var archive = ZipFile.OpenRead(previous))
        using (var stream = (archive.GetEntry("game.json") ?? throw new InvalidDataException("Missing PC manifest.")).Open())
        using (var buffer = new MemoryStream())
        {
            stream.CopyTo(buffer);
            json = buffer.ToArray();
        }
        var identity = Hash(json);
        var data = JsonNode.Parse(json) as JsonObject ?? throw new InvalidDataException("Invalid PC manifest.");
        if (data["NativeFiniteAudio"]?.Deserialize<PcNativeFiniteAudioData>() is { } finite)
            PcNativeFiniteAudioData.ValidateBank(new() { NativeFiniteAudio = finite }, bank);
        var music = battleContext ? proof.GetProperty("MusicContext").GetString() : null;
        if (battleContext && (music is not ("music-2-01" or "music-2-06" or "music-2-07") ||
            !proof.GetProperty("OutputMaskOnly").GetBoolean()))
            throw new InvalidDataException("Missing source battle instrument context.");
        if (battleContext) PcNativeEffectAudioData.RequireMusic6Stem(catalogue, bank, music!);
        var property = battleContext ? "BattleEffectAudio" : "NativeEffectAudio";
        var profiles = data["BattleEffectAudioByMusic"] as JsonObject ?? new();
        var byScore = music is "music-2-06" or "music-2-07";
        var previousCatalogue = byScore ? profiles[music!] : data[property];
        var retainedThroughBase = 0;
        var retainedBase = data["NativeEffectAudio"]?.Deserialize<PcNativeEffectAudioData>();
        if (previousCatalogue?.Deserialize<PcNativeEffectAudioData>() is { } earlier)
        {
            earlier.Validate();
            foreach (var command in earlier.Commands)
            {
                var current = catalogue.Commands.SingleOrDefault(value => value.Command == command.Command);
                if (current is null) throw new InvalidDataException("A previous component command was removed.");
                if (!PcNativeEffectAudioData.Equal(command, current))
                {
                    if (!battleContext || retainedBase?.Commands.Any(value => PcNativeEffectAudioData.Equal(command, value)) != true)
                        throw new InvalidDataException("A previous component definition was not retained.");
                    retainedThroughBase++;
                }
            }
        }
        if (byScore)
        {
            profiles[music!] = JsonSerializer.SerializeToNode(catalogue);
            if (data["BattleEffectAudioByMusic"] is null) data["BattleEffectAudioByMusic"] = profiles;
        }
        else data[property] = JsonSerializer.SerializeToNode(catalogue);
        var ancestors = data["PreviousContentIdentities"]?.Deserialize<string[]>() ?? [];
        data["PreviousContentIdentities"] = JsonSerializer.SerializeToNode(ancestors.Append(identity).Distinct(StringComparer.Ordinal).ToArray());
        var outputJson = JsonSerializer.SerializeToUtf8Bytes(data);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        try
        {
            File.Copy(previous, partial);
            using (var archive = ZipFile.Open(partial, ZipArchiveMode.Update))
            {
                archive.GetEntry("game.json")!.Delete();
                using var stream = archive.CreateEntry("game.json", CompressionLevel.Fastest).Open();
                stream.Write(outputJson);
            }
            using (var loaded = new PcContent(partial))
            {
                var selected = byScore ? loaded.Data.BattleEffectAudioByMusic?.GetValueOrDefault(music!) :
                    battleContext ? loaded.Data.BattleEffectAudio : loaded.Data.NativeEffectAudio;
                if (selected?.Commands.Length != catalogue.Commands.Length)
                    throw new InvalidDataException("Component catalogue did not reload.");
            }
            if (FileHash(audioPack) != packHash || FileHash(componentCatalogue) != catalogueHash)
                throw new InvalidDataException("A component input changed during publication.");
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
            ParentIdentity = identity, ContentIdentity = Hash(outputJson), AudioPackSha256 = packHash,
            ComponentCatalogueSha256 = catalogueHash, ExportReceiptSha256 = FileHash(exportReceipt),
            MusicContext = music, RetainedThroughBaseDefinitions = retainedThroughBase,
            Commands = catalogue.Commands.Length, PcmParts = catalogue.Commands.Sum(command => command.Parts.Length),
            OldArchivePayloadEntriesPreserved = true, ExistingFinitePhrasesPreferred = true,
            RuntimeRomRequired = false, RuntimeSpcRequired = false, RuntimeNativeLibraryRequired = false,
            ContinuousDspHistoryIdentityClaimed = false
        }, new JsonSerializerOptions { WriteIndented = true }));
    }

    private static string FileHash(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream));
    }
    private static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));
}
