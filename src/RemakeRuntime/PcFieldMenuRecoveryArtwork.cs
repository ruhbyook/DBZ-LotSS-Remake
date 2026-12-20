using System.Text.Json.Serialization;

namespace DbzLotss.RemakeRuntime;

public sealed partial class PcFieldMenuArtwork
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ushort[]? RecoveryTemplate { get; set; }
}
