using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;

// Offline sharing only. Every stored field is compared before/after sharing;
// the emitted native format and all animation values remain unchanged.
internal sealed class PcSpiritBombSceneRecords
{
    private readonly Dictionary<PcMotionFrame,PcMotionFrame> motion=[];
    private readonly Dictionary<PcEffectSprite,PcEffectSprite> sprites=[];
    private readonly Dictionary<PcEffectSprite[],PcEffectSprite[]> lists=new(new SpriteListComparer());
    private readonly Dictionary<(PcEffectSprite[],PcEffectSprite[],PcShadowState?),PcEffectFrame> effects=[];
    private readonly Dictionary<(string?,PcBattleBackdrop?,byte,byte,bool,bool,int),PcVisualFrame> visuals=[];
    private sealed class SpriteListComparer:IEqualityComparer<PcEffectSprite[]>
    {
        public bool Equals(PcEffectSprite[]? x,PcEffectSprite[]? y)=>ReferenceEquals(x,y)||x is not null&&y is not null&&x.AsSpan().SequenceEqual(y);
        public int GetHashCode(PcEffectSprite[] values){var h=new HashCode();foreach(var p in values)h.Add(p);return h.ToHashCode();}
    }
    internal string Share(PcSkillClip clip)
    {
        var before=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(clip)));
        PcEffectSprite[] List(PcEffectSprite[] source)
        {
            for(var i=0;i<source.Length;i++){var p=source[i];if(!sprites.TryGetValue(p,out var shared))sprites.Add(p,shared=p);source[i]=shared;}
            if(!lists.TryGetValue(source,out var result))lists.Add(source,result=source);return result;
        }
        for(var i=0;i<clip.Motion.Frames.Length;i++)
        {
            var f=clip.Motion.Frames[i];if(!motion.TryGetValue(f,out var shared))motion.Add(f,shared=f);clip.Motion.Frames[i]=shared;
            var e=clip.Effects[i];var front=List(e.Front);var back=List(e.Back);var key=(front,back,e.Shadows);
            if(!effects.TryGetValue(key,out var effect))effects.Add(key,effect=new(front,back){Shadows=e.Shadows});clip.Effects[i]=effect;
            var v=clip.Visuals.Frames[i];if(v.Overlays.Length!=1||v.Fills.Length!=1)throw new InvalidDataException("Expected one resolved native Spirit palette.");
            var vk=(v.Overlays[0],v.Fills[0],v.LeftColumns,v.RightColumns,v.LeftGuarded,v.RightGuarded,v.TerrainMask);
            if(!visuals.TryGetValue(vk,out var visual))visuals.Add(vk,visual=v);clip.Visuals.Frames[i]=visual;
        }
        var after=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(clip)));
        if(after!=before)throw new InvalidDataException("Offline Spirit record sharing changed scene data.");return after;
    }
    internal object Counts=>new{MotionFrames=motion.Count,SpritePlacements=sprites.Count,SpriteLists=lists.Count,EffectFrames=effects.Count,VisualFrames=visuals.Count};
    internal static void Probe(string contentPath,string output)
    {
        if(File.Exists(output))throw new IOException("Choose a fresh record-sharing report.");using var content=new PcContent(contentPath);var bank=content.Data.BattleArtwork!.Skills!;var shared=new PcSpiritBombSceneRecords();var clips=bank.Tracks.Where(t=>t.Scene==6).Select(t=>t.Clip).Distinct().ToArray();
        if(clips.Length==0)throw new InvalidDataException("Missing qualified Spirit scene input.");foreach(var i in clips)shared.Share(bank.Clips[i]);
        File.WriteAllText(output,JsonSerializer.Serialize(new{Passed=true,Clips=clips.Length,EverySerializedFieldEqual=true,Shared=shared.Counts,Content=content.Identity,OriginalCpuExecuted=false,CampaignComplete=false}));Console.WriteLine($"Offline Spirit sharing retains every serialized field of{clips.Length} qualified native clips.");
    }
}
