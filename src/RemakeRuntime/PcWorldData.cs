namespace DbzLotss.RemakeRuntime;

public sealed record PcSpawn(int Map, int X, int Y, int Facing);
public sealed record PcWorldObject(int Id, int Type, int X, int Y, int HalfWidth, int HalfHeight,
    bool Enterable, int? ConsumedFlag, string? Image = null)
{
    internal PcModHouse? HouseEdit { get; init; }
    internal bool CustomExterior { get; init; }
}
public sealed record PcNpcPlacement(int Id, int Type, int X, int Y, int HalfWidth, int HalfHeight,
    int? HiddenFlag, int? TriggerCondition, int? TriggerScript, string? Image = null)
{
    internal PcModNpc? Edit { get; init; }
}
public sealed record PcWarp(int X, int Y, int DestinationMap, int DestinationX, int DestinationY, int Direction);
public sealed record PcRoom(int Door, int Map, int ExteriorMap, int ReturnX, int ReturnY,
    int SpawnX, int SpawnY, int ObjectGroup, PcNpcPlacement[] Npcs);
public sealed record PcNpcRule(string Kind, int Value, int Next = -1, int IfSet = -1);
public sealed record PcNpcDefinition(int Id, string Setup, int? SourceValue, string? SourceKind,
    int Money, PcNpcRule[] Rules, int? DirectScript = null);
public sealed record PcDialoguePage(int? Portrait, string Text, string? Speaker = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    int? Family = null);
public sealed record PcMessageOp(string Kind, int Value = 0, PcDialoguePage[]? Pages = null);
public sealed record PcMessageScript(int Id, PcMessageOp[] Operations);
public sealed record PcItemDefinition(int Id, string Name, byte Attributes, int Price, bool Priceless);
