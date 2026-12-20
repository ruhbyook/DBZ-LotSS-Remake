namespace DbzLotss.RemakeRuntime;

public sealed class PcScouterUiData
{
    public ushort[] Analyzing { get; set; } = [];
    public ushort[] Broken { get; set; } = [];
    public Dictionary<int, PcScouterTile[]> Markers { get; set; } = [];
    public ushort[] BarPatterns { get; set; } = [];
    public Dictionary<int, int> MainScroll { get; set; } = [];
    public Dictionary<int, int> SmallScroll { get; set; } = [];

    internal static void Validate(PcScouterUiData? art)
    {
        if (art is null) return;
        if (art.Analyzing is not { Length: 1024 } || art.Broken is not { Length: 1024 } ||
            art.BarPatterns is not { Length: 12 } || art.Markers is null ||
            new[] { 0x3A, 0x3B, 0x3C }.Any(id => !art.Markers.ContainsKey(id)) ||
            art.Markers.Values.Any(rows => rows is null || rows.Any(tile => tile is null ||
                tile.Offset is < -512 or >= 1536 || (tile.Offset & 1) != 0)) ||
            art.MainScroll is null || art.SmallScroll is null ||
            art.MainScroll.Values.Concat(art.SmallScroll.Values).Any(value => (uint)value > 65535))
            throw new InvalidDataException("Invalid original Scouter display artwork.");
    }
}

public sealed record PcScouterTile(int Offset, ushort Word);
