using System.Text;

namespace DbzLotss.RemakeCore.Content;

public static class ContentPackTemplateReadme
{
    public static string Create(
        ContentPack pack,
        string template,
        string packFileName = "content-pack.json",
        int? recommendedRounds = null)
    {
        ArgumentNullException.ThrowIfNull(pack);
        ArgumentException.ThrowIfNullOrWhiteSpace(template);
        ArgumentException.ThrowIfNullOrWhiteSpace(packFileName);

        var normalizedTemplate = ContentPackTemplates.NormalizeTemplate(template);
        var title = string.IsNullOrWhiteSpace(pack.Metadata.Name)
            ? pack.Metadata.PackId
            : pack.Metadata.Name;
        var rounds = recommendedRounds ??
            (normalizedTemplate == ContentPackTemplates.AdvancedTemplate ? 16 : 10);
        var bundleName = Path.ChangeExtension(packFileName, ".zip");

        var builder = new StringBuilder();
        builder.AppendLine($"# {title}");
        builder.AppendLine();
        builder.AppendLine($"Pack ID: `{pack.Metadata.PackId}`");
        builder.AppendLine($"Template: `{normalizedTemplate}`");
        builder.AppendLine();
        builder.AppendLine("This content pack is asset-free. Replace each placeholder path with art and audio files you own or have permission to use.");
        builder.AppendLine();
        builder.AppendLine("## Asset Checklist");
        builder.AppendLine();
        AppendSprites(builder, pack.Sprites);
        builder.AppendLine();
        AppendSounds(builder, pack.Sounds);
        builder.AppendLine();
        builder.AppendLine("## Validate And Bundle");
        builder.AppendLine();
        builder.AppendLine("Run these from this pack folder after adding assets:");
        builder.AppendLine();
        builder.AppendLine("```powershell");
        builder.AppendLine($"PackTool assets \"{packFileName}\" --missing");
        builder.AppendLine($"PackTool validate \"{packFileName}\" --check-assets");
        builder.AppendLine($"PackTool check \"{packFileName}\" --check-assets --rounds {rounds}");
        builder.AppendLine($"PackTool doctor \"{packFileName}\" --rounds {rounds}");
        builder.AppendLine($"PackTool bundle \"{packFileName}\" \"{bundleName}\" --force");
        builder.AppendLine("```");
        builder.AppendLine();
        builder.AppendLine("After installing the tool package, use `lotss-pack` in place of `PackTool`.");
        builder.AppendLine();
        builder.AppendLine("Keep ROM files, extracted art, copied music, screenshots, copied dialogue, and embedded binary/base64 payloads out of this folder.");
        return builder.ToString();
    }

    private static void AppendSprites(StringBuilder builder, IEnumerable<SpriteAsset> sprites)
    {
        builder.AppendLine("### Sprites");
        var any = false;
        foreach (var sprite in sprites.OrderBy(sprite => sprite.Path, StringComparer.OrdinalIgnoreCase))
        {
            any = true;
            builder.Append("- [ ] `").Append(sprite.Path).Append("`");
            AppendKind(builder, sprite.Kind);
            builder.Append(" (`").Append(sprite.Id).Append("`)");
            if (sprite.FrameWidth > 0 && sprite.FrameHeight > 0)
            {
                builder.Append(" ").Append(sprite.FrameWidth).Append('x').Append(sprite.FrameHeight);
            }

            if (sprite.Frames.Count > 0)
            {
                builder.Append(", ").Append(sprite.Frames.Count).Append(" frame(s)");
            }

            if (sprite.Animations.Count > 0)
            {
                builder.Append(", animations: ");
                builder.Append(string.Join(", ", sprite.Animations.Select(animation => animation.Id)));
            }

            builder.AppendLine();
        }

        if (!any)
        {
            builder.AppendLine("- None.");
        }
    }

    private static void AppendSounds(StringBuilder builder, IEnumerable<SoundAsset> sounds)
    {
        builder.AppendLine("### Sounds");
        var any = false;
        foreach (var sound in sounds.OrderBy(sound => sound.Path, StringComparer.OrdinalIgnoreCase))
        {
            any = true;
            builder.Append("- [ ] `").Append(sound.Path).Append("`");
            AppendKind(builder, sound.Kind);
            builder.Append(" (`").Append(sound.Id).Append("`)");
            if (sound.Loop)
            {
                builder.Append(", loop");
            }

            if (sound.Volume != 1)
            {
                builder.Append(", volume ").Append(sound.Volume.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture));
            }

            if (sound.StartMs > 0 || sound.EndMs > 0)
            {
                builder.Append(", clip ").Append(sound.StartMs).Append("ms");
                if (sound.EndMs > 0)
                {
                    builder.Append('-').Append(sound.EndMs).Append("ms");
                }
            }

            builder.AppendLine();
        }

        if (!any)
        {
            builder.AppendLine("- None.");
        }
    }

    private static void AppendKind(StringBuilder builder, string kind)
    {
        if (!string.IsNullOrWhiteSpace(kind))
        {
            builder.Append(" - ").Append(kind);
        }
    }
}
