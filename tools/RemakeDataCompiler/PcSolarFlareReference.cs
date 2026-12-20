using System.Security.Cryptography;
using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;

public static class PcSolarFlareReference
{
    public sealed class Cache(Func<byte[],int,byte[]?,string> texture)
    {
        internal readonly Func<byte[],int,byte[]?,string> Texture=texture;
        internal readonly Dictionary<string,Resolved> Frames=[];
        public long Hits {get;internal set;}
        public long Misses {get;internal set;}
    }
    internal sealed record Resolved(PcEffectFrame Effects,PcVisualFrame Visual,string SourceHash,string NativeHash);
    public sealed record Evidence(int Frames,int FlashFrames,int MaximumSprites,string[] FrameHashes,string[] NativeFrameHashes);
    public static (PcSkillClip Clip,Evidence Proof) Build(OriginalEffectData source,OriginalBattleGraphics graphics,int caster,int recipient,bool enemy,bool air,int flags,int favorite,int result,Func<byte[],int,byte[]?,string> texture,Cache? cache=null)
    {
        if(!PcSolarFlareContext.Casters.Contains(caster)||result is not(0 or 3)||favorite is not(0 or 6))throw new ArgumentException("Invalid Solar source owner.");
        if(cache is not null&&!cache.Texture.Equals(texture))throw new ArgumentException("Solar frame memo requires its one conversion texture registry.");
        var giant=recipient is 16 or 17 or 77;var pid=enemy?recipient:caster;var eid=enemy?caster:recipient;
        var layers=new PcSkillLayerReference(clipArenaHudRow:true);var effects=new List<PcEffectFrame>();var visuals=new List<PcVisualFrame>();var hashes=new List<string>();var nativeHashes=new List<string>();var ownsBackdrop=false;var overlays=new Dictionary<string,string?>();var flashes=0;var largest=0;
        var motion=PcPhysicalMotionReference.Build(source,0x23,air,enemy,result,flags,graphics:graphics,playerIdentity:pid,enemyIdentity:eid,skill:true,solarFlare:true,
            playerFavorite:enemy?0:favorite,enemyFavorite:enemy?favorite:0,resultOverride:result==0?new BattleResultState(0,0,0):new BattleResultState(2,2,0),
            observeEffects:(frame,m,v,front,body,back)=>
            {
                var end=m.ReadWord(0x55);if(end>512||(end&3)!=0)throw new InvalidDataException("Invalid Solar OAM span.");largest=Math.Max(largest,end/4);
                if(m.ReadByte(0x153B)!=0||m.ReadByte(0x153C)!=0||m.ReadByte(0x1480)<128||m.ReadByte(0x14A0)<128)throw new InvalidDataException("Solar unexpectedly needs another actor/palette owner.");
                var leftHidden=m.ReadByte(0x1420)==128;var rightHidden=m.ReadByte(0x1460)==128;
                if(!giant&&(m.ReadByte(0x1420)!=pid||m.ReadByte(0x1460)!=eid))throw new InvalidDataException("Unqualified Solar actor identity change.");
                if(m.ReadByte(0x153D)!=0)flashes++;
                var layerKey=layers.Key(m,v);string? memoKey=null;
                if(cache is not null)
                {
                    // Every source VM still runs. Memoize only exact immutable
                    // pixel AND native visual inputs with this texture registry.
                    using var digest=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);digest.AppendData(Convert.FromHexString(layerKey));digest.AppendData(v.Oam.Span);digest.AppendData(m.Bytes.Span.Slice(0x400,544));digest.AppendData(m.Bytes.Span.Slice(0x1400,0xA0));
                    digest.AppendData([(byte)front,(byte)(front>>8),(byte)body,(byte)(body>>8),(byte)back,(byte)(back>>8),(byte)end,(byte)(end>>8),(byte)m.ReadByte(0xB0),(byte)m.ReadByte(0x1506),(byte)m.ReadByte(0x153D),(byte)(layers.Flashed?1:0),(byte)(ownsBackdrop?1:0),(byte)(giant?1:0),(byte)(enemy?1:0),(byte)pid,(byte)eid,giant||leftHidden?(byte)0:(byte)255,giant||rightHidden?(byte)0:(byte)255,0,0]);memoKey=Convert.ToHexString(digest.GetHashAndReset());
                    if(cache.Frames.TryGetValue(memoKey,out var retained)){cache.Hits++;effects.Add(retained.Effects);visuals.Add(retained.Visual);hashes.Add(retained.SourceHash);nativeHashes.Add(retained.NativeHash);return;}cache.Misses++;
                }
                PcEffectSprite[] Range(int start,int finish)
                {
                    var sprites=new List<PcEffectSprite>();
                    for(var at=start;at<finish;at+=4)
                    {
                        var high=m.ReadByte(0x600+(at>>4))>>((at&12)>>1);var x=m.ReadByte(0x400+at)|((high&1)<<8);if(x>=256)x-=512;
                        var f=m.ReadByte(0x403+at);var size=(high&2)!=0?16:8;var pixels=PcBattleEffectReference.Texture(v,m.ReadByte(0x402+at),f,size);
                        if(!Enumerable.Range(0,size*size).Any(i=>pixels[i*4+3]!=0))continue;
                        if(!giant&&((f>>1)&7)==(enemy?1:2))throw new InvalidDataException("Solar effect unexpectedly depends on unsnapshotted recipient colors.");
                        sprites.Add(new(texture(pixels,size,null),x,m.ReadByte(0x401+at),(f&64)!=0,(f&128)!=0){Depth=(byte)(3+((f>>4)&3)*3)});
                    }
                    return sprites.ToArray();
                }

                if(giant)effects.Add(new(Range(0,end),[]){Shadows=new(false,false,false)});
                else
                {
                    if(m.ReadByte(0x1420)!=pid||m.ReadByte(0x1460)!=eid)throw new InvalidDataException("Unqualified Solar actor identity change.");
                    effects.Add(new(Range(0,front),Range(body,back)){Shadows=new((m.ReadByte(0x1506)&3)!=1,!leftHidden&&m.ReadByte(0x1429)==0,!rightHidden&&m.ReadByte(0x1469)==0)});
                }
                var key=layerKey;if(!overlays.TryGetValue(key,out var overlay))
                {
                    var (pixels,depth)=layers.Overlay(m,v);if(!pixels.SequenceEqual(layers.Reference(m,v)))throw new InvalidDataException("Solar owned BG overlay differs from source raster.");
                    overlay=depth.Any(p=>p!=0)?texture(pixels,256,depth):null;overlays.Add(key,overlay);
                }
                PcBattleBackdrop? fill=null;if(layers.Flashed||ownsBackdrop){var rgb=v.Cgram.Span[0]|v.Cgram.Span[1]<<8;byte E(int n)=>(byte)((n&31)<<3|(n&31)>>2);fill=new(E(rgb),E(rgb>>5),E(rgb>>10));}
                var terrain=layers.Flashed?0:layers.TerrainMask(m);
                visuals.Add(new([overlay],[fill],giant||leftHidden?(byte)0:(byte)255,giant||rightHidden?(byte)0:(byte)255,false,false,terrain));
                // The retained transparent fixture reads153D before drawing;
                // native fill retains the actual uploaded CGRAM after countdown zero.
                hashes.Add(Convert.ToHexString(SHA256.HashData(layers.Reference(m,v,actors:true,fill:m.ReadByte(0x153D)!=0))));
                nativeHashes.Add(Convert.ToHexString(SHA256.HashData(layers.Reference(m,v,actors:true,fill:layers.Flashed||ownsBackdrop))));
                if(cache is not null)cache.Frames.Add(memoKey!,new(effects[^1],visuals[^1],hashes[^1],nativeHashes[^1]));
            },observeWrites:layers.Writes,observePalette:(frame,m,tick)=>{layers.Palette(frame,m,tick);if(tick.BackgroundUpdated)ownsBackdrop=layers.TerrainMask(m)==0;});
        return(new(){Motion=motion,Effects=effects.ToArray(),Visuals=new(){Frames=visuals.ToArray()}},new(motion.Frames.Length,flashes,largest,hashes.ToArray(),nativeHashes.ToArray()));
    }
}
