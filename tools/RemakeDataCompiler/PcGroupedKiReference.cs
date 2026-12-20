using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;

// Typed producer independent of the retained-assembly/TrainingRenderer probe.
// This exact venue owns its whole initialized arena and actual complete OAM.
public static class PcGroupedKiReference
{
    public sealed record Evidence(int Frames,int MaximumSprites,string[] FrameHashes);
    public static (PcSkillClip Clip,Evidence Proof) Build(OriginalEffectData source,OriginalBattleGraphics graphics,JsonElement packet,JsonElement context,Func<byte[],int,byte[]?,string> texture)
    {
        int I(string key)=>context.GetProperty(key).GetInt32();
        var actor=I("Actor");var target=I("Recipient");var action=I("Action");var result=I("Result");var phase=I("GroupPhase");var casterIndex=I("CasterIndex");var targetIndex=I("PhysicalTarget");var flags=I("Flags");
        if(actor!=10||target!=6||action!=18||I("Map")!=5||I("Terrain")!=0||flags!=0||context.GetProperty("Air").GetBoolean()||context.GetProperty("Enemy").GetBoolean()||result is <0 or >4||phase is <0 or >2)throw new InvalidDataException("Unqualified Krillin/Saibaman group source venue.");
        var m=new EffectVmMemory(new byte[0x20000]);void B(int at,int v)=>m.WriteByte(at,v);void W(int at,int v)=>m.WriteWord(at,v);
        var players=packet.GetProperty("BeforePlayers").EnumerateArray().ToArray();var enemies=packet.GetProperty("BeforeEnemies").EnumerateArray().ToArray();var formations=packet.GetProperty("BeforeFormations").EnumerateArray().Select(v=>v.GetInt32()).ToArray();
        if(players.Length!=6||enemies.Length!=5||(uint)casterIndex>=players.Length||(uint)targetIndex>=enemies.Length||players[casterIndex].GetProperty("CardId").GetInt32()!=actor||enemies[targetIndex].GetProperty("CardId").GetInt32()!=target)throw new InvalidDataException("Changed actual grouped roster.");
        // Same explicit physical-row projection as OriginalCampaignRecords;
        // its arbitrary-address writer is internal to the source assembly.
        void Row(int at,JsonElement json)
        {
            var p=JsonSerializer.Deserialize<BattleRecordSnapshot>(json.GetRawText())!;
            B(at,p.SlotFlags);B(at+1,p.CardId);B(at+2,p.Level);W(at+3,p.CurrentHp);W(at+5,p.CurrentKi);W(at+7,(int)p.BaseBattlePower);B(at+9,(int)(p.BaseBattlePower>>16));W(at+10,p.MaxHp);W(at+12,p.MaxKi);B(at+14,p.PriorityValue);
            B(at+18,p.ActionId);B(at+19,p.ActionCursor);B(at+20,p.CardAttack);B(at+21,p.CardDefense);B(at+22,p.Mode);B(at+23,p.DefenseScale);B(at+24,p.Control);B(at+25,p.StatusCounter);B(at+27,p.FavoriteCardStyle);B(at+28,p.OriginalRosterIndex);B(at+29,p.ActionMetadata);B(at+30,p.ActionScale);
        }
        for(var i=0;i<players.Length;i++)Row(0xB00+i*32,players[i]);
        for(var i=0;i<enemies.Length;i++){Row(0xE00+formations[i]*32,enemies[i]);B(0xE18+formations[i]*32,128);}
        var card=packet.GetProperty("Hand")[0];var selected=packet.GetProperty("Resolved");var active=0xB00+casterIndex*32;
        B(active+0x12,action);B(active+0x14,card.GetProperty("Attack").GetInt32());B(active+0x15,card.GetProperty("Defense").GetInt32());B(active+0x16,card.GetProperty("Style").GetInt32());B(active+0x18,phase==0?128:phase==1?136:248);B(active+0x1D,selected.GetProperty("Metadata").GetInt32());B(active+0x1E,selected.GetProperty("Scale").GetInt32());
        for(var i=0;i<32;i++){B(0x1400+i,m.ReadByte(active+i));B(0x1440+i,m.ReadByte(0xE00+formations[targetIndex]*32+i));}
        B(0x1420,actor);B(0x1460,target);B(0x14C2,0);W(0x14C3,casterIndex*32);W(0x14C5,formations[targetIndex]*32);B(0x14C7,phase==0?0x40:phase==1?0x44:0x54);B(0x14D3,result==0?1:0);B(0x2F,0x34);B(0x14CC,result==0?0:1);B(0x14CD,result==0?0:result-1);W(0x14CF,100);B(0x1480,128);B(0x14A0,128);B(0xEA3,19);B(0x1A0,5);B(0xD51,0);B(0x1E7,flags);B(0x17D2,0);B(0xAF,1);B(0xB1,1);B(0xB2,0x11);
        var video=new OriginalVideoMemory();new OriginalGraphicsResourceLoader(source,m).LoadPlanar(0x08EB84,0x9000);
        foreach(var destination in new ushort[]{0x0F70,0x1F70}){video.SetVramAddress(destination,0x80);for(var i=0;i<m.ReadWord(0x89);i++)video.WriteVramPort((i&1)!=0,(byte)m.ReadByte(0x9000+i));}
        for(var i=0;i<32;i++)B(0x300+i,source.ReadByte(0x10827D+i));
        new OriginalBattleBackgroundInitialization(source,m).Initialize();new OriginalBattleBackgroundUpload(m,video).Upload();B(0x715,1);
        var layers=new PcSkillLayerReference(ownsAllBackgrounds:true,clipArenaHudRow:true);
        layers.Writes(0,new OriginalBattleEffectSetup(m).Start(0x31));var setup=new OriginalCounterattackPresentation(source,m);setup.ResetScroll();setup.InitializeActors();
        if(phase==0){B(0xB6,2);B(0x1427,2);B(0x1467,2);B(0x1541,2);layers.Writes(0,new OriginalImpactAnimation(source,m).StartTierGraphics(5));}
        else{B(0xB0,0x10);B(0x1429,0);B(0x1469,0);B(0x1427,2);B(0x1467,2);W(0x726,65535);B(0xB6,3);}
        var marker=new OriginalHitMarkerAnimation(source,m);var objects=new OriginalObjectAnimation(source,m);var timed=new OriginalTimedObjectAnimation(source,m);var display=new OriginalActorDisplay(source,graphics,m);var palette=new OriginalActorPalettePulse(source,m);var backgrounds=new OriginalBackgroundAnimation(source,m);var shadows=new OriginalActorShadows(source,m);var auxiliary=new OriginalAuxiliaryActorAnimation(m);var uploads=new OriginalVideoTransfers(source,m,video);var camera=new OriginalBattleCamera(m);var actors=new OriginalActorAnimation(source,m);
        uploads.ExecuteBlankingUpload();var frames=new List<PcMotionFrame>();var cues=new List<PcMotionCue>();var effects=new List<PcEffectFrame>();var visuals=new List<PcVisualFrame>();var hashes=new List<string>();var overlays=new Dictionary<string,string?>();var frame=0;var largest=0;
        foreach(var slot in new[]{0x1400,0x1440,0x1460,0x1480})actors.Actor(slot).SoundEffectDispatcher=id=>cues.Add(new(frame,checked((byte)id)));
        for(frame=0;frame<1800;frame++)
        {
            W(0x55,0);marker.ExecuteTick();objects.ExecuteTick(0);timed.ExecuteTick();
            layers.Writes(frame,display.ExecuteDisplayAndFade(0).Display.PpuWrites);
            var next=m.ReadByte(0x14E8)==2?4:2;
            for(var n=0;;n++)
            {
                if(n>=16)throw new InvalidDataException("Grouped actor lane ordering did not terminate.");
                if(next==2){if(m.ReadByte(0x1D6)<128)layers.Writes(frame,display.ExecuteDisplayAndFade(2).Display.PpuWrites);next=m.ReadByte(0x14E8)==2?6:4;}
                else if(next==4){layers.Writes(frame,display.ExecuteDisplayAndFade(4).Display.PpuWrites);next=m.ReadByte(0x14E8)==2?2:6;}
                else{layers.Writes(frame,display.ExecuteDisplayAndFade(6).Display.PpuWrites);break;}
            }
            palette.ExecuteTick();layers.Writes(frame,backgrounds.ExecuteTick(0).PpuWrites);layers.Writes(frame,backgrounds.ExecuteTick(16).PpuWrites);objects.ExecuteTick(8);objects.ExecuteTick(16);shadows.ExecuteTick();auxiliary.ExecuteTick();
            var end=m.ReadWord(0x55);if(end>512||(end&3)!=0)throw new InvalidDataException("Invalid grouped complete OAM.");for(var at=end;at<512;at+=4)B(0x401+at,240);uploads.ExecuteBlankingUpload();
            var sprites=new List<PcEffectSprite>();for(var at=0;at<end;at+=4)
            {
                var high=m.ReadByte(0x600+(at>>4))>>((at&12)>>1);var x=m.ReadByte(0x400+at)|((high&1)<<8);if(x>=256)x-=512;var f=m.ReadByte(0x403+at);var size=(high&2)!=0?16:8;var pixels=PcBattleEffectReference.Texture(video,m.ReadByte(0x402+at),f,size);
                if(!Enumerable.Range(0,size*size).Any(i=>pixels[i*4+3]!=0))continue;sprites.Add(new(texture(pixels,size,null),x,m.ReadByte(0x401+at),(f&64)!=0,(f&128)!=0){Depth=(byte)(3+((f>>4)&3)*3)});
            }
            largest=Math.Max(largest,end/4);effects.Add(new(sprites.ToArray(),[]){Shadows=new(false,false,false)});
            var key=layers.Key(m,video);if(!overlays.TryGetValue(key,out var overlay)){var(pixels,depth)=layers.Overlay(m,video);if(!pixels.SequenceEqual(layers.Reference(m,video)))throw new InvalidDataException("Grouped BG decomposition differs from source.");overlay=depth.Any(d=>d!=0)?texture(pixels,256,depth):null;overlays.Add(key,overlay);}
            var rgb=video.Cgram.Span[0]|video.Cgram.Span[1]<<8;byte E(int n)=>(byte)((n&31)<<3|(n&31)>>2);visuals.Add(new([overlay],[new(E(rgb),E(rgb>>5),E(rgb>>10))],0,0,false,false,0));hashes.Add(Convert.ToHexString(SHA256.HashData(layers.Reference(m,video,actors:true,fill:true))));
            frames.Add(new(m.ReadWord(0x1424),m.ReadWord(0x1426),m.ReadByte(0x1421)&127,m.ReadByte(0x1422)^(m.ReadByte(0x1428)==25?64:0),m.ReadWord(0x1464),m.ReadWord(0x1466),m.ReadByte(0x1461)&127,m.ReadByte(0x1462)^(m.ReadByte(0x1468)==25?64:0),m.ReadWord(0x33),m.ReadWord(0x35),m.ReadWord(0x17DF),m.ReadWord(0x17E1),m.ReadWord(0x17E3),m.ReadWord(0x17E5),m.ReadByte(0xB0)));
            camera.ExecuteTick();var left=actors.ExecuteActorUpdate(0x1400);var right=actors.ExecuteActorUpdate(0x1440);layers.Writes(frame,left.PpuWrites);layers.Writes(frame,right.PpuWrites);if(right.Palette is{} p)layers.Palette(frame,m,p);
            if(m.ReadByte(0x24)==0x8C||m.ReadByte(0x15E8)!=0)throw new NotSupportedException("Unqualified grouped auxiliary owner.");
            if((m.ReadByte(0xB8)&0xC0)==0xC0)return(new(){Motion=new(){Frames=frames.ToArray(),Cues=cues.ToArray()},Effects=effects.ToArray(),Visuals=new(){Frames=visuals.ToArray()}},new(frames.Count,largest,hashes.ToArray()));
            W(0x4F,m.ReadWord(0x4F)+1);W(0x51,m.ReadWord(0x51)+1);
        }
        throw new InvalidDataException("Grouped source did not reach both actor boundaries.");
    }
}
