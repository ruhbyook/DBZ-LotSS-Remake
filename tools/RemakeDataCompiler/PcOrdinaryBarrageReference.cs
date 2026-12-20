using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

// External draft: resolved ordinary Ki components, never a complete pair/venue
// raster in the player. Independent source/native composition must qualify it.
public static class PcOrdinaryBarrageReference
{
    public sealed record BodyFrame(int Identity,int Pose,int Flags,int Family,int Fade,int Columns,bool Hidden,string PaletteSha256);
    public sealed record ComponentFrame(BodyFrame Left,BodyFrame Right,int FrontEnd,int ActorEnd,int BackEnd,int FinalEnd,int TerrainMask,int PulseLeft,int PulseRight,string DynamicLayerSha256,PcBattleBackdrop Backdrop);
    public sealed record Evidence(int Frames,int MaximumNonbodySprites,string[] SourceFrameHashes,string[] DrawGeometryPaletteHashes,ComponentFrame[] Components,int CompleteActorSpritesBaked,int CompleteArenaImagesBaked);

    public static JsonElement Selected(JsonElement context,bool enemy=false,int action=3)
    {
        if(context.TryGetProperty(enemy?"SelectedTargetRecord":"SelectedActorRecord",out var selected))return selected;
        if(!enemy&&context.TryGetProperty("PlayerIndex",out var playerIndex))
            return context.GetProperty("Party").EnumerateArray().Single(row=>row.GetProperty("Index").GetInt32()==playerIndex.GetInt32()).GetProperty("Record");
        if(enemy)
        {
            var index=context.TryGetProperty("SelectedEnemyIndex",out var selectedIndex)?selectedIndex.GetInt32():0;
            return context.GetProperty("Enemies").EnumerateArray().Single(row=>row.GetProperty("Index").GetInt32()==index).GetProperty("Record");
        }
        var rows=context.GetProperty("Party").EnumerateArray().ToArray();
        var chosen=rows.Where(row=>row.GetProperty("Record").GetProperty("ActionId").GetInt32()==action&&row.GetProperty("Record").GetProperty("Control").GetInt32()==128).ToArray();
        return (chosen.Length==1?chosen[0]:rows.Single(row=>row.GetProperty("Record").GetProperty("CardId").GetInt32()==(action==7?1:0))).GetProperty("Record");
    }
    public static int Flags(JsonElement context)=>context.TryGetProperty("MapFlags",out var flags)?flags.GetInt32():context.GetProperty("Flags").GetInt32();
    public static void ValidateInput(JsonElement context,int action,int hits,int rank,int modifier)
    {
        var player=Selected(context,false,action);var target=Selected(context,true,action);var actor=player.GetProperty("CardId").GetInt32();var recipient=target.GetProperty("CardId").GetInt32();
        var map=context.GetProperty("Map").GetInt32();var flags=Flags(context);
        if(action is not(3 or 7)||hits is <0 or >4||rank is <0 or >4||modifier is <1 or >4||hits==0&&modifier!=1||
            !(actor==0&&recipient==2&&map==0&&flags==0&&action==3||actor==1&&recipient==2&&map==0&&flags==0&&action==7||actor==9&&recipient==6&&map==9&&flags==1&&action==3||actor==61&&recipient==38&&map==22&&flags==1&&action==7||
              actor==59&&recipient==56&&map==24&&flags==1&&action==3&&context.TryGetProperty("SelectedBarrage",out var selectedBarrage)&&selectedBarrage.GetBoolean()&&
              context.GetProperty("Encounter").GetInt32()==86&&context.GetProperty("Terrain").GetInt32()==0&&context.GetProperty("BackgroundIndex").GetInt32()==0&&
              context.GetProperty("SelectionFinish").GetBoolean()&&context.TryGetProperty("EffectEntryAfterHeader",out var effectEntry)&&effectEntry.GetBoolean())||
            context.TryGetProperty("Air",out var air)&&air.GetBoolean())throw new InvalidDataException("Unqualified ordinary-barrage input binding/profile.");
    }
    internal static OriginalVideoMemory InitializeArena(OriginalEffectData data,EffectVmMemory m,JsonElement context)
    {
        var video=new OriginalVideoMemory();var separate=new EffectVmMemory(new byte[0x20000]);new OriginalGraphicsResourceLoader(data,separate).LoadPlanar(0x08EB84,0x9000);
        foreach(var destination in new ushort[]{0x0F70,0x1F70}){video.SetVramAddress(destination,0x80);for(var i=0;i<separate.ReadWord(0x89);i++)video.WriteVramPort((i&1)!=0,(byte)separate.ReadByte(0x9000+i));}
        for(var i=0;i<32;i++)m.WriteByte(0x300+i,data.ReadByte(0x10827D+i));
        m.WriteByte(0xAF,1);m.WriteByte(0xB1,1);m.WriteByte(0xB2,0x11);m.WriteByte(0x1A0,context.GetProperty("Map").GetInt32());m.WriteByte(0xD51,context.GetProperty("Terrain").GetInt32());m.WriteByte(0x1E7,Flags(context));m.WriteByte(0x164B,context.GetProperty("BackgroundIndex").GetInt32());
        m.WriteByte(0xEA3,context.TryGetProperty("Encounter",out var encounter)?encounter.GetInt32():5);
        new PcBattleBackgroundReference(data,m).InitializeIndex(context.GetProperty("BackgroundIndex").GetInt32(),Flags(context));new OriginalBattleBackgroundUpload(m,video).Upload();m.WriteByte(0x715,1);return video;
    }
    internal static void InitializeRecords(EffectVmMemory m,JsonElement context,int action,int modifier)
    {
        void B(int at,int value)=>m.WriteByte(at,value);void W(int at,int value)=>m.WriteWord(at,value);
        void Record(int at,JsonElement r)
        {
            int I(string name)=>r.GetProperty(name).GetInt32();B(at,I("SlotFlags"));B(at+1,I("CardId"));B(at+2,I("Level"));W(at+3,I("CurrentHp"));W(at+5,I("CurrentKi"));var bp=r.GetProperty("BaseBattlePower").GetInt64();W(at+7,(int)bp);B(at+9,(int)(bp>>16));W(at+10,I("MaxHp"));W(at+12,I("MaxKi"));
            foreach(var (offset,name) in new[]{(14,"PriorityValue"),(18,"ActionId"),(19,"ActionCursor"),(20,"CardAttack"),(21,"CardDefense"),(22,"Mode"),(23,"DefenseScale"),(24,"Control"),(25,"StatusCounter"),(27,"FavoriteCardStyle"),(28,"OriginalRosterIndex"),(29,"ActionMetadata"),(30,"ActionScale")})B(at+offset,I(name));
        }
        if(context.TryGetProperty("FrameCounter",out var sourceFrameCounter))
        {
            var initialFrameCounter=sourceFrameCounter.GetInt32();
            if(initialFrameCounter is <0 or >65535)throw new InvalidDataException("The source frame counter must fit16 bits.");
            W(0x4F,initialFrameCounter);
        }
        if (context.TryGetProperty("SelectedBarrage", out var selectedBarrage) && selectedBarrage.GetBoolean() ||
            context.TryGetProperty("EffectEntryAfterHeader", out var sourceEntry) && sourceEntry.GetBoolean())
        {
            var clock4F = context.GetProperty("SourceClock4F").GetInt32();
            var clock51 = context.GetProperty("SourceClock51").GetInt32();
            if (action is not (3 or 7) || clock4F is < 0 or > 65535 || clock51 is < 0 or > 65535 ||
                !context.TryGetProperty("FrameCounter", out var frameCounter) || frameCounter.GetInt32() != clock4F)
                throw new InvalidDataException("Selected barrage clocks must retain the captured independent source counters.");
            W(0x4F, clock4F);
            W(0x51, clock51);
            B(0x1EE, context.GetProperty("SourcePreviousKaioken").GetBoolean() ? 0x80 : 0);
        }
        var latch=context.TryGetProperty("Latch",out var sourceLatch)?sourceLatch.GetInt32():0x34;
        var staged=context.TryGetProperty("Staged",out var sourceStage)?sourceStage.GetInt32():0;
        if(latch is <0 or >255||staged is <0 or >255)throw new InvalidDataException("Barrage latch and staged mode must fit source bytes.");
        Record(0x1400,Selected(context,false,action));Record(0x1440,Selected(context,true,action));B(0x1412,action);B(0x14D3,modifier);B(0x14C7,2);B(0x2F,latch);W(0x14E4,0);B(0x14E8,staged);
        var player=context.TryGetProperty("PlayerIndex",out var selectedIndex)?selectedIndex.GetInt32():context.GetProperty("Party").EnumerateArray().Single(row=>row.GetProperty("Record").GetProperty("CardId").GetInt32()==Selected(context,false,action).GetProperty("CardId").GetInt32()).GetProperty("Index").GetInt32();
        var enemy=context.TryGetProperty("SelectedEnemyIndex",out var e)?e.GetInt32():0;W(0x14C3,player*32);W(0x14C5,enemy*32);
    }
    public static (PcSkillClip Clip,Evidence Proof) Build(OriginalEffectData source,OriginalBattleGraphics graphics,JsonElement context,int action,int hits,int rank,int modifier,Func<byte[],int,byte[]?,string> texture)
    {
        var rawDamage=context.TryGetProperty("RawDamage",out var suppliedDamage)?suppliedDamage.GetInt32():100;
        if(rawDamage is <0 or >0xFFFFFF)throw new InvalidDataException("Raw Barrage damage must fit the source24-bit result.");
        ValidateInput(context,action,hits,rank,modifier);var player=Selected(context,false,action).GetProperty("CardId").GetInt32();var target=Selected(context,true,action).GetProperty("CardId").GetInt32();var flags=Flags(context);
        var dynamic=new PcSkillLayerReference(clipArenaHudRow:true);var complete=new PcSkillLayerReference(ownsAllBackgrounds:true,clipArenaHudRow:true);var effects=new List<PcEffectFrame>();var visuals=new List<PcVisualFrame>();var rows=new List<ComponentFrame>();var hashes=new List<string>();var geometry=new List<string>();
        byte[] columns=[255,255];bool[] guarded=[false,false],uploaded=[false,false];int?[] masks=[null,null];string?[] actorPalettes=[null,null];var overlays=new Dictionary<string,string?>();var maximum=0;var ownsBackdrop=false;
        string Hash(ReadOnlySpan<byte> bytes)=>Convert.ToHexString(SHA256.HashData(bytes));
        var motion=PcPhysicalMotionReference.Build(source,action+31,false,false,hits==0?0:1+Math.Min(3,rank),flags,graphics:graphics,skill:true,playerIdentity:player,enemyIdentity:target,resultOverride:new BattleResultState(hits,rank,rawDamage),ordinaryBarrage:context,ordinaryBarrageModifier:modifier,
            observeDisplay:(frame,lane,tick)=>{if(lane is 0 or 2){uploaded[lane/2]=tick.Display.UploadedBytes.HasValue;masks[lane/2]=tick.Fade.Mask;}},
            observeWrites:(frame,writes)=>{dynamic.Writes(frame,writes);complete.Writes(frame,writes);},observePalette:(frame,m,tick)=>{dynamic.Palette(frame,m,tick);complete.Palette(frame,m,tick);if(tick.BackgroundUpdated)ownsBackdrop=true;},
            observeEffects:(frame,m,video,frontEnd,actorEnd,backEnd)=>
            {
                if(m.ReadByte(0x1480)<128||m.ReadByte(0x14A0)<128)throw new NotSupportedException($"Ordinary barrage has an auxiliary body at frame{frame}.");
                if(m.ReadByte(0x153B)!=0||m.ReadByte(0x153C)!=0)throw new NotSupportedException($"Ordinary barrage requires an actor palette-pulse binding at frame{frame}.");
                if(m.ReadByte(0x1420)!=player&&m.ReadByte(0x1420)!=128||m.ReadByte(0x1460)!=target&&m.ReadByte(0x1460)!=128)throw new NotSupportedException("Barrage changes a body identity.");
                for(var side=0;side<2;side++)
                {
                    var palette=Hash(video.Cgram.Span.Slice(0x120+side*32,32));actorPalettes[side]??=palette;
                    if(actorPalettes[side]!=palette)throw new NotSupportedException($"Ordinary barrage changes body palette{side} at frame{frame}; bind its palette plan before allowing this profile.");
                    if(uploaded[side]){var mask=masks[side]??65535;if((mask&255)!=(mask>>8))throw new NotSupportedException("An ordinary barrage fade needs indexed body colors.");columns[side]=(byte)mask;guarded[side]=masks[side].HasValue&&m.ReadByte(0x1429+side*64)<128;}
                }
                PcEffectSprite[] Range(int start,int end)
                {
                    if(start<0||end<start||end>512||((start|end)&3)!=0)throw new InvalidDataException("Invalid nonbody OAM span.");var list=new List<PcEffectSprite>();
                    for(var at=start;at<end;at+=4){var high=m.ReadByte(0x600+(at>>4))>>((at&12)>>1);var x=m.ReadByte(0x400+at)|((high&1)<<8);if(x>=256)x-=512;var f=m.ReadByte(0x403+at);var size=(high&2)!=0?16:8;var pixels=PcBattleEffectReference.Texture(video,m.ReadByte(0x402+at),f,size);if(!Enumerable.Range(0,size*size).Any(i=>pixels[i*4+3]!=0))continue;list.Add(new(texture(pixels,size,null),x,m.ReadByte(0x401+at),(f&64)!=0,(f&128)!=0){Depth=(byte)(3+((f>>4)&3)*3)});}return list.ToArray();
                }
                var leftHidden=m.ReadByte(0x1420)==128;var rightHidden=m.ReadByte(0x1460)==128;var phase=m.ReadByte(0x1506);var effect=m.ReadByte(0xB7);var enabled=effect!=0x12;if((phase&3)==1&&effect<0x70)enabled&=effect==0x1F?m.ReadByte(0x14C1) is 0x13 or 0x17:effect<0x15||effect is 0x1A or 0x1B;
                var front=Range(0,frontEnd);var back=Range(actorEnd,backEnd);maximum=Math.Max(maximum,front.Length+back.Length);effects.Add(new(front,back){Shadows=new(enabled,!leftHidden&&m.ReadByte(0x1429)==0,!rightHidden&&m.ReadByte(0x1469)==0)});
                var key=dynamic.Key(m,video);if(!overlays.TryGetValue(key,out var overlay)){var (pixels,depth)=dynamic.Overlay(m,video);if(!pixels.SequenceEqual(dynamic.Reference(m,video)))throw new InvalidDataException("Split barrage dynamic planes differ from source.");overlay=depth.Any(p=>p!=0)?texture(pixels,256,depth):null;overlays.Add(key,overlay);}
                var rgb=video.Cgram.Span[0]|video.Cgram.Span[1]<<8;byte Expand(int value)=>(byte)((value&31)<<3|(value&31)>>2);var backdrop=new PcBattleBackdrop(Expand(rgb),Expand(rgb>>5),Expand(rgb>>10));var terrain=dynamic.TerrainMask(m);
                // Before the first source palette write, null binds the live
                // arena backdrop even while planes are hidden. Once written,
                // the explicit source color remains below live terrain. No
                // venue color is baked into the shared initial wait.
                visuals.Add(new([overlay],[ownsBackdrop?backdrop:null],leftHidden?(byte)0:columns[0],rightHidden?(byte)0:columns[1],!leftHidden&&guarded[0],!rightHidden&&guarded[1],terrain));
                BodyFrame Body(int side){var at=0x1420+side*64;return new(m.ReadByte(at),m.ReadByte(at+1)&127,m.ReadByte(at+2)^(m.ReadByte(at+8)==25?64:0),m.ReadByte(at+20),m.ReadByte(at+9),side==0?visuals[^1].LeftColumns:visuals[^1].RightColumns,m.ReadByte(at)==128,actorPalettes[side]!);}
                rows.Add(new(Body(0),Body(1),frontEnd,actorEnd,backEnd,m.ReadWord(0x55),terrain,m.ReadByte(0x153B),m.ReadByte(0x153C),Hash(dynamic.Reference(m,video)),backdrop));hashes.Add(Hash(complete.Reference(m,video,actors:true,fill:true)));
                using var digest=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);digest.AppendData(m.Bytes.Span.Slice(0x1420,32));digest.AppendData(m.Bytes.Span.Slice(0x1460,32));digest.AppendData(m.Bytes.Span.Slice(0x33,4));digest.AppendData(m.Bytes.Span.Slice(0x400,544));digest.AppendData(m.Bytes.Span.Slice(0x200,512));digest.AppendData(m.Bytes.Span.Slice(0x17D7,16));geometry.Add(Convert.ToHexString(digest.GetHashAndReset()));
            });
        return(new(){Motion=motion,Effects=effects.ToArray(),Visuals=new(){Frames=visuals.ToArray()}},new(motion.Frames.Length,maximum,hashes.ToArray(),geometry.ToArray(),rows.ToArray(),0,0));
    }
}
