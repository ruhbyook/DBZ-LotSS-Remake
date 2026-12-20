namespace DbzLotss.RemakeRuntime;

public sealed class PcTrainingJourneyData
{
    public byte[] ExitBrightness { get; set; } = [];
    public byte[] FieldEntryBrightness { get; set; } = [];
    public string[] Backgrounds { get; set; } = [];
    public PcStoryActor[] Actors { get; set; } = [];
    public string ArrivalImage { get; set; } = "";
    public string[] ArrivalOverlays { get; set; } = [];
    public PcImageTransform[] ArrivalTransforms { get; set; } = [];
}
public sealed record PcImageTransform(int HorizontalScale, int HorizontalShear, int VerticalShear, int VerticalScale);
