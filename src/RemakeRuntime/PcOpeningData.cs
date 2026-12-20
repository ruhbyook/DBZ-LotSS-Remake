namespace DbzLotss.RemakeRuntime;

public sealed class PcOpeningData
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcOpeningCaptionData? Caption { get; set; }
    public string[] CompatibleParentIdentities { get; set; }=[];
    public string? PreservedParentIdentity { get; set; }
    public string Backdrop { get; set; }="story/opening/raditz";
    public string[] Lines { get; set; }=[];
    public PcOpeningHead[] Heads { get; set; }=[];
    public byte[] Sine { get; set; }=[];
    public int[] ZoomThresholds { get; set; }=[];
    public byte[] ZoomSteps { get; set; }=[];
    public byte[] FadeIn { get; set; }=[];
    public byte[] FadeOut { get; set; }=[];
    public byte[] FieldFade { get; set; }=[];
    public int InitialAngle { get; set; }
    public int PaletteZero { get; set; }
    public int Music { get; set; }
}
public sealed record PcOpeningHead(string Image,int X,int Y);
