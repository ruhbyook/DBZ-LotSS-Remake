using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeCore.Content;

public sealed class ContentAssetResolver
{
    private readonly ContentPackRuntimeCatalog runtime;
    private readonly string rootDirectory;

    public ContentAssetResolver(ContentPackRuntimeCatalog runtime, string rootDirectory)
    {
        ArgumentNullException.ThrowIfNull(runtime);
        ArgumentException.ThrowIfNullOrWhiteSpace(rootDirectory);

        this.runtime = runtime;
        this.rootDirectory = NormalizeDirectory(rootDirectory);
    }

    public static ContentAssetResolver FromPackPath(ContentPackRuntimeCatalog runtime, string packPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(packPath);
        return new ContentAssetResolver(
            runtime,
            Path.GetDirectoryName(Path.GetFullPath(packPath)) ?? Directory.GetCurrentDirectory());
    }

    public static ContentAssetResolver FromPackDirectory(ContentPackRuntimeCatalog runtime, string packDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(packDirectory);
        return new ContentAssetResolver(runtime, packDirectory);
    }

    public static ContentAssetResolver FromInstalledPack(InstalledContentPack installedPack)
    {
        ArgumentNullException.ThrowIfNull(installedPack);
        return installedPack.CreateAssetResolver();
    }

    public ResolvedContentAsset ResolveSprite(string spriteRef)
    {
        var sprite = runtime.GetSprite(spriteRef);
        return new ResolvedContentAsset(
            "sprite",
            sprite.Id,
            sprite.Kind,
            sprite.Path,
            ResolveFullPath(sprite.Path),
            sprite.MimeType,
            frameWidth: sprite.FrameWidth,
            frameHeight: sprite.FrameHeight,
            frames: sprite.Frames,
            animations: sprite.Animations);
    }

    public ResolvedContentAsset ResolveSound(string soundRef)
    {
        var sound = runtime.GetSound(soundRef);
        return new ResolvedContentAsset(
            "sound",
            sound.Id,
            sound.Kind,
            sound.Path,
            ResolveFullPath(sound.Path),
            sound.MimeType,
            volume: sound.Volume,
            loop: sound.Loop,
            startMs: sound.StartMs,
            endMs: sound.EndMs);
    }

    public ResolvedContentAsset? ResolveEvent(ContentEffectEvent effectEvent)
    {
        ArgumentNullException.ThrowIfNull(effectEvent);

        return effectEvent.Kind switch
        {
            ContentEffectEventKind.SpriteRequested => ResolveSprite(effectEvent.SpriteId),
            ContentEffectEventKind.SoundRequested => ResolveSound(effectEvent.SoundId),
            _ => null
        };
    }

    public ContentMapPresentationAssets ResolveMapPresentationAssets(MapDefinition map)
    {
        ArgumentNullException.ThrowIfNull(map);

        var nodeSprites = new Dictionary<string, ResolvedContentAsset>(StringComparer.OrdinalIgnoreCase);
        foreach (var node in map.Nodes)
        {
            if (!string.IsNullOrWhiteSpace(node.SpriteRef))
            {
                nodeSprites[node.Id] = ResolveSprite(node.SpriteRef);
            }
        }

        return new ContentMapPresentationAssets(
            map.Id,
            string.IsNullOrWhiteSpace(map.BackgroundSpriteRef)
                ? null
                : ResolveSprite(map.BackgroundSpriteRef),
            string.IsNullOrWhiteSpace(map.MusicSoundRef)
                ? null
                : ResolveSound(map.MusicSoundRef),
            nodeSprites);
    }

    public IEnumerable<ResolvedContentAsset> ResolveAll(ContentPack pack)
    {
        ArgumentNullException.ThrowIfNull(pack);

        foreach (var sprite in pack.Sprites)
        {
            yield return ResolveSprite(sprite.Id);
        }

        foreach (var sound in pack.Sounds)
        {
            yield return ResolveSound(sound.Id);
        }
    }

    public IEnumerable<ResolvedContentAsset> FindMissingAssets(ContentPack pack)
    {
        foreach (var asset in ResolveAll(pack))
        {
            if (!File.Exists(asset.FullPath))
            {
                yield return asset;
            }
        }
    }

    private string ResolveFullPath(string relativePath)
    {
        var fullPath = Path.GetFullPath(Path.Combine(rootDirectory, relativePath));
        if (!fullPath.StartsWith(rootDirectory, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException($"Asset path '{relativePath}' resolved outside the content pack root.");
        }

        return fullPath;
    }

    private static string NormalizeDirectory(string directory)
    {
        var fullPath = Path.GetFullPath(directory)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        return fullPath + Path.DirectorySeparatorChar;
    }
}
