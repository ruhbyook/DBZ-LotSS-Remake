namespace DbzLotss.RemakeRuntime;

public enum PcSearchPreparation { None, Item, DamageTrap, Money, Theft }
public sealed record PcSearchDefinition(int Id,PcSearchPreparation Preparation,int? Item,int? Flag,bool SetBefore,int FirstMessage,int RepeatMessage,bool AlwaysSet=false);
public sealed class PcSearchData
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string[]? ExplosionImages { get; set; }
    public PcSearchDefinition[] Objects { get; set; }=[];
    public string[] OpenedImages { get; set; }=[];
    public static void Validate(PcGameData data)
    {
        if(data.Search is not{} s||s.Objects is null||s.Objects.Length!=51||s.Objects.Any(x=>x is null)||!s.Objects.Select(x=>x.Id).SequenceEqual(Enumerable.Range(160,51))||s.OpenedImages is null||s.OpenedImages.Length!=2||s.OpenedImages.Distinct().Count()!=2||s.OpenedImages.Any(id=>!data.Images.Any(i=>i.Id==id)))throw new InvalidDataException("Incomplete Search content.");
        if(s.ExplosionImages is not{Length:8}||s.ExplosionImages.Distinct().Count()!=8||s.ExplosionImages.Any(id=>!data.Images.Any(i=>i.Id==id)))throw new InvalidDataException("Incomplete Search explosion images.");
        foreach(var o in s.Objects)
            if(!Enum.IsDefined(o.Preparation)||o.Flag is <0 or >31||o.SetBefore&&o.Flag is null||(o.Preparation==PcSearchPreparation.Item)!=(o.Item is not null)||o.Item is{} item&&!data.Items.Any(i=>i.Id==item)||!data.Messages.Any(m=>m.Id==o.FirstMessage)||!data.Messages.Any(m=>m.Id==o.RepeatMessage))throw new InvalidDataException("Invalid Search object definition.");
    }
}
public sealed class PcSearchObjectChanges
{
    public int Map { get; set; }
    public HashSet<int> Opened { get; set; }=[];
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public HashSet<int>? Removed { get; set; }
}
public sealed class PcSearchState
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool CrankPrompt {get;set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool InteriorTreasure { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcSearchEffect? Effect { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool EmptyTheft { get; set; }
    public int Object { get; set; }
    public int Map { get; set; }
    public int X { get; set; }
    public int Y { get; set; }
    public int Facing { get; set; }
    public int Message { get; set; }
    public int? Item { get; set; }
    public int? StolenSlot { get; set; }
    public PcInventoryItem? StolenEntry { get; set; }
    public int TrapRank { get; set; }
    public int TrapDamage { get; set; }
}
