namespace DbzLotss.RemakeCore.Content;

public sealed class ContentMapPresentationAssets
{
    public ContentMapPresentationAssets(
        string mapId,
        ResolvedContentAsset? background,
        ResolvedContentAsset? music,
        IReadOnlyDictionary<string, ResolvedContentAsset> nodeSprites)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(mapId);

        MapId = mapId;
        Background = background;
        Music = music;
        NodeSprites = nodeSprites ?? throw new ArgumentNullException(nameof(nodeSprites));
    }

    public string MapId { get; }

    public ResolvedContentAsset? Background { get; }

    public ResolvedContentAsset? Music { get; }

    public IReadOnlyDictionary<string, ResolvedContentAsset> NodeSprites { get; }
}
