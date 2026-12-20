namespace DbzLotss.RemakeRuntime;

public sealed class PcEarthPartyData
{
    public string ApproachImage { get; set; } = "";
    public string[] ApproachOverlays { get; set; } = [];
    public PcArrivalFrame[] ApproachFrames { get; set; } = [];
    public PcRecruitment[] Recruits { get; set; } = [];
}
public sealed record PcArrivalFrame(PcImageTransform Matrix,int CenterX,int CenterY);
public sealed record PcRecruitment(int Script,int Npc,int[] Messages,int[] Items,int[] Curves,int[] Flags);
public sealed class PcRecruitmentState
{
    public int Script { get; set; }
    public int Step { get; set; }
}
