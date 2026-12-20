namespace DbzLotss.RemakeRuntime;

public sealed record PcBattleItemPanel(ushort[] Preview, ushort[] Description, PcBattleUiSprite Portrait);
public sealed record PcBattleItemArtwork(ushort[] Zeni, Dictionary<int, PcBattleItemPanel> Items)
{
    public int[] CategoryCursors { get; init; } = [];

    internal static void Validate(PcBattleItemArtwork? art)
    {
        if (art is null) return;
        if (art.Zeni is not { Length: 1024 } || art.Items is null || art.CategoryCursors is null ||
            art.CategoryCursors.Length is not (0 or 2 or 3) ||
            art.CategoryCursors.Any(offset => offset is < 0 or >= 2048 || (offset & 1) != 0) ||
            art.Items.Any(row => row.Key is < 0 or > 255 || row.Value is not { } panel ||
                panel.Preview is not { Length: 1024 } || panel.Description is not { Length: 1024 } ||
                panel.Portrait is not { } portrait || portrait.Width is < 1 or > 256 ||
                portrait.Height is < 1 or > 224 || portrait.Pixels is null ||
                portrait.Pixels.Length != portrait.Width * portrait.Height * 4 ||
                portrait.Priority is not { } priority || priority.Length != portrait.Width * portrait.Height ||
                priority.Any(value => value is not (0 or 3 or 6 or 9 or 12))))
            throw new InvalidDataException("Invalid original battle item panels.");
    }
}
