using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DbzLotss.RemakeCore.Content.Effects;
namespace DbzLotss.RemakeRuntime;

public sealed record PcTitleSequenceAsset(string Entry,string Sha256,int Bytes,int ColdFrames,int AttractFrames)
{
    public const string EntryName="title/sequence.pctitle";
    public void Validate(){if(Entry!=EntryName||Sha256 is not{Length:64}||!Sha256.All(Uri.IsHexDigit)||Bytes is <16 or >33554432||ColdFrames is <1 or >4096||AttractFrames is <1 or >4096)throw new InvalidDataException("Invalid native title sequence descriptor.");}
}
public sealed class PcTitleSequenceData
{
    public byte[][] Vram {get;set;}=[];
    public byte[][] Palettes {get;set;}=[];
    public byte[][] Objects {get;set;}=[];
    // Only the few Mode1 DMA-transition layers need a resolved raster;
    // moving Mode7/Mode0 scenes are rendered natively from their graphics.
    public byte[][] Mode1Transitions {get;set;}=[];
    public PcTitleSequenceFrame[] Cold {get;set;}=[];
    public PcTitleSequenceFrame[] Attract {get;set;}=[];
    // Attract leaves native VRAM/palette residency that survives the next cold
    // root; repeated cold frames must use their own resolved graphics owners.
    public PcTitleSequenceFrame[] RepeatCold {get;set;}=[];
    public PcTitleParticleLayout[] ParticleLayouts {get;set;}=[];
    public byte[] Sine {get;set;}=[];
    public int StartRebuildWaits {get;set;}
    public ushort FirstColdFinalRng {get;set;}
    public string[] SecondColdExpectedSha256 {get;set;}=[];
    public string[] ThirdColdExpectedSha256 {get;set;}=[];
    public ushort SecondColdFinalRng {get;set;}
    public ushort ThirdColdFinalRng {get;set;}
    public void Validate()
    {
        if(Vram is null||Palettes is null||Objects is null||Mode1Transitions is null||Cold is null||Attract is null||RepeatCold is null||ParticleLayouts is null||Sine is not{Length:128}||StartRebuildWaits is <1 or >64||
            Vram.Length is <1 or >256||Vram.Any(b=>b is not{Length:65536})||Palettes.Length is <1 or >256||Palettes.Any(b=>b is not{Length:512})||Objects.Length is <1 or >4096||Objects.Any(b=>b is not{Length:544})||
            Mode1Transitions.Length>128||Mode1Transitions.Any(b=>b is not{Length:244736})||Cold.Length is <1 or >4096||Attract.Length is <1 or >4096||RepeatCold.Length!=Cold.Length||ParticleLayouts.Length!=12||ParticleLayouts.Any(l=>l is null||l.Pieces is null||l.Pieces.Length>128||l.Pieces.Any(p=>p is null||p.Tile is <0 or >255||p.X is <-128 or >127||p.Y is <-128 or >127)))throw new InvalidDataException("Invalid native title sequence graphics.");
        foreach(var frame in Cold.Concat(Attract).Concat(RepeatCold))
            if(frame is null||(uint)frame.Vram>=Vram.Length||(uint)frame.Palette>=Palettes.Length||(uint)frame.Objects>=Objects.Length||frame.Mode is not(0 or 1 or 7)||frame.Screen>31||frame.Mode==7&&(frame.Screen&~17)!=0||frame.Mode==1&&(frame.Screen&~23)!=0||frame.SourceCounter is <0 or >65535||frame.Brightness>15||frame.Layers is not{Length:4}||frame.Layers.Any(l=>l is null||l.TileBase>7)||frame.View is null||frame.View.Repeat>3||frame.ScaleRows is not null&&frame.ScaleRows.Length!=239||frame.Mode==1&&(uint)frame.Mode1Transition>=Mode1Transitions.Length||frame.FixedSubtract is <0 or >31||frame.FixedAdd is <0 or >31||frame.FixedAdd!=0&&frame.FixedSubtract!=0||frame.ParticleProjects is null||frame.ParticleProjects.Length>2||frame.ParticleProjects.Any(v=>v is <0 or >65535)||frame.ExpectedPixelsSha256 is not{Length:64})throw new InvalidDataException("Invalid native title sequence frame.");
        if(SecondColdExpectedSha256 is null||SecondColdExpectedSha256.Length!=Cold.Length||SecondColdExpectedSha256.Any(s=>s is not{Length:64}))throw new InvalidDataException("Missing title repeat qualification.");
        if(ThirdColdExpectedSha256 is null||ThirdColdExpectedSha256.Length!=Cold.Length||ThirdColdExpectedSha256.Any(s=>s is not{Length:64})||RepeatCold.Where((f,i)=>f.ExpectedPixelsSha256!=SecondColdExpectedSha256[i]||f.SourceCounter!=Cold[i].SourceCounter||f.InputBoundary!=Cold[i].InputBoundary||f.PrimaryEnabled!=Cold[i].PrimaryEnabled||!f.ParticleProjects.SequenceEqual(Cold[i].ParticleProjects)).Any())throw new InvalidDataException("Missing title repeated-residency qualification.");
        if(!Cold.Any(f=>f.InputBoundary)||!Attract.Any(f=>f.InputBoundary))throw new InvalidDataException("Title sequence has no original input boundaries.");
    }
}
public sealed record PcTitleParticleLayout(bool Large,PcTitleSprite[] Pieces);
public sealed class PcTitleSequenceFrame
{
    public int Vram {get;set;}public int Palette {get;set;}public int Objects {get;set;}
    public byte Mode {get;set;}public byte Screen {get;set;}public byte ObjectSelection {get;set;}public byte Brightness {get;set;}
    public EffectMode0Layer[] Layers {get;set;}=[];public EffectMode7View View {get;set;}=new(256,0,0,256,128,120);
    public ushort[]? ScaleRows {get;set;}public int Mode1Transition {get;set;}
    public int FixedSubtract {get;set;}public byte FixedSubtractLayers {get;set;}public int FixedAdd {get;set;}public byte FixedAddLayers {get;set;}
    public bool InputBoundary {get;set;}public bool PrimaryEnabled {get;set;}public int SourceCounter {get;set;}public int[] ParticleProjects {get;set;}=[];
    public bool NativeParticles {get;set;}public string ExpectedPixelsSha256 {get;set;}="";
}
public static class PcTitleSequenceCodec
{
    private static readonly byte[] Magic="LOTSSPCTITLE1"u8.ToArray();
    public static byte[] Write(PcTitleSequenceData data)
    {
        data.Validate();var json=JsonSerializer.SerializeToUtf8Bytes(data);using var output=new MemoryStream();output.Write(Magic);using var writer=new BinaryWriter(output,Encoding.UTF8,true);writer.Write(json.Length);writer.Write(json);return output.ToArray();
    }
    public static PcTitleSequenceData Read(byte[] bytes,PcTitleSequenceAsset asset)
    {
        asset.Validate();if(bytes.Length!=asset.Bytes||Convert.ToHexString(SHA256.HashData(bytes))!=asset.Sha256)throw new InvalidDataException("Invalid native title sequence hash.");
        using var input=new MemoryStream(bytes,false);using var reader=new BinaryReader(input,Encoding.UTF8,true);
        try
        {
            if(!reader.ReadBytes(Magic.Length).AsSpan().SequenceEqual(Magic)||reader.ReadInt32()!=input.Length-input.Position)throw new InvalidDataException("Invalid native title sequence header/length.");
            var data=JsonSerializer.Deserialize<PcTitleSequenceData>(reader.ReadBytes(checked((int)(input.Length-input.Position))))??throw new InvalidDataException("Missing native title sequence.");data.Validate();
            if(data.Cold.Length!=asset.ColdFrames||data.Attract.Length!=asset.AttractFrames)throw new InvalidDataException("Title sequence clocks differ.");return data;
        }catch(EndOfStreamException error){throw new InvalidDataException("Truncated native title sequence.",error);}
    }
}
public sealed partial class PcContent
{
    private readonly object titleSequenceGate=new();private PcTitleSequenceData? titleSequence;
    public PcTitleSequenceData TitleSequence()
    {
        lock(titleSequenceGate)return titleSequence??=PcTitleSequenceCodec.Read(Read(Data.Title!.Sequence!.Entry),Data.Title.Sequence);
    }
}
