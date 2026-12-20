namespace DbzLotss.RemakeRuntime;

// Resolved native title tiles/layouts. Cold Mode7/attract-loop ownership is
// deliberately not implied by the qualified Mode1 animation component.
public sealed class PcTitleArtwork
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcTitleSequenceAsset? Sequence {get;set;}
    public byte[] Logo {get;set;}=[];
    public byte[] LogoMap {get;set;}=[];
    public byte[] Subtitle {get;set;}=[];
    public byte[] Copyright {get;set;}=[];
    public byte[] CopyrightMap {get;set;}=[];
    public byte[] Objects {get;set;}=[];
    public ushort[] PaletteBefore {get;set;}=[];
    public ushort[] PaletteAfter {get;set;}=[];
    public PcTitleSprite[][] Foreground {get;set;}=[];
    public PcTitleSprite[][] Phonetics {get;set;}=[];
    public byte[] CopyrightEven {get;set;}=[];
    public byte[] CopyrightOdd {get;set;}=[];
    public static void Validate(PcTitleArtwork? a)
    {
        if(a is null)return;
        a.Sequence?.Validate();
        if(a.Logo is null||a.LogoMap is null||a.Subtitle is null||a.Copyright is null||a.CopyrightMap is null||a.Objects is null||
            a.PaletteBefore is null||a.PaletteAfter is null||a.Foreground is null||a.Phonetics is null||a.CopyrightEven is null||a.CopyrightOdd is null||
            a.Logo.Length!=0x1FA0||a.LogoMap.Length!=0x800||a.Subtitle.Length!=0xCA0||a.Copyright.Length!=0x1000||a.CopyrightMap.Length!=0x1000||a.Objects.Length!=0xA80||
            a.PaletteBefore.Length!=256||a.PaletteAfter.Length!=256||a.Foreground.Length!=27||a.Phonetics.Length!=10||a.CopyrightEven.Length!=22||a.CopyrightOdd.Length!=22||
            a.Foreground.Concat(a.Phonetics).Any(row=>row is null||row.Length>128||row.Any(p=>p.Size is not(8 or 16)||p.Tile is <0 or >511||p.Tile*32>=a.Objects.Length)))
            throw new InvalidDataException("Invalid native title artwork.");
    }
}
public sealed record PcTitleSprite(int X,int Y,int Tile,byte Attributes,int Size);
public sealed class PcTitlePresentation
{
    public int Counter {get;private set;}=512;
    public int Foreground {get;private set;}
    public int Position {get;private set;}=272;
    public int SubtitleX {get;private set;}=0xFF00;
    public int CopyrightY {get;private set;}=0xFFD0;
    public int[] Positions {get;private set;}=Enumerable.Repeat(272,10).ToArray();
    public int FrameForeground {get;private set;}
    public bool PaletteChanged {get;private set;}
    public bool FlatComponentFinished=>Counter==1;
    // 00:A36D/AC6B/AC88/ACCE: ten layouts share and update position
    // sequentially inside one frame, rather than one movement step/frame.
    public void Tick()
    {
        if(FlatComponentFinished)return;
        Counter--;FrameForeground=0;
        if(Foreground==26&&SubtitleX!=0xFFD1)SubtitleX=SubtitleX<0xFFD1?SubtitleX+8:SubtitleX-1;
        if(Position==200&&Foreground<26){FrameForeground=++Foreground;PaletteChanged=true;}
        Positions=new int[10];
        for(int i=0;i<10;i++){Positions[i]=Position;if(Position!=200&&(Counter&3)==0)Position--;}
        if(SubtitleX==0xFFD1&&CopyrightY!=8)CopyrightY=(CopyrightY+1)&65535;
    }
    // No fake idle cycle. This exact source boundary still needs the
    // separately qualified cold-prelude/attract owner before fullQA022 closure.
    public static PcTitlePresentation Settled()
    {
        var p=new PcTitlePresentation();while(!p.FlatComponentFinished)p.Tick();return p;
    }
}
