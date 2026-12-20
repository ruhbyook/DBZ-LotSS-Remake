using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

// Source-derived producer for three actual free-Raditz menu moves. All old
// ordinary and Enemy17/Moon producers keep their existing entry and video setup.
public static class PcNormalMenuSkillReference
{
    public sealed record Evidence(int Frames,int MaximumSprites,string[] FrameHashes,string[] GeometryPaletteHashes);

    // Planned narrow PcPhysicalMotionReference seam: call BEFORE effect/actor
    // setup and keep this video for its later drawing pass. The actual background must
    // precede the ordinary tier5 queue; initializing it afterwards overwrites
    // that entry's live palette. No broad map/actor background option is added.
    internal static OriginalVideoMemory InitializeArena(OriginalEffectData data,EffectVmMemory memory,JsonElement context)
    {
        var video=new OriginalVideoMemory();var separate=new EffectVmMemory(new byte[0x20000]);
        new OriginalGraphicsResourceLoader(data,separate).LoadPlanar(0x08EB84,0x9000);
        foreach(var destination in new ushort[]{0x0F70,0x1F70})
        {
            video.SetVramAddress(destination,0x80);
            for(var i=0;i<separate.ReadWord(0x89);i++)video.WriteVramPort((i&1)!=0,(byte)separate.ReadByte(0x9000+i));
        }
        for(var i=0;i<32;i++)memory.WriteByte(0x300+i,data.ReadByte(0x10827D+i));
        memory.WriteByte(0xAF,1);memory.WriteByte(0xB1,1);memory.WriteByte(0xB2,0x11);
        var background=context.GetProperty("BackgroundIndex").GetInt32();memory.WriteByte(0x1A0,0);memory.WriteByte(0x1E7,0);memory.WriteByte(0x164B,background);memory.WriteByte(0xEA3,5);
        new PcBattleBackgroundReference(data,memory).InitializeIndex(background,0);new OriginalBattleBackgroundUpload(memory,video).Upload();memory.WriteByte(0x715,1);
        return video;
    }

    internal static void InitializeRecords(EffectVmMemory memory,JsonElement context,int actor,int action,int modifier)
    {
        var selected=context.GetProperty("Party").EnumerateArray().Single(p=>p.GetProperty("Record").GetProperty("CardId").GetInt32()==actor);var foe=context.GetProperty("Enemies").EnumerateArray().Single();
        void B(int at,int value)=>memory.WriteByte(at,value);void W(int at,int value)=>memory.WriteWord(at,value);
        void Record(int at,JsonElement r)
        {
            int I(string name)=>r.GetProperty(name).GetInt32();
            B(at,I("SlotFlags"));B(at+1,I("CardId"));B(at+2,I("Level"));W(at+3,I("CurrentHp"));W(at+5,I("CurrentKi"));
            var bp=r.GetProperty("BaseBattlePower").GetInt64();W(at+7,(int)bp);B(at+9,(int)(bp>>16));W(at+10,I("MaxHp"));W(at+12,I("MaxKi"));
            B(at+14,I("PriorityValue"));B(at+18,I("ActionId"));B(at+19,I("ActionCursor"));B(at+20,I("CardAttack"));B(at+21,I("CardDefense"));B(at+22,I("Mode"));B(at+23,I("DefenseScale"));
            B(at+24,I("Control"));B(at+25,I("StatusCounter"));B(at+27,I("FavoriteCardStyle"));B(at+28,I("OriginalRosterIndex"));B(at+29,I("ActionMetadata"));B(at+30,I("ActionScale"));
        }
        Record(0x1400,selected.GetProperty("Record"));Record(0x1440,foe.GetProperty("Record"));B(0x1412,action);B(0x14D3,modifier);B(0x14C7,action is 3 or 7?2:0);B(0x2F,0x34);W(0x14E4,0);B(0x14E8,0);W(0x14C3,selected.GetProperty("Index").GetInt32()*32);W(0x14C5,foe.GetProperty("Index").GetInt32()*32);
    }

