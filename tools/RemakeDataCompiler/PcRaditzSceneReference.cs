using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;

// Offline conversion for the fixed Goku/Piccolo/Raditz scene. Capture resolved
// sprite placements, including the third fighter and shadows, in source order.
// Playback uses the existing finite PC sprite/layer clock, not source scripts.
public static class PcRaditzSceneReference
{
    public sealed record Evidence(int Frames,int AuxiliaryFrames,int LargestSpriteCount,int ExactDynamicRasters);
    public static (PcSkillClip Clip,Evidence Proof) Build(OriginalEffectData source,OriginalBattleGraphics graphics,
        int action,bool air,int flags,int favorite,int result,
        Func<byte[],int,byte[]?,string> texture,Action<int,EffectVmMemory,OriginalVideoMemory,PcSkillLayerReference>? observe=null)
    {
        if(action is not(9 or 60)||result is <0 or >4||favorite is not(0 or 6))throw new ArgumentException("Invalid fixed Raditz scene owner.");
        var held=action==9;
        if(held&&result!=4)throw new ArgumentException("The held beam has the forced source result.");
        return BuildResolved(source,graphics,held?1:0,2,action+31,air,flags,favorite,result,held?2:1,0,held?new BattleResultState(3,3,65535):null,texture,observe);
    }
    public static (PcSkillClip Clip,Evidence Proof) BuildSupport(OriginalEffectData source,OriginalBattleGraphics graphics,
        int actor,int target,bool air,int flags,int result,int stage,
        Func<byte[],int,byte[]?,string> texture,Action<int,EffectVmMemory,OriginalVideoMemory,PcSkillLayerReference>? observe=null,BattleResultState? outcome=null)
    {
        if(actor is not(9 or 83)||target is <0 or >104||result is <0 or >4||actor==9&&(target!=2||result!=4)||stage is <0 or >2)
            throw new ArgumentException("Invalid native support scene.");
        return BuildResolved(source,graphics,actor,target,actor==9?0x5C:0x6B,air,flags,0,result,stage,actor,outcome,texture,observe);
    }
    public static (PcSkillClip Clip,Evidence Proof) BuildBodySwitch(OriginalEffectData source,OriginalBattleGraphics graphics,
        int player,int opponent,bool enemy,bool air,int flags,int state,BattleResultState outcome,
        Func<byte[],int,byte[]?,string> texture,Action<int,EffectVmMemory,OriginalVideoMemory,PcSkillLayerReference>? observe=null,int? playerFavorite=null,int? enemyFavorite=null)
    {
        if(player is <0 or >104||opponent is <0 or >104)throw new ArgumentException("Invalid Body Switch display identity.");
        var result=outcome.HitCount==0?0:1+Math.Min(3,outcome.Rank);
        return BuildResolved(source,graphics,player,opponent,0x4D,air,flags,playerFavorite??source.ReadByte(0x02B214+player*14),result,0,0,outcome,texture,observe,enemy,state,enemyFavorite);
    }
    public static (PcSkillClip Clip,Evidence Proof) BuildSpiritBomb(OriginalEffectData source,OriginalBattleGraphics graphics,
        int target,bool air,int flags,int favorite,int effect,int state,BattleResultState outcome,
        Func<byte[],int,byte[]?,string> texture,Action<int,EffectVmMemory,OriginalVideoMemory,PcSkillLayerReference>? observe=null,bool grouped=false)
    {
        if(target is <0 or >104||effect is not(0x54 or 0x55 or 0x59)||favorite is not(0 or 6)||state is <0 or >255)throw new ArgumentException("Invalid Spirit Bomb scene.");
        var result=outcome.HitCount==0?0:1+Math.Min(3,outcome.Rank);
        return BuildResolved(source,graphics,58,target,effect,air,flags,favorite,result,0,0,outcome,texture,observe,spiritBombState:state,spiritBombGrouped:grouped);
    }
    public static (PcSkillClip Clip,Evidence Proof) BuildTransformation(OriginalEffectData source,OriginalBattleGraphics graphics,
        int player,int opponent,Func<byte[],int,byte[]?,string> texture,Action<int,EffectVmMemory,OriginalVideoMemory,PcSkillLayerReference>? observe=null)
    {
        if(player is <0 or >104||opponent is not(30 or 53 or 55))throw new ArgumentException("Invalid transformation display owner.");
        return BuildResolved(source,graphics,player,opponent,0x2A,false,1,0,0,0,0,null,texture,observe,enemy:true,transformation:true);
    }
    public static (PcSkillClip Clip,Evidence Proof) BuildSuperSaiyan(OriginalEffectData source,OriginalBattleGraphics graphics,
        int player,int opponent,bool air,int flags,Func<byte[],int,byte[]?,string> texture,Action<int,EffectVmMemory,OriginalVideoMemory,PcSkillLayerReference>? observe=null,byte knockoutMask=1,Action<int,int>? confirm=null,bool battleCaptionWindow=false)
    {
        if(player is <0 or >104||opponent!=56||(source.ReadByte(0x0D8200+player)&127)!=0)throw new ArgumentException("Invalid Super Saiyan display owner.");
        return BuildResolved(source,graphics,player,opponent,0x68,air,flags,0,0,0,0,null,texture,observe,superSaiyan:true,knockoutMask:knockoutMask,confirm:confirm,superSaiyanBattleWindow:battleCaptionWindow);
    }
    // Offline complete OAM ownership is required: effect51 itself changes the
    // giant's displayed identity before A52E restores its long battle record.
    public static (PcSkillClip Clip,Evidence Proof) BuildGiantDisc(OriginalEffectData source,OriginalBattleGraphics graphics,
        int giant,bool enemy,bool air,int flags,int hits,int rank,bool returning,
        Func<byte[],int,byte[]?,string> texture,Action<int,EffectVmMemory,OriginalVideoMemory,PcSkillLayerReference>? observe=null,bool repairZeroRankWait=false,Action<int>? observeRecovery=null,int favorite=0)
    {
        if(giant is not(16 or 17 or 77)||hits is <0 or >4||rank is <0 or >3||favorite is not(0 or 6))throw new ArgumentException("Invalid giant-disc source origin.");
        var origin=new BattleResultState(hits,rank,100);var result=returning||hits!=0?1+rank:0;
        return BuildResolved(source,graphics,enemy?giant:56,enemy?56:giant,returning?0x58:0x51,air,flags,enemy?0:favorite,result,0,0,
            returning?new BattleResultState(1,rank,100):origin,texture,observe,enemy:enemy,opposingFavorite:enemy?favorite:0,projectileOrigin:returning?origin:null,giantProjectile:giant,repairGiantZeroRankWait:repairZeroRankWait,observeGiantRecovery:observeRecovery);
    }
    private static (PcSkillClip Clip,Evidence Proof) BuildResolved(OriginalEffectData source,OriginalBattleGraphics graphics,
        int actor,int target,int effect,bool air,int flags,int favorite,int result,int stage,int support,BattleResultState? outcome,
        Func<byte[],int,byte[]?,string> texture,Action<int,EffectVmMemory,OriginalVideoMemory,PcSkillLayerReference>? observe,bool enemy=false,int? bodySwitchState=null,int? opposingFavorite=null,int? spiritBombState=null,bool spiritBombGrouped=false,bool transformation=false,bool superSaiyan=false,byte knockoutMask=1,Action<int,int>? confirm=null,BattleResultState? projectileOrigin=null,int giantProjectile=0,bool repairGiantZeroRankWait=false,Action<int>? observeGiantRecovery=null,bool superSaiyanBattleWindow=false)
    {
        var layers=new PcSkillLayerReference();var effects=new List<PcEffectFrame>();var visuals=new List<PcVisualFrame>();
        var overlayCache=new Dictionary<string,string?>();var auxiliary=0;var largest=0;var rasters=0;
        var motion=PcPhysicalMotionReference.Build(source,effect,air,enemy,result,flags,graphics:graphics,skill:support==0,
            playerIdentity:actor,enemyIdentity:target,playerFavorite:favorite,presentationCounter:stage,resultOverride:outcome,supportActor:support,bodySwitchState:bodySwitchState,spiritBombState:spiritBombState,spiritBombGrouped:spiritBombGrouped,transformation:transformation,superSaiyan:superSaiyan,knockoutMask:knockoutMask,observeCaptionInput:confirm,projectileOrigin:projectileOrigin,giantProjectile:giantProjectile,repairGiantZeroRankWait:repairGiantZeroRankWait,observeGiantRecovery:observeGiantRecovery,enemyFavorite:opposingFavorite??(bodySwitchState is null?0:source.ReadByte(0x02B214+target*14)),
            observeActorSprites:(frame,lane,begin,end)=>{if(lane==4&&end>begin)auxiliary++;},
            observeEffects:(frame,m,v,front,body,back)=>
            {
                // 55 includes the actor pass, auxiliary Goku and source shadows.
                // Keeping one ordered list preserves overlap among all three bodies.
                var end=m.ReadWord(0x55);if(end>512||(end&3)!=0)throw new InvalidDataException("Invalid source Raditz sprite span.");
                var sprites=new List<PcEffectSprite>();
                for(var at=0;at<end;at+=4)
                {
                    var high=m.ReadByte(0x600+(at>>4))>>((at&12)>>1);var x=m.ReadByte(0x400+at)|((high&1)<<8);if(x>=256)x-=512;
                    var f=m.ReadByte(0x403+at);var size=(high&2)!=0?16:8;var pixels=PcBattleEffectReference.Texture(v,m.ReadByte(0x402+at),f,size);
                    if(!Enumerable.Range(0,size*size).Any(i=>pixels[i*4+3]!=0))continue;
                    sprites.Add(new(texture(pixels,size,null),x,m.ReadByte(0x401+at),(f&64)!=0,(f&128)!=0){Depth=(byte)(3+((f>>4)&3)*3)});
                }
                largest=Math.Max(largest,sprites.Count);
                effects.Add(new(sprites.ToArray(),[]){Shadows=new(false,false,false)});
                var key=layers.Key(m,v);if(!overlayCache.TryGetValue(key,out var overlay))
                {
                    var (pixels,depth)=layers.Overlay(m,v);
                    if(!pixels.SequenceEqual(layers.Reference(m,v)))throw new InvalidDataException("Raditz dynamic layer differs from source raster.");
                    overlay=depth.Any(p=>p!=0)?texture(pixels,256,depth):null;overlayCache.Add(key,overlay);rasters++;
                }
                var terrain=layers.Flashed?0:layers.TerrainMask(m);PcBattleBackdrop? fill=null;
                if(terrain==0)
                {
                    var rgb=v.Cgram.Span[0]|v.Cgram.Span[1]<<8;byte E(int n)=>(byte)((n&31)<<3|(n&31)>>2);
                    fill=new(E(rgb),E(rgb>>5),E(rgb>>10));
                }
                // All source bodies are already in the native sprite list.
                visuals.Add(new([overlay],[fill],0,0,false,false,terrain));
                observe?.Invoke(frame,m,v,layers);
            },observeWrites:layers.Writes,observePalette:layers.Palette,superSaiyanBattleWindow:superSaiyanBattleWindow);
        if(support==0&&stage==2&&auxiliary==0)throw new InvalidDataException("The held beam did not include Goku's auxiliary display.");
        return(new(){Motion=motion,Effects=effects.ToArray(),Visuals=new(){Frames=visuals.ToArray()}},new(motion.Frames.Length,auxiliary,largest,rasters));
    }
}
