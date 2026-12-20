namespace DbzLotss.RemakeRuntime;

public sealed class PcVegetaDepartureData
{
    public static IReadOnlyList<string> RequiredImages { get; }=["story/departure/vegeta/0","story/departure/vegeta/6","story/departure/vegeta/7","story/departure/kai/0","story/departure/kai/1","story/departure/goku","story/departure/pod","story/departure/cutaway-object"];
    public PcStorySetting Setting { get; set; }=new(7,5,768,768,880,904,1);
    public PcStoryActor Vegeta { get; set; }=new(19,112,96,128);
    public PcStoryActor Pod { get; set; }=new(22,904,736,0);
    public PcStoryActor KingKai { get; set; }=new(18,128,96,0);
    public PcStoryActor CutawayObject { get; set; }=new(23,368,608,0);
    public int Caption { get; set; }
    public int NextCinematic { get; set; }
    public byte[] FadeOut { get; set; }=[];
    public string[] Images { get; set; }=[];
}
public sealed class PcVegetaDepartureState
{
    public int PodY { get; set; }
    public int VegetaX { get; set; }
    public PcDialogueState? HiddenDialogue { get; set; }
    public int[] StoredOrder { get; set; }=[];
}
