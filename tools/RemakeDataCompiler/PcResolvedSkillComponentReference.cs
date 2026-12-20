using System.Security.Cryptography;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

// Shared offline component collection. Skill-specific setup is supplied by its
// independently qualified owner. No whole body/venue pictures enter the clip.
public sealed class PcResolvedSkillComponentReference(int player,int enemy,Func<byte[],int,byte[]?,string> texture)
{
    public sealed record BodyFrame(int Identity,int Pose,int Flags,int Family,int Fade,int Columns,bool Hidden,string PaletteSha256);
    public sealed record ComponentFrame(BodyFrame Left,BodyFrame Right,int FrontEnd,int ActorEnd,int BackEnd,int FinalEnd,int TerrainMask,int PulseLeft,int PulseRight,string DynamicLayerSha256,PcBattleBackdrop Backdrop);
    public sealed record Evidence(int Frames,int MaximumNonbodySprites,string[] SourceFrameHashes,string[] DrawGeometryPaletteHashes,ComponentFrame[] Components,int CompleteActorSpritesBaked,int CompleteArenaImagesBaked);
    private readonly PcSkillLayerReference dynamic=new(clipArenaHudRow:true),complete=new(ownsAllBackgrounds:true,clipArenaHudRow:true);
    private readonly List<PcEffectFrame> effects=[];
    private readonly List<PcVisualFrame> visuals=[];
    private readonly List<ComponentFrame> rows=[];
    private readonly List<string> hashes=[],geometry=[];
    private readonly byte[] columns=[255,255];
    private readonly bool[] guarded=[false,false],uploaded=[false,false];
    private readonly int?[] masks=[null,null];
    private readonly string?[] actorPalettes=[null,null];
    private readonly Dictionary<string,string?> overlays=[];
    private bool ownsBackdrop;
    private int maximum;
    private static string Hash(ReadOnlySpan<byte> bytes)=>Convert.ToHexString(SHA256.HashData(bytes));
    internal static OriginalVideoMemory InitializeArena(OriginalEffectData data,EffectVmMemory m,System.Text.Json.JsonElement context)
    {
        var video=new OriginalVideoMemory();var scratch=new EffectVmMemory(new byte[0x20000]);new OriginalGraphicsResourceLoader(data,scratch).LoadPlanar(0x08EB84,0x9000);
        foreach(var destination in new ushort[]{0x0F70,0x1F70}){video.SetVramAddress(destination,0x80);for(var i=0;i<scratch.ReadWord(0x89);i++)video.WriteVramPort((i&1)!=0,(byte)scratch.ReadByte(0x9000+i));}
        for(var i=0;i<32;i++)m.WriteByte(0x300+i,data.ReadByte(0x10827D+i));
        var flags=context.GetProperty("Flags").GetInt32();m.WriteByte(0xAF,1);m.WriteByte(0xB1,1);m.WriteByte(0xB2,0x11);m.WriteByte(0x1A0,context.GetProperty("Map").GetInt32());m.WriteByte(0xD51,context.GetProperty("Terrain").GetInt32());m.WriteByte(0x1E7,flags);m.WriteByte(0x164B,context.GetProperty("BackgroundIndex").GetInt32());m.WriteByte(0xEA3,context.GetProperty("Encounter").GetInt32());
        new PcBattleBackgroundReference(data,m).InitializeIndex(context.GetProperty("BackgroundIndex").GetInt32(),flags);new OriginalBattleBackgroundUpload(m,video).Upload();m.WriteByte(0x715,1);return video;
    }
    public void Display(int frame,int lane,OriginalActorDisplayAndFadeTick tick)
    {if(lane is 0 or 2){uploaded[lane/2]=tick.Display.UploadedBytes.HasValue;masks[lane/2]=tick.Fade.Mask;}}
    public void Writes(int frame,IReadOnlyList<OriginalPpuWrite> writes){dynamic.Writes(frame,writes);complete.Writes(frame,writes);}
    public void Palette(int frame,EffectVmMemory m,OriginalPaletteTick tick)
    {dynamic.Palette(frame,m,tick);complete.Palette(frame,m,tick);if(tick.BackgroundUpdated)ownsBackdrop=true;}
    public void Capture(int frame,EffectVmMemory m,OriginalVideoMemory video,int frontEnd,int actorEnd,int backEnd)
    {
        if(frame!=rows.Count)throw new InvalidDataException("Resolved component frames must follow the exact source drawing clock.");
        if(m.ReadByte(0x1480)<128||m.ReadByte(0x14A0)<128)throw new NotSupportedException("This resolved normal-body owner requires an auxiliary-body plan.");
        if(m.ReadByte(0x153B)!=0||m.ReadByte(0x153C)!=0)throw new NotSupportedException("This resolved owner requires an actor palette-pulse plan.");
        if(m.ReadByte(0x1420)!=player&&m.ReadByte(0x1420)!=128||m.ReadByte(0x1460)!=enemy&&m.ReadByte(0x1460)!=128)throw new NotSupportedException("Resolved normal-body identity changed without a body plan.");
        for(var side=0;side<2;side++)
        {
            var palette=Hash(video.Cgram.Span.Slice(0x120+side*32,32));actorPalettes[side]??=palette;
            if(actorPalettes[side]!=palette)throw new NotSupportedException("Resolved body palette changed; qualify its palette plan first.");
            if(uploaded[side]){var mask=masks[side]??65535;if((mask&255)!=(mask>>8))throw new NotSupportedException("Resolved actor fade needs an indexed-color plan.");columns[side]=(byte)mask;guarded[side]=masks[side].HasValue&&m.ReadByte(0x1429+side*64)<128;}
        }
        PcEffectSprite[] Range(int start,int end)
        {
            if(start<0||end<start||end>512||((start|end)&3)!=0)throw new InvalidDataException("Invalid resolved nonbody OAM span.");var list=new List<PcEffectSprite>();
            for(var at=start;at<end;at+=4)
            {
                var high=m.ReadByte(0x600+(at>>4))>>((at&12)>>1);var x=m.ReadByte(0x400+at)|((high&1)<<8);if(x>=256)x-=512;var f=m.ReadByte(0x403+at);var size=(high&2)!=0?16:8;var pixels=PcBattleEffectReference.Texture(video,m.ReadByte(0x402+at),f,size);
                if(!Enumerable.Range(0,size*size).Any(i=>pixels[i*4+3]!=0))continue;
                list.Add(new(texture(pixels,size,null),x,m.ReadByte(0x401+at),(f&64)!=0,(f&128)!=0){Depth=(byte)(3+((f>>4)&3)*3)});
            }
            return list.ToArray();
        }
        var leftHidden=m.ReadByte(0x1420)==128;var rightHidden=m.ReadByte(0x1460)==128;var phase=m.ReadByte(0x1506);var effect=m.ReadByte(0xB7);var enabled=effect!=0x12;
        if((phase&3)==1&&effect<0x70)enabled&=effect==0x1F?m.ReadByte(0x14C1) is 0x13 or 0x17:effect<0x15||effect is 0x1A or 0x1B;
        var front=Range(0,frontEnd);var back=Range(actorEnd,backEnd);maximum=Math.Max(maximum,front.Length+back.Length);effects.Add(new(front,back){Shadows=new(enabled,!leftHidden&&m.ReadByte(0x1429)==0,!rightHidden&&m.ReadByte(0x1469)==0)});
        var key=dynamic.Key(m,video);
        if(!overlays.TryGetValue(key,out var overlay))
        {
            var(pixels,depth)=dynamic.Overlay(m,video);if(!pixels.SequenceEqual(dynamic.Reference(m,video)))throw new InvalidDataException("Resolved dynamic planes differ from the source renderer.");
            overlay=depth.Any(p=>p!=0)?texture(pixels,256,depth):null;overlays.Add(key,overlay);
        }
        var rgb=video.Cgram.Span[0]|video.Cgram.Span[1]<<8;byte Expand(int value)=>(byte)((value&31)<<3|(value&31)>>2);var backdrop=new PcBattleBackdrop(Expand(rgb),Expand(rgb>>5),Expand(rgb>>10));var terrain=dynamic.TerrainMask(m);
        visuals.Add(new([overlay],[ownsBackdrop?backdrop:null],leftHidden?(byte)0:columns[0],rightHidden?(byte)0:columns[1],!leftHidden&&guarded[0],!rightHidden&&guarded[1],terrain));
        BodyFrame Body(int side){var at=0x1420+side*64;return new(m.ReadByte(at),m.ReadByte(at+1)&127,m.ReadByte(at+2)^(m.ReadByte(at+8)==25?64:0),m.ReadByte(at+20),m.ReadByte(at+9),side==0?visuals[^1].LeftColumns:visuals[^1].RightColumns,m.ReadByte(at)==128,actorPalettes[side]!);}
        rows.Add(new(Body(0),Body(1),frontEnd,actorEnd,backEnd,m.ReadWord(0x55),terrain,m.ReadByte(0x153B),m.ReadByte(0x153C),Hash(dynamic.Reference(m,video)),backdrop));hashes.Add(Hash(complete.Reference(m,video,actors:true,fill:true)));
        using var digest=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);digest.AppendData(m.Bytes.Span.Slice(0x1420,32));digest.AppendData(m.Bytes.Span.Slice(0x1460,32));digest.AppendData(m.Bytes.Span.Slice(0x33,4));digest.AppendData(m.Bytes.Span.Slice(0x400,544));digest.AppendData(m.Bytes.Span.Slice(0x200,512));digest.AppendData(m.Bytes.Span.Slice(0x17D7,16));geometry.Add(Convert.ToHexString(digest.GetHashAndReset()));
    }
    public(PcSkillClip Clip,Evidence Proof) Complete(PcMotionClip motion)
    {
        if(motion.Frames.Length!=rows.Count)throw new InvalidDataException("Resolved source and native movie clocks disagree.");
        return(new(){Motion=motion,Effects=effects.ToArray(),Visuals=new(){Frames=visuals.ToArray()}},new(rows.Count,maximum,hashes.ToArray(),geometry.ToArray(),rows.ToArray(),0,0));
    }
}
