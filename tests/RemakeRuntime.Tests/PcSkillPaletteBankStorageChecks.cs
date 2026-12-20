using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

internal static class PcSkillPaletteBankStorageChecks
{
    internal static object Run(string configuration, string artifacts)
    {
        using var document = JsonDocument.Parse(File.ReadAllBytes(configuration));
        var pin = document.RootElement.GetProperty("Packed");
        var path = pin.GetProperty("Path").GetString()!;
        var expected = pin.GetProperty("Sha256").GetString()!;
        if (!FileSha(path).Equals(expected, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("The packed compatibility input differs from its exact pin.");
        artifacts = Path.GetFullPath(artifacts);
        if (Directory.Exists(artifacts) || File.Exists(artifacts))
            throw new IOException("Preserve previous palette-bank test artifacts.");
        var codec = PcSkillPaletteBankMalformedChecks.Run();
        using var packed = new PcContent(path);
        if (packed.Data.BattleArtwork?.Skills is not { PaletteBank: not null, PaletteAnimations: not null })
            throw new InvalidDataException("The healthy packed loader did not hydrate its native palette bank.");
        Directory.CreateDirectory(artifacts);
        var loader = PcSkillPaletteBankLoaderChecks.Run(packed, path, artifacts);
        if (!FileSha(path).Equals(expected, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("The original packed archive changed during loader tests.");
        return new { Passed = true, Codec = codec, Loader = loader, PackedIdentity = packed.Identity,
            PackedSha256 = expected, OriginalArchiveUnchanged = true,
            PublicCombatRoundsReplayed = 0, SourceFilmsRendered = 0, PcmRenders = 0,
            OriginalCpuExecuted = false, CampaignComplete = false };
    }

    private static string FileSha(string path)
    {
        using var input = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(input));
    }
}
