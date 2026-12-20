namespace DbzLotss.RemakeCore.Content;

public sealed class ContentBattleSaveIssue
{
    public ContentBattleSaveIssue(string path, string message)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);

        Path = path;
        Message = message;
    }

    public string Path { get; }

    public string Message { get; }
}
