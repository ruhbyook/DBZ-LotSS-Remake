namespace DbzLotss.RemakeRuntime;

public sealed class PcEarthReturnData
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcEarthDragonMovie? DragonMovie {get;set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcSaiyanArrivalMovie? ArrivalMovie {get;set;}
    public int PreludeCaption { get; set; }
    public int FollowingCaption { get; set; }
    public int[] HumanActors { get; set; } = [];
    public int EntryMessage { get; set; }
    public string[] HeadImages { get; set; } = [];
    public string HouseImage { get; set; } = "";
    public string EmergingImage { get; set; } = "";
    public string DragonImage { get; set; } = "";
    public PcStoryActor[] ArrivalActors { get; set; } = [];
}
