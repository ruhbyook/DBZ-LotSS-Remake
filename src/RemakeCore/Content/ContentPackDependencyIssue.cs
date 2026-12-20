namespace DbzLotss.RemakeCore.Content;

public sealed class ContentPackDependencyIssue
{
    public ContentPackDependencyIssue(
        ContentPackDependencyDefinition dependency,
        string? installedVersion)
    {
        Dependency = dependency ?? throw new ArgumentNullException(nameof(dependency));
        InstalledVersion = string.IsNullOrWhiteSpace(installedVersion) ? null : installedVersion;
    }

    public ContentPackDependencyDefinition Dependency { get; }

    public string? InstalledVersion { get; }

    public bool IsMissing => InstalledVersion is null;

    public bool IsVersionMismatch => InstalledVersion is not null;
}
