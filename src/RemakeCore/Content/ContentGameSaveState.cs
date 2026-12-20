using System.Text.Json.Serialization;

namespace DbzLotss.RemakeCore.Content;

public sealed class ContentGameSaveState
{
    [JsonPropertyName("$schema")]
    public string Schema { get; set; } = ContentGameSaveStore.DefaultSchema;

    public string FormatVersion { get; set; } = ContentGameSaveStore.CurrentFormatVersion;

    public string PackId { get; set; } = "";

    public string PackVersion { get; set; } = "";

    public DateTimeOffset SavedAtUtc { get; set; } = DateTimeOffset.UtcNow;

    public ContentProgressionSaveState Progression { get; set; } = new();

    public ContentInventorySaveState? Inventory { get; set; }

    public ContentMapSaveState? Map { get; set; }

    public ContentBattleSaveState? Battle { get; set; }
}
