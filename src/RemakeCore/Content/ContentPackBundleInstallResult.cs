namespace DbzLotss.RemakeCore.Content;

public sealed class ContentPackBundleInstallResult
{
    public ContentPackBundleInstallResult(
        ContentPack pack,
        string installDirectory,
        IReadOnlyList<string> installedEntryNames)
    {
        Pack = pack ?? throw new ArgumentNullException(nameof(pack));
        InstallDirectory = installDirectory ?? throw new ArgumentNullException(nameof(installDirectory));
        InstalledEntryNames = installedEntryNames ?? throw new ArgumentNullException(nameof(installedEntryNames));
    }

    public ContentPack Pack { get; }

    public string InstallDirectory { get; }

    public IReadOnlyList<string> InstalledEntryNames { get; }
}
