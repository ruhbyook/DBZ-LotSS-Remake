namespace DbzLotss.RemakeRuntime;
public sealed class PcSecondEndingData
{
    public PcSecondEndingVisualData? Native { get; set; }
    public PcEndingBackdrop[] Scenes { get; set; }=[];
    public string Frame { get; set; }="";
    public string Font { get; set; }="";
    public string[] Stars { get; set; }=[];
    public string SmallShip { get; set; }="";
    public PcEndingCredit[] Credits { get; set; }=[];
}
public sealed record PcEndingBackdrop(string Ground,string Sky,byte[] Backdrop,string[] Sprites);
