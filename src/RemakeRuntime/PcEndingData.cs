namespace DbzLotss.RemakeRuntime;

public sealed class PcEndingData
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcFirstEndingData? FirstCredits { get; set; }
    public PcSecondEndingData Second { get; set; }=new();
    public byte[] Backdrop { get; set; }=[];
    public string Near { get; set; }="";
    public string Far { get; set; }="";
    public string Frame { get; set; }="";
    public string Font { get; set; }="";
    public string Staff { get; set; }="";
    public string EndCard { get; set; }="";
    public string[] Sprites { get; set; }=[];
    public byte[] Bob { get; set; }=[];
    public PcEndingCredit[] Credits { get; set; }=[];
}
public sealed record PcEndingCredit(int Start,int End,int X,int Y,int Glyph);
