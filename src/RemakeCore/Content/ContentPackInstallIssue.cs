namespace DbzLotss.RemakeCore.Content;

public sealed class ContentPackInstallIssue
{
    public ContentPackInstallIssue(string directory, string manifestPath, string message)
    {
        Directory = directory ?? throw new ArgumentNullException(nameof(directory));
        ManifestPath = manifestPath ?? throw new ArgumentNullException(nameof(manifestPath));
        Message = message ?? throw new ArgumentNullException(nameof(message));
    }

    public string Directory { get; }

    public string ManifestPath { get; }

    public string Message { get; }
}
