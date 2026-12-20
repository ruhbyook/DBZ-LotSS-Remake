namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSave
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool OolongRoomOpen { get; set; }
}
