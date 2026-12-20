namespace DbzLotss.RemakeCore.Content;

public sealed class ContentPackInstallCatalog
{
    public ContentPackInstallCatalog(
        IReadOnlyList<InstalledContentPack> packs,
        IReadOnlyList<ContentPackInstallIssue> issues)
    {
        Packs = packs ?? throw new ArgumentNullException(nameof(packs));
        Issues = issues ?? throw new ArgumentNullException(nameof(issues));
    }

    public IReadOnlyList<InstalledContentPack> Packs { get; }

    public IReadOnlyList<ContentPackInstallIssue> Issues { get; }

    public bool HasProblems => Issues.Count > 0 || Packs.Any(pack => !pack.HasAllAssets);
}
