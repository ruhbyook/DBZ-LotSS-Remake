using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;

internal static class PcSkillPaletteBankLoaderChecks
{
    internal static object Run(PcContent packed, string packedPath, string artifacts)
    {
        var scratch = Path.Combine(artifacts, "malformed-palette-bank.pcdata");
        File.Copy(packedPath, scratch, false);
        using var original = ZipFile.OpenRead(packedPath);
        var jsonEntry = original.GetEntry("game.json")!;
        byte[] json;
        using (var stream = jsonEntry.Open())
        using (var memory = new MemoryStream()) { stream.CopyTo(memory); json = memory.ToArray(); }
        var bankEntry = original.GetEntry(PcSkillPaletteBankCodec.Entry)!;
        var refusals = new List<object>();

        void Restore(bool bankChanged)
        {
            using var zip = ZipFile.Open(scratch, ZipArchiveMode.Update);
            zip.GetEntry("game.json")!.Delete();
            using (var output = zip.CreateEntry("game.json", CompressionLevel.Fastest).Open()) output.Write(json);
            if (!bankChanged) return;
            zip.GetEntry(PcSkillPaletteBankCodec.Entry)?.Delete();
            using var input = bankEntry.Open();
            using var restored = zip.CreateEntry(PcSkillPaletteBankCodec.Entry, CompressionLevel.Fastest).Open();
            input.CopyTo(restored);
        }
        void Reject(string name, Action<JsonObject> edit, byte[]? replacement = null, string? message = null)
        {
            var root = JsonNode.Parse(json)!.AsObject();
            var skills = root["BattleArtwork"]!["Skills"]!.AsObject();
            edit(skills);
            try
            {
                using (var zip = ZipFile.Open(scratch, ZipArchiveMode.Update))
                {
                    zip.GetEntry("game.json")!.Delete();
                    using (var output = zip.CreateEntry("game.json", CompressionLevel.Fastest).Open())
                        JsonSerializer.Serialize(output, root);
                    if (replacement is not null)
                    {
                        zip.GetEntry(PcSkillPaletteBankCodec.Entry)!.Delete();
                        using var output = zip.CreateEntry(PcSkillPaletteBankCodec.Entry, CompressionLevel.Fastest).Open();
                        output.Write(replacement);
                    }
                }
                string? error = null;
                try { using var unexpected = new PcContent(scratch); }
                catch (InvalidDataException failure) { error = failure.Message; }
                if (error is null || message is not null && !error.Contains(message, StringComparison.Ordinal))
                    throw new InvalidDataException("The loader did not reject the targeted malformed branch " + name + ": " + error);
                refusals.Add(new { Name = name, Error = error });
            }
            finally { Restore(replacement is not null); }
        }

        Reject("dual inline and binary owners", skills =>
        {
            skills["PaletteAnimations"] = new JsonObject();
            skills["PaletteBank"]!["Sha256"] = new string('0', 64);
        }, message: "Ambiguous native skill palette owners.");
        Reject("descriptor SHA", skills => skills["PaletteBank"]!["Sha256"] = new string('0', 64));
        Reject("descriptor count", skills => skills["PaletteBank"]!["ClipCount"] = packed.Data.BattleArtwork!.Skills!.PaletteBank!.ClipCount + 1);
        var prefix = new byte[32];
        using (var input = bankEntry.Open()) input.ReadExactly(prefix);
        Reject("rehash-valid truncated bank", skills => skills["PaletteBank"]!["Sha256"] = Hash(prefix), prefix);

        var bank = packed.Data.BattleArtwork!.Skills!;
        var clipIndex = bank.PaletteAnimations!.Clips[0].Clip;
        var frame = new PcSkillPaletteFrame(new(null, null), [], [], new int[256]);
        var malformed = new PcSkillPaletteData
        {
            Images = [], Palettes = [new byte[512]],
            Clips = [new(clipIndex, [frame]) { Phases = PcSkillPaletteData.RequiredPhases(bank, clipIndex)
                .Select(phase => new PcSkillPalettePhase(phase, [bank.Clips[clipIndex].Motion.Frames[0]], [frame])).ToArray() }]
        };
        var encoded = PcSkillPaletteBankCodec.Write(malformed, packed.Data.Images);
        var asset = new PcSkillPaletteBankAsset(PcSkillPaletteBankCodec.Entry, Hash(encoded), packed.Data.Images.Count, 0, 1, 1);
        // This must survive codec decoding and reach existing game-data
        // validation, which compares its one frame with the retained SK1 clip.
        _ = PcSkillPaletteBankCodec.Read(encoded, asset, packed.Data.Images);
        Reject("decoded metadata reaches ordinary game validation", skills =>
            skills["PaletteBank"] = JsonSerializer.SerializeToNode(asset), encoded, "Indexed skill colours differ");
        using (var check = ZipFile.OpenRead(scratch))
        {
            using var savedJson = check.GetEntry("game.json")!.Open();
            using var savedBank = check.GetEntry(PcSkillPaletteBankCodec.Entry)!.Open();
            if (Convert.ToHexString(SHA256.HashData(savedJson)) != packed.Identity ||
                Convert.ToHexString(SHA256.HashData(savedBank)) != bank.PaletteBank!.Sha256)
                throw new InvalidDataException("The owned malformed-test archive was not restored.");
        }
        return new { Passed = true, RefusedBranches = refusals, Cases = refusals.Count,
            ScratchArchive = Path.GetFullPath(scratch), ScratchRestoredToCanonicalEntries = true,
            OriginalArchiveModified = false, DualOwnerRejectedBeforeBadHash = true, RuntimeValidationAfterHydration = true };
    }

    private static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));
}
