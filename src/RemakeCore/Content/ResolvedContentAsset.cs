namespace DbzLotss.RemakeCore.Content;

public sealed class ResolvedContentAsset
{
    public ResolvedContentAsset(
        string assetType,
        string id,
        string kind,
        string relativePath,
        string fullPath,
        string mimeType,
        int frameWidth = 0,
        int frameHeight = 0,
        IReadOnlyList<SpriteFrameRect>? frames = null,
        IReadOnlyList<SpriteAnimation>? animations = null,
        double volume = 1,
        bool loop = false,
        int startMs = 0,
        int endMs = 0)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(assetType);
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentException.ThrowIfNullOrWhiteSpace(relativePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(fullPath);

        AssetType = assetType;
        Id = id;
        Kind = kind;
        RelativePath = relativePath;
        FullPath = fullPath;
        MimeType = mimeType;
        FrameWidth = frameWidth;
        FrameHeight = frameHeight;
        Frames = frames ?? Array.Empty<SpriteFrameRect>();
        Animations = animations ?? Array.Empty<SpriteAnimation>();
        Volume = volume;
        Loop = loop;
        StartMs = startMs;
        EndMs = endMs;
    }

    public string AssetType { get; }

    public string Id { get; }

    public string Kind { get; }

    public string RelativePath { get; }

    public string FullPath { get; }

    public string MimeType { get; }

    public int FrameWidth { get; }

    public int FrameHeight { get; }

    public IReadOnlyList<SpriteFrameRect> Frames { get; }

    public IReadOnlyList<SpriteAnimation> Animations { get; }

    public double Volume { get; }

    public bool Loop { get; }

    public int StartMs { get; }

    public int EndMs { get; }
}
