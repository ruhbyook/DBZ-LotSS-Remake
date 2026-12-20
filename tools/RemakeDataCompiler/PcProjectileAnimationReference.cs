using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;

// Offline conversion only. The player receives finite native clips and textures.
public static class PcProjectileAnimationReference
{
    public static PcSkillClip Resolve(OriginalEffectData source,OriginalBattleGraphics graphics,int player,int opponent,bool enemy,bool air,int flags,int result,int action,int count,int originResult,int favorite,
        Func<byte[],int,byte[]?,string> texture,Action<int,byte[]>? reference=null,Dictionary<string,string?>? sharedLayers=null,Func<int,bool>? sample=null,int originHits=2,bool firstShot=false,int? firstRank=null)
    {
        var layers=new PcSkillLayerReference();var effects=new List<PcEffectFrame>();var visuals=new List<PcVisualFrame>();
        var overlayCache=sharedLayers??new Dictionary<string,string?>();byte[] columns=[255,255];bool[] guarded=[false,false];bool[] uploaded=[false,false];int?[] masks=[null,null];
        var effect=action==23?(firstShot?0x36:0x57):action==24?(firstShot?0x37:0x5D):action==50?(firstShot?0x51:0x58):throw new ArgumentException("Not a projectile.");
        var origin=originResult==0?new BattleResultState(0,action==50?result-1:0,100):new BattleResultState(originHits,originResult-1,100);
        var motion=PcPhysicalMotionReference.Build(source,effect,air,enemy,result,flags,graphics:graphics,playerIdentity:player,enemyIdentity:opponent,skill:true,
            playerFavorite:enemy?0:favorite,enemyFavorite:enemy?favorite:0,projectileOrigin:firstShot?null:origin,resultOverride:new BattleResultState(result==0?0:count,firstShot&&firstRank is{} actualRank?actualRank:result==0?0:result-1,100),
            observeEffects:(frame,m,v,front,body,back)=>
            {
                if(m.ReadByte(0x153B)!=0||m.ReadByte(0x153C)!=0||m.ReadByte(0x1480)<128||m.ReadByte(0x14A0)<128)throw new NotSupportedException("Projectile needs another palette/actor owner.");
                var leftHidden=m.ReadByte(0x1420)==128;var rightHidden=m.ReadByte(0x1460)==128;
                if(m.ReadByte(0x1420)!=player&&!leftHidden||m.ReadByte(0x1460)!=opponent&&!rightHidden)throw new NotSupportedException("Projectile changes display identity.");
                for(var side=0;side<2;side++)if(uploaded[side])
                {
                    var mask=masks[side]??65535;if((mask&255)!=(mask>>8))throw new NotSupportedException("Projectile needs indexed fighter colors.");
                    columns[side]=(byte)mask;guarded[side]=masks[side].HasValue&&m.ReadByte(0x1429+side*64)<128;
                }
                PcEffectSprite[] Range(int start,int end)
                {
                    var sprites=new List<PcEffectSprite>();
                    for(var at=start;at<end;at+=4)
                    {
                        var high=m.ReadByte(0x600+(at>>4))>>((at&12)>>1);var x=m.ReadByte(0x400+at)|((high&1)<<8);if(x>=256)x-=512;
                        var f=m.ReadByte(0x403+at);var size=(high&2)!=0?16:8;var rgba=PcBattleEffectReference.Texture(v,m.ReadByte(0x402+at),f,size);
                        if(!Enumerable.Range(0,size*size).Any(i=>rgba[i*4+3]!=0))continue;
                        // The caster is keyed; the recipient retains dynamic native pixels.
                        if(((f>>1)&7)==(enemy?1:2))throw new NotSupportedException("Projectile effect uses the recipient palette.");
                        sprites.Add(new(texture(rgba,size,null),x,m.ReadByte(0x401+at),(f&64)!=0,(f&128)!=0){Depth=(byte)(3+((f>>4)&3)*3)});
                    }
                    return sprites.ToArray();
                }
                var sideMode=m.ReadByte(0x1506);var enabled=true;
                if((sideMode&3)==1)enabled=false; // Returning effects57/58/5D exceed the ordinary shadow cutoff15.
                effects.Add(new(Range(0,front),Range(body,back)){Shadows=new(enabled,!leftHidden&&m.ReadByte(0x1429)==0,!rightHidden&&m.ReadByte(0x1469)==0)});
                var key=layers.Key(m,v);if(!overlayCache.TryGetValue(key,out var overlay))
                {
                    var(rgba,depth)=layers.Overlay(m,v);if(!rgba.SequenceEqual(layers.Reference(m,v)))throw new InvalidDataException("Projectile dynamic layer differs from original raster.");
                    overlay=depth.Any(p=>p!=0)?texture(rgba,256,depth):null;overlayCache.Add(key,overlay);
                }
                var terrain=layers.Flashed?0:layers.TerrainMask(m);PcBattleBackdrop? fill=null;
                if(terrain==0){var rgb=v.Cgram.Span[0]|v.Cgram.Span[1]<<8;byte E(int n)=>(byte)((n&31)<<3|(n&31)>>2);fill=new(E(rgb),E(rgb>>5),E(rgb>>10));}
                visuals.Add(new([overlay],[fill],leftHidden?(byte)0:columns[0],rightHidden?(byte)0:columns[1],!leftHidden&&guarded[0],!rightHidden&&guarded[1],terrain));
                if(reference is not null&&(sample?.Invoke(frame)??true))reference(frame,layers.Reference(m,v,actors:true,fill:layers.Flashed||terrain==0));
            },observeDisplay:(frame,lane,tick)=>{if(lane is 0 or 2){uploaded[lane/2]=tick.Display.UploadedBytes.HasValue;masks[lane/2]=tick.Fade.Mask;}},observeWrites:layers.Writes,observePalette:layers.Palette);
        return new(){Motion=motion,Effects=effects.ToArray(),Visuals=new(){Frames=visuals.ToArray()}};
    }
}
