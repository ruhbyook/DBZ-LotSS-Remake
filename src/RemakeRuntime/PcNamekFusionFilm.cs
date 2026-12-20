namespace DbzLotss.RemakeRuntime;

// Display artwork and finite clock operations resolved offline. No original
// machine, executable instructions or player state is present in this data.
public sealed class PcNamekFusionFilmFrame
{
    public int Picture { get; set; }=-1;
    public int Overlay { get; set; }=-1;
    public bool WhiteMap { get; set; }
    public bool Dim { get; set; }=true;
    public bool Portraits { get; set; }=true;
    public byte Brightness { get; set; }=15;
    public byte Mosaic { get; set; }=1;
    public byte Clock { get; set; }=1;
    public byte Counter { get; set; }=1;
}
public sealed class PcNamekFusionFilmData
{
    public byte[][] Pictures { get; set; }=[];
    public PcNamekFusionFilmFrame[] First { get; set; }=[];
    public PcNamekFusionFilmFrame[] Special { get; set; }=[];
    public PcNamekFusionFilmFrame[] Regular { get; set; }=[];
    public void Validate()
    {
        if(Pictures is not{Length:>0 and<=800}||Pictures.Any(p=>p is not{Length:256*239*4})||First is not{Length:190}||Special is not{Length:591}||Regular is not{Length:192}||
            First.Concat(Special).Concat(Regular).Any(f=>f is null||f.Picture < -1||f.Overlay < -1||f.Picture>=Pictures.Length||f.Overlay>=Pictures.Length||f.Brightness>15||f.Mosaic is <1 or >16||f.Clock>2||f.Counter>2))
            throw new InvalidDataException("Invalid complete Namekian fusion display.");
    }
}
public sealed partial class PcSession
{
    private PcNamekFusionFilmFrame? NamekFusionPicture
    {
        get
        {
            if(State.Story?.NamekFusion is not{Cadence:1} n)return null;
            return n.Phase==PcNamekFusionPhase.FirstFusionMovie?Data.FirstFrieza.NamekFusionFilm!.First[n.Timer]:
                n.Phase==PcNamekFusionPhase.SpecialFusionMovie?Data.FirstFrieza.NamekFusionFilm!.Special[n.Timer]:n.Phase==PcNamekFusionPhase.DendeFusionMovie?Data.FirstFrieza.NamekFusionFilm!.Regular[n.Timer]:null;
        }
    }
    internal bool? NamekFusionPortraits=>NamekFusionPicture?.Portraits??
        (State.Story?.NamekFusion is{} n?(bool?)(n.Cadence==0||n.Phase!=PcNamekFusionPhase.Outcome||QuestFlag(3)||n.PortraitOrder is not null):null);
    internal bool? NamekFusionDim=>NamekFusionPicture?.Dim??(State.Story?.NamekFusion is not null?(bool?)false:null);
    internal IReadOnlyList<PcFighter>? NamekFusionPortraitParty=>State.Story?.NamekFusion?.PortraitOrder is{} order?
        order.Select(id=>State.StoredParty.Single(p=>(p.RosterIdentity??p.Curve)==id)).ToArray():null;
    internal bool NamekFusionHideNamekians=>State.Story?.NamekFusion is{Cadence:1,Phase:PcNamekFusionPhase.FirstFusionMovie,Timer:>=140};
    internal bool NamekFusionMapWhite=>NamekFusionPicture?.WhiteMap==true;
    internal int NamekFusionMapMosaic=>NamekFusionPicture?.Mosaic??1;
    private void RemoveFusionNamekian(int flag)
    {
        QuestFlag(flag,true);State.NamekField??=new();
        State.NamekField.RemovedNpcs.UnionWith(Data.Map(24).Npcs.Where(p=>p.Type==39&&p.HiddenFlag==flag).Select(p=>p.Id));
    }
    private bool TickNamekFusionFilm()
    {
        if(NamekFusionPicture is not{} frame)return false;
        var n=State.Story!.NamekFusion!;var prior=FieldDrawClock;var counter=FrameCounter;State.Ticks++;
        var next=frame.Clock switch{0=>prior,1=>prior+1,_=>((prior+2)&~255L)-2};
        State.FieldClockOffset=checked((int)(next-State.Ticks));
        var nextCounter=frame.Counter switch{0=>counter,1=>unchecked((ushort)(counter+1)),_=>unchecked((ushort)(counter&0xff00))};
        State.FrameCounterOffset=unchecked((ushort)(nextCounter-State.Ticks));n.Timer++;
        if(n.Phase==PcNamekFusionPhase.FirstFusionMovie)
        {
            if(n.Timer==17)GrantNamekFusionLevels(n.Parameter);
            if(n.Timer==138&&QuestFlag(154)&&n.Parameter>=4)QuestFlag(7,true);
            if(n.Timer==140)RemoveFusionNamekian(16);
            if(n.Timer==142)RemoveFusionNamekian(17);
            if(n.Timer==190)FusionMessage(PcNamekFusionPhase.DendeOffer,267);
        }
        else
        {
            if(n.Timer==51)
            {
                n.PortraitOrder=State.Party.Select(p=>(p.RosterIdentity??p.Curve)!.Value).ToArray();
                StoreActiveParty();State.Party.RemoveAll(p=>(p.RosterIdentity??p.Curve)==11&&p.ToRecord(Data).SlotFlags>=192);
            }
            if(n.Phase==PcNamekFusionPhase.SpecialFusionMovie)
            {
                if(n.Timer==58){n.PortraitOrder=null;State.LastMovedTick=-1;}
                if(n.Timer==577)ApplySpecialNamekFusion();
                if(n.Timer==591)FusionMessage(PcNamekFusionPhase.Outcome,269);
            }
            else
            {
                if(n.Timer==178)GrantNamekFusionLevels(1);
                if(n.Timer==192)FusionMessage(PcNamekFusionPhase.Outcome,268);
            }
        }
        return true;
    }
    internal byte[]? RenderNamekFusionFilm()
    {
        if(NamekFusionPicture is not{} frame)return null;
        var data=Data.FirstFrieza.NamekFusionFilm!;
        if(frame.Picture>=0)return (byte[])data.Pictures[frame.Picture].Clone();
        var pixels=PcBoboReturnRenderer.Fade(PcFieldRenderer.Render(this,256,239),frame.Brightness);
        if(frame.Overlay>=0)
        {
            var overlay=data.Pictures[frame.Overlay];
            for(var at=0;at<pixels.Length;at+=4)if(overlay[at+3]!=0)overlay.AsSpan(at,4).CopyTo(pixels.AsSpan(at,4));
        }
        return pixels;
    }
}
