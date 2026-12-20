namespace DbzLotss.RemakeRuntime;
// Resolved bitmap-font drawing operations,not cartridge commands or VRAM.
public sealed class PcOpeningCaptionData
{
    public int Height { get; set; }=239;
    public int FirstRow { get; set; }=159;
    public PcOpeningCaptionPage[] Pages { get; set; }=[];
    internal static void Validate(PcGameData data)
    {
        var opening=data.Opening;var d=opening?.Caption;
        if(d is not{Height:239,FirstRow:159,Pages.Length:7}||opening!.CompatibleParentIdentities is not{Length:>0} parents||parents.Any(id=>!data.PreviousContentIdentities.Contains(id))||!parents.Contains(opening.PreservedParentIdentity!))throw new InvalidDataException("Incomplete native caption assets.");
        var images=data.Images.ToDictionary(i=>i.Id);
        bool Cell(PcCaptionCell? c)=>c is not null&&c.X is >=0 and <=248&&(c.X&7)==0&&c.Y is >=159 and <=231&&((c.Y+1)&7)==0&&images.TryGetValue(c.Image,out var image)&&image.Width==8&&image.Height==8;
        if(!d.Pages.Select(p=>p.SetupTicks).SequenceEqual(new[]{8,0,0,8,0,8,0})||d.Pages.Any(p=>p.Border is null||p.Border.Length>1024||p.Steps is not{Length:>0 and <=256}||p.Arrows is not{Length:2}||p.Border.Concat(p.Arrows).Any(c=>!Cell(c))||p.Steps.Any(s=>s is null||s.Cells is null||s.Cells.Length>8||s.Cells.Any(c=>!Cell(c)))))throw new InvalidDataException("Invalid native bitmap-font page.");
    }
}
public sealed class PcOpeningCaptionPage
{
    public int SetupTicks { get; set; }
    public PcCaptionCell[] Border { get; set; }=[];
    public PcCaptionStep[] Steps { get; set; }=[];
    public PcCaptionCell[] Arrows { get; set; }=[];
}
public sealed record PcCaptionCell(string Image,int X,int Y);
public sealed record PcCaptionStep(PcCaptionCell[] Cells,bool StopTick);
