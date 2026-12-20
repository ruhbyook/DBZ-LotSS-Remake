using System.Security.Cryptography;
using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;

public static class PcGiantPhysicalReference
{
    public sealed record Evidence(int Frames,int MaximumSprites,string[] FrameHashes,byte[]? FrameZero,object? FrameZeroState,string[] NativeFrameHashes);
    public static (PcSkillClip Clip,Evidence Proof) Build(OriginalEffectData source,OriginalBattleGraphics graphics,int flags,bool air,bool strong,int hits,int rank,Func<byte[],int,byte[]?,string> texture,bool diagnostics=false,bool reverse=false,int playerIdentity=0)
    {
        if(hits is <0 or >4||rank is <0 or >3)throw new ArgumentException("Invalid Oozaru physical source result.");
        var effects=new List<PcEffectFrame>();var visuals=new List<PcVisualFrame>();var layers=new PcSkillLayerReference(ownsAllBackgrounds:true,clipArenaHudRow:true);var overlays=new Dictionary<string,string?>();var hashes=new List<string>();var nativeHashes=new List<string>();var largest=0;byte[]? zero=null;object? zeroState=null;var ownsBackdrop=false;
        var motion=PcPhysicalMotionReference.Build(source,reverse?0x6E:0x6D,air,!reverse,hits==0?0:1+rank,flags,strong,graphics,playerIdentity:playerIdentity,enemyIdentity:17,resultOverride:new BattleResultState(hits,rank,100),giantPhysical:true,
            observeEffects:(frame,m,v,front,actors,back)=>
            {
                var end=m.ReadWord(0x55);if(end>512||(end&3)!=0)throw new InvalidDataException("Invalid complete Oozaru OAM span.");
                var sprites=new List<PcEffectSprite>();
                for(var at=0;at<end;at+=4)
                {
                    var high=m.ReadByte(0x600+(at>>4))>>((at&12)>>1);var x=m.ReadByte(0x400+at)|((high&1)<<8);if(x>=256)x-=512;
                    var f=m.ReadByte(0x403+at);var size=(high&2)!=0?16:8;var pixels=PcBattleEffectReference.Texture(v,m.ReadByte(0x402+at),f,size);
                    if(!Enumerable.Range(0,size*size).Any(i=>pixels[i*4+3]!=0))continue;
                    sprites.Add(new(texture(pixels,size,null),x,m.ReadByte(0x401+at),(f&64)!=0,(f&128)!=0){Depth=(byte)(3+((f>>4)&3)*3)});
                }
                largest=Math.Max(largest,end/4);effects.Add(new(sprites.ToArray(),[]){Shadows=new(false,false,false)});
                var key=layers.Key(m,v);if(!overlays.TryGetValue(key,out var overlay))
                {
                    var (pixels,depth)=layers.Overlay(m,v);if(!pixels.SequenceEqual(layers.Reference(m,v)))throw new InvalidDataException("Oozaru dynamic layer differs from source raster.");
                    overlay=depth.Any(d=>d!=0)?texture(pixels,256,depth):null;overlays.Add(key,overlay);
                }
                PcBattleBackdrop? fill=null;
                if(layers.Flashed||ownsBackdrop){var rgb=v.Cgram.Span[0]|v.Cgram.Span[1]<<8;byte E(int n)=>(byte)((n&31)<<3|(n&31)>>2);fill=new(E(rgb),E(rgb>>5),E(rgb>>10));}
                // Match the builder's transparent arena convention outside
                // source flashes; the native host owns its live terrain/HUD.
                visuals.Add(new([overlay],[fill],0,0,false,false,frame==0?m.ReadByte(0xB0)&12:layers.Flashed?0:layers.TerrainMask(m)));
                var arenaPixels=layers.Reference(m,v,actors:true,fill:layers.Flashed);hashes.Add(Convert.ToHexString(SHA256.HashData(arenaPixels)));
                nativeHashes.Add(Convert.ToHexString(SHA256.HashData(layers.Reference(m,v,actors:true,fill:layers.Flashed||ownsBackdrop))));
                if(diagnostics&&frame==0)
                {
                    zero=arenaPixels;zeroState=new{Phase=m.ReadByte(0xB6),Layers=m.ReadByte(0xB0),PlayerPose=m.ReadByte(0x1421),EnemyPose=m.ReadByte(0x1461),Palette=Convert.ToHexString(m.Bytes.Span.Slice(0x200,512)),Oam=Convert.ToHexString(m.Bytes.Span.Slice(0x400,end)),OamHigh=Convert.ToHexString(m.Bytes.Span.Slice(0x600,32)),CommonVram=Convert.ToHexString(v.Vram.Span.Slice(0x0F70,128))};
                }
            },observeWrites:layers.Writes,observePalette:(frame,m,tick)=>{layers.Palette(frame,m,tick);if(tick.BackgroundUpdated)ownsBackdrop=true;});
        return(new(){Motion=motion,Effects=effects.ToArray(),Visuals=new(){Frames=visuals.ToArray()}},new(motion.Frames.Length,largest,hashes.ToArray(),zero,zeroState,nativeHashes.ToArray()));
    }
}