    public static (PcSkillClip Clip,Evidence Proof) Build(OriginalEffectData source,OriginalBattleGraphics graphics,JsonElement context,int actor,int action,int hits,int rank,int modifier,Func<byte[],int,byte[]?,string> texture)
    {
        if(hits is <0 or >4||rank is <0 or >1)throw new ArgumentException("Invalid source Normal-menu skill result.");
        var effects=new List<PcEffectFrame>();var visuals=new List<PcVisualFrame>();var hashes=new List<string>();var geometry=new List<string>();var overlays=new Dictionary<string,string?>();var layers=new PcSkillLayerReference(ownsAllBackgrounds:true,clipArenaHudRow:true);var largest=0;
        var motion=PcPhysicalMotionReference.Build(source,action+31,false,false,hits==0?0:1+rank,0,false,graphics,playerIdentity:actor,enemyIdentity:2,skill:true,resultOverride:new BattleResultState(hits,rank,100),normalMenuSkill:context,normalMenuModifier:modifier,
            observeEffects:(frame,m,video,front,actors,back)=>
            {
                var end=m.ReadWord(0x55);if(end>512||(end&3)!=0)throw new InvalidDataException("Invalid complete Normal-menu skill OAM span.");
                var sprites=new List<PcEffectSprite>();
                for(var at=0;at<end;at+=4)
                {
                    var high=m.ReadByte(0x600+(at>>4))>>((at&12)>>1);var x=m.ReadByte(0x400+at)|((high&1)<<8);if(x>=256)x-=512;
                    var flags=m.ReadByte(0x403+at);var size=(high&2)!=0?16:8;var pixels=PcBattleEffectReference.Texture(video,m.ReadByte(0x402+at),flags,size);
                    if(!Enumerable.Range(0,size*size).Any(i=>pixels[i*4+3]!=0))continue;
                    sprites.Add(new(texture(pixels,size,null),x,m.ReadByte(0x401+at),(flags&64)!=0,(flags&128)!=0){Depth=(byte)(3+((flags>>4)&3)*3)});
                }
                largest=Math.Max(largest,end/4);effects.Add(new(sprites.ToArray(),[]){Shadows=new(false,false,false)});
                var key=layers.Key(m,video);if(!overlays.TryGetValue(key,out var overlay))
                {
                    var (pixels,depth)=layers.Overlay(m,video);
                    if(!pixels.SequenceEqual(layers.Reference(m,video)))throw new InvalidDataException("Normal-menu skill BG decomposition differs from its pure source raster.");
                    overlay=depth.Any(d=>d!=0)?texture(pixels,256,depth):null;overlays.Add(key,overlay);
                }
                var rgb=video.Cgram.Span[0]|video.Cgram.Span[1]<<8;byte Expand(int n)=>(byte)((n&31)<<3|(n&31)>>2);
                // Preserve the exact initialized arena and every later
                // source plane/palette upload, including OBJ-only intervals.
                // The complete scene owns all fighters and arena pixels.
                visuals.Add(new([overlay],[new(Expand(rgb),Expand(rgb>>5),Expand(rgb>>10))],0,0,false,false,0));
                hashes.Add(Convert.ToHexString(SHA256.HashData(layers.Reference(m,video,actors:true,fill:true))));
                using var digest=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);digest.AppendData(m.Bytes.Span.Slice(0x1420,32));digest.AppendData(m.Bytes.Span.Slice(0x1460,32));digest.AppendData(m.Bytes.Span.Slice(0x33,4));digest.AppendData(m.Bytes.Span.Slice(0x400,544));digest.AppendData(m.Bytes.Span.Slice(0x200,512));digest.AppendData(m.Bytes.Span.Slice(0x17D7,16));geometry.Add(Convert.ToHexString(digest.GetHashAndReset()));
            },observeWrites:layers.Writes,observePalette:layers.Palette);
        return(new(){Motion=motion,Effects=effects.ToArray(),Visuals=new(){Frames=visuals.ToArray()}},new(motion.Frames.Length,largest,hashes.ToArray(),geometry.ToArray()));
    }
}
