namespace DbzLotss.RemakeCore.Content;

public sealed class ContentInventorySaveState
{
    public string PackId { get; set; } = "";

    public long Currency { get; set; }

    public Dictionary<string, int> Items { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public Dictionary<string, Dictionary<string, string>> Equipment { get; set; }
        = new(StringComparer.OrdinalIgnoreCase);
}
