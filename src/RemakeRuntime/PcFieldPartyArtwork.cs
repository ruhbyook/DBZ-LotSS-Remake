namespace DbzLotss.RemakeRuntime;

public sealed partial class PcFieldMenuArtwork
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcFieldPartyArtwork? Party { get; set; }
}

public sealed class PcFieldPartyArtwork
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public ushort[]? Palette { get; set; }
    public ushort[] Grid { get; set; } = [];
    public ushort[] Detail { get; set; } = [];
    public ushort[] OrderConfirmation { get; set; } = [];
    public int[] Numbers { get; set; } = [];
    public int[] Heads { get; set; } = [];
    public int[] GridCursors { get; set; } = [];
    public int SkillCursor { get; set; }
    public ushort[][] EmptyCells { get; set; } = [];
    public Dictionary<int, ushort[]> Favorite { get; set; } = [];

    internal static void Validate(PcFieldPartyArtwork? art)
    {
        if (art is null) return;
        if (art.Palette is not null && art.Palette.Length != 32)
            throw new InvalidDataException("Invalid original Status scene palette.");
        if (art.Grid is not { Length: 1024 } || art.Detail is not { Length: 1024 } ||
            art.OrderConfirmation is not { Length: 1024 } || art.Numbers is not { Length: 9 } ||
            art.Heads is not { Length: 9 } || art.GridCursors is not { Length: 9 } ||
            art.SkillCursor < 0 || art.SkillCursor >= 2048 || (art.SkillCursor & 1) != 0 ||
            art.Numbers.Concat(art.Heads).Concat(art.GridCursors).Any(at => at < 0 || at >= 2048 || (at & 1) != 0) ||
            art.EmptyCells is not { Length: 9 } || art.EmptyCells.Any(tiles => tiles is not { Length: 1024 }) ||
            art.Favorite is null || Enumerable.Range(0, 7).Any(style => !art.Favorite.ContainsKey(style)) ||
            art.Favorite.Values.Any(tiles => tiles is not { Length: 1024 }))
            throw new InvalidDataException("Invalid original party menu artwork.");
    }
}
