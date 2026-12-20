using System.Security.Cryptography;
using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;

public static class PcGravityTrainingReference
{
    public static (int Resource,int RetainedIdentity) Portrait(OriginalEffectData source,int opponent)
    {
        var m=new EffectVmMemory(new byte[0x20000]);m.WriteByte(0x1D6,128);m.WriteByte(0x1E7,16);m.WriteByte(0x1460,opponent);
        new OriginalBattlePortrait(source,m).RefreshRight();return(m.ReadByte(0xD05),m.ReadByte(0x1460));
    }
    public static byte[] PortraitRaster(OriginalEffectData source,int opponent)
    {
        var m=new EffectVmMemory(new byte[0x20000]);m.WriteByte(0x61,1);m.WriteByte(0x1D6,128);m.WriteByte(0x1E7,16);
        m.WriteByte(0x1460,opponent);m.WriteByte(0xD04,0xA8);new OriginalBattlePortrait(source,m).RefreshRight();
        var vram=new byte[65536];foreach(var q in new[]{0x800,0x808})m.Bytes.Slice(m.ReadWord(q+3),m.ReadWord(q+6)).CopyTo(vram.AsMemory(m.ReadWord(q+1)*2));
        new OriginalUiPortraits(source,m).AppendObjects();
        return OriginalSpriteLayerRenderer.Render(new OriginalVideoMemory(vram,m.Bytes.Slice(0x200,512).ToArray(),m.Bytes.Slice(0x400,544).ToArray()),1);
    }
    public sealed record Evidence(int Frames,int MaximumSprites,string[] FrameHashes,object Setup,bool SourcePlanesChanged,int[] TerrainMasks);
    public static (PcSkillClip Clip,Evidence Proof) Build(OriginalEffectData source,OriginalBattleGraphics graphics,int opponent,int effect,int result,Func<byte[],int,byte[]?,string> texture)
    {
        if(opponent is <86 or >95||effect is <0x70 or >0x7B||result is <0 or >4)throw new ArgumentException("Invalid ship gravity source request.");
        var enemy=(effect&1)!=0;var effects=new List<PcEffectFrame>();var visuals=new List<PcVisualFrame>();
        var layers=new PcSkillLayerReference(clipArenaHudRow:true);var overlays=new Dictionary<string,string?>();var hashes=new List<string>();var largest=0;object? setup=null;var sourcePlanesChanged=false;var terrainMasks=new HashSet<int>();
        // C98F reasserts210B=32, already selected by scene-four entry.
        // Count changed bindings, not an idempotent write to the same tiles.
        var bindings=new Dictionary<int,int>{{0x2107,0x3C},{0x2108,0x61},{0x2109,0x69},{0x210A,0x73},{0x210B,0x32},{0x210C,0x54}};
        void Writes(int frame,IReadOnlyList<OriginalPpuWrite> writes)
        {
            foreach(var w in writes)if(bindings.TryGetValue(w.Register,out var previous)){sourcePlanesChanged|=previous!=w.Value;bindings[w.Register]=w.Value;}
            layers.Writes(frame,writes);
        }
        var motion=PcPhysicalMotionReference.Build(source,effect,false,enemy,result,16,false,graphics,playerIdentity:57,enemyIdentity:opponent,gravityTraining:true,
            observeEffects:(frame,m,v,front,actors,back)=>
            {
                var end=m.ReadWord(0x55);if(end>512||(end&3)!=0)throw new InvalidDataException("Invalid complete Gravity sprite span.");
                var sprites=new List<PcEffectSprite>();
                for(var at=0;at<end;at+=4)
                {
                    var high=m.ReadByte(0x600+(at>>4))>>((at&12)>>1);var x=m.ReadByte(0x400+at)|((high&1)<<8);if(x>=256)x-=512;
                    var f=m.ReadByte(0x403+at);var size=(high&2)!=0?16:8;var rgba=PcBattleEffectReference.Texture(v,m.ReadByte(0x402+at),f,size);
                    if(!Enumerable.Range(0,size*size).Any(i=>rgba[i*4+3]!=0))continue;
                    sprites.Add(new(texture(rgba,size,null),x,m.ReadByte(0x401+at),(f&64)!=0,(f&128)!=0){Depth=(byte)(3+((f>>4)&3)*3)});
                }
                largest=Math.Max(largest,end/4);effects.Add(new(sprites.ToArray(),[]){Shadows=new(false,false,false)});
                terrainMasks.Add(layers.TerrainMask(m));
                var key=layers.Key(m,v);if(!overlays.TryGetValue(key,out var overlay))
                {
                    var (pixels,depth)=layers.Overlay(m,v);if(!pixels.SequenceEqual(layers.Reference(m,v)))throw new InvalidDataException("Gravity dynamic layer differs from source raster.");
                    overlay=depth.Any(d=>d!=0)?texture(pixels,256,depth):null;overlays.Add(key,overlay);
                }
                PcBattleBackdrop? fill=null;
                if(layers.Flashed){var rgb=v.Cgram.Span[0]|v.Cgram.Span[1]<<8;byte E(int n)=>(byte)((n&31)<<3|(n&31)>>2);fill=new(E(rgb),E(rgb>>5),E(rgb>>10));}
                visuals.Add(new([overlay],[fill],0,0,false,false,layers.Flashed?0:layers.TerrainMask(m)));
                hashes.Add(Convert.ToHexString(SHA256.HashData(layers.Reference(m,v,actors:true,fill:layers.Flashed))));
                if(frame==0)setup=new{Phase=m.ReadByte(0xB6),Layers=m.ReadByte(0xB0),Range=m.ReadWord(0x17E5),PlayerX=m.ReadWord(0x1424),PlayerY=m.ReadWord(0x1426),EnemyY=m.ReadWord(0x1466),Training=m.ReadByte(0x1D6),TierState=m.ReadByte(0x1541),PlayerFade=m.ReadByte(0x1429),EnemyFade=m.ReadByte(0x1469),AuxiliaryIdentity=m.ReadByte(0x1480)};
            },observeWrites:Writes,observePalette:layers.Palette);
        return(new(){Motion=motion,Effects=effects.ToArray(),Visuals=new(){Frames=visuals.ToArray()}},new(motion.Frames.Length,largest,hashes.ToArray(),setup!,sourcePlanesChanged,terrainMasks.Order().ToArray()));
    }
}
