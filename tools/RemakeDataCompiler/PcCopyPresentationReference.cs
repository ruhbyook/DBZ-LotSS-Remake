using System.Security.Cryptography;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;

// Additive Scene19 projector; independent entry/collection from SourceProbe.
// No schedules, frame counts or output result keys are guessed here.
public static class PcCopyPresentationReference
{
    public sealed record Evidence(int Frames,int MorphCommandAfterFrame,int FirstDrawOfCopiedBody,int MaximumSprites,int InitialBackdrop,string VenueSha256,string[] FrameHashes,string[] NativeFrameHashes);
    public static (PcSkillClip Clip,Evidence Proof) Build(OriginalEffectData source,OriginalBattleGraphics graphics,
        PcCopyPresentationSourceProbe.Fixture f,Func<byte[],int,byte[]?,string> texture)
    {
        void Check(bool yes,string why){if(!yes)throw new InvalidDataException(why);}
        if(f.PlayerIndex!=0||f.Players.Length is <1 or >9||(uint)f.SelectedEnemy>=f.Enemies.Length||f.Players[0].CardId!=5||f.Air||f.Map!=17)
            throw new ArgumentException("Unqualified Copy fixture owner.");
            var m=new EffectVmMemory(new byte[0x20000]);var video=new OriginalVideoMemory();
            void B(int at,int v)=>m.WriteByte(at,v);void W(int at,int v)=>m.WriteWord(at,v);
            void Put(int at,BattleRecord p)
            {
                B(at,p.SlotFlags);B(at+1,p.CardId);B(at+2,p.Level);W(at+3,p.CurrentHp);W(at+5,p.CurrentKi);W(at+7,(int)p.BaseBattlePower);B(at+9,(int)(p.BaseBattlePower>>16));W(at+10,p.MaxHp);W(at+12,p.MaxKi);
                B(at+14,p.PriorityValue);B(at+18,p.ActionId);B(at+19,p.ActionCursor);B(at+20,p.CardAttack);B(at+21,p.CardDefense);B(at+22,p.Mode);B(at+23,p.DefenseScale);B(at+24,p.Control);B(at+25,p.StatusCounter);B(at+27,p.FavoriteCardStyle);B(at+28,p.OriginalRosterIndex);B(at+29,p.ActionMetadata);B(at+30,p.ActionScale);
            }
            for(var i=0;i<f.Players.Length;i++)Put(0xB00+i*32,f.Players[i]);
            for(var i=0;i<f.Enemies.Length;i++)Put(0xE00+i*32,f.Enemies[i]);
            Put(0x1400,f.Players[0]);Put(0x1440,f.Enemies[f.SelectedEnemy]);
            B(0x1420,5);B(0x1460,f.Enemies[f.SelectedEnemy].CardId);B(0x1480,128);B(0x14A0,128);
            B(0xAF,1);B(0xB1,1);B(0xB2,0x11);B(0x1A0,f.Map);B(0x1E7,f.MapFlags);B(0xD51,f.Terrain);B(0xEA3,63);B(0x14C2,0);W(0x14C3,0);W(0x14C5,f.SelectedEnemy*32);B(0x17D2,0);B(0xAB,2);W(0x2F,f.DeclaredOfflineVisualLatch);
            // Retain the actual nonempty venue, including color0, BEFORE
            // Copy disables BG planes. Zero VRAM/CGRAM is not its backdrop.
            if(f.ScriptedBackground is{} scripted)new PcBattleBackgroundReference(source,m).InitializeIndex(scripted,f.MapFlags);
            else new PcBattleBackgroundReference(source,m).Initialize();
            new OriginalBattleBackgroundUpload(m,video).Upload();B(0x715,1);new OriginalVideoTransfers(source,m,video).ExecuteBlankingUpload();
            var venue=PcBattleArtworkConverter.Background(source,f.Background);
            Check(Hash(venue)==f.NativeVenueSha256,"Actual converted venue equals retained source venue");
            var retainedVenue=OriginalMode0Renderer.Render(video,[new(0x3C,2),new(0x61,3),new(0x69,4),new(0x73,5)],12,0,true);
            Check(retainedVenue.AsSpan().SequenceEqual(venue),"Actual initialized source VRAM/CGRAM renders the native nonempty venue before Copy");
            Check(Enumerable.Range(0,venue.Length/4).Select(i=>Convert.ToHexString(venue.AsSpan(i*4,3))).Distinct().Take(2).Count()==2,"Actual venue control has nonempty varied source color");
            var initialBackdrop=m.ReadWord(0x200);var venuePaletteHash=Hash(video.Cgram.ToArray());var venueVramHash=Hash(video.Vram.ToArray());
            // Reuse only the retained common battle marker OBJ resource and
            // palette. PcBattleEffectReference.Initialize also loads tier5,
            // which does NOT belong to8887's immediate Copy path.
            var scratch=new EffectVmMemory(new byte[0x20000]);new OriginalGraphicsResourceLoader(source,scratch).LoadPlanar(0x08EB84,0x9000);
            foreach(var dst in new ushort[]{0x0F70,0x1F70})
            {video.SetVramAddress(dst,0x80);for(var i=0;i<scratch.ReadWord(0x89);i++)video.WriteVramPort((i&1)!=0,(byte)scratch.ReadByte(0x9000+i));}
            for(var i=0;i<32;i++)B(0x300+i,source.ReadByte(0x10827D+i));
            new OriginalBattleVisualScript(source,m).InitializeBattleTable();
            var layerReference=new PcSkillLayerReference(ownsAllBackgrounds:true,clipArenaHudRow:true);
            var screens=new byte[]{0x3C,0x61,0x69,0x73};var tiles=new byte[]{2,3,4,5};var setupWrites=new List<OriginalPpuWrite>();
            void Writes(IEnumerable<OriginalPpuWrite> writes)
            {
                foreach(var q in writes)
                {
                    setupWrites.Add(q);layerReference.Writes(0,new[]{q});
                    if(q.Register is >=0x2107 and <=0x210A)screens[q.Register-0x2107]=q.Value;
                    else if(q.Register is 0x210B or 0x210C){var i=(q.Register-0x210B)*2;tiles[i]=(byte)(q.Value&7);tiles[i+1]=(byte)(q.Value>>4&7);}
                }
            }
            // Independent manual projection of the literal8887 immediate branch.
            // Unlike probe, never call SelectionPresentation.Start.
            Writes(new OriginalBattleEffectSetup(m).Start(0x5F));
            B(0xB6,2);new OriginalBattleVisualScript(source,m).StartSelected(m.ReadWord(0x14E0));B(0xAC,0);B(0xAB,(m.ReadByte(0xAB)&127)+1);
            new OriginalBattleSkillSetup(source,m).CalculateImmediateResult();
            var immediate=new OriginalCounterattackPresentation(source,m);immediate.ResetScroll();B(0xB0,0x10);immediate.InitializeActors();
            B(0x1429,0);B(0x1469,0);B(0x1427,2);B(0x1467,2);W(0x726,65535);B(0xB6,3);B(0xAB,m.ReadByte(0xAB)+1);
            Check(m.ReadByte(0xB7)==0x5F&&m.ReadByte(0xB6)==3&&m.ReadByte(0xB0)==0x10&&m.ReadByte(0x1427)==2&&m.ReadByte(0x1467)==2&&m.ReadByte(0x1429)==0&&m.ReadByte(0x1469)==0&&m.ReadWord(0x726)==65535&&m.ReadByte(0x1541)==0,"Exact immediate Copy entry, not ordinary phase2/tier5");
            var setup=new{Effect=m.ReadByte(0xB7),Side=m.ReadByte(0x14C2),Phase=m.ReadByte(0xB6),B0=m.ReadByte(0xB0),Tier=m.ReadByte(0x1541),LeftY=m.ReadWord(0x1426),RightY=m.ReadWord(0x1466),LeftFade=m.ReadByte(0x1429),RightFade=m.ReadByte(0x1469),Range=m.ReadWord(0x17E5),Writes=setupWrites.ToArray()};
            var actors=new OriginalActorAnimation(source,m);var drawing=new OriginalBattleObjectPass(source,graphics,m);var camera=new OriginalBattleCamera(m);var upload=new OriginalVideoTransfers(source,m,video);
            var motionFrames=new List<PcMotionFrame>();var effects=new List<PcEffectFrame>();var visuals=new List<PcVisualFrame>();var hashes=new List<string>();var nativeHashes=new List<string>();var sounds=new List<PcMotionCue>();
            var maximumSprites=0;var frame=0;var morph=-1;var done=false;var beforeRng=m.ReadWord(0x2F);
            foreach(var slot in new[]{0x1400,0x1440,0x1460,0x1480})actors.Actor(slot).SoundEffectDispatcher=id=>sounds.Add(new(frame,id));
            for(frame=0;frame<1800;frame++)
            {
                W(0x55,0);var flashed=m.ReadByte(0x153D)!=0;Writes(drawing.ExecuteDrawingPass().ObjectBackgrounds.PpuWrites);
                var end=m.ReadWord(0x55);Check(end<=512&&(end&3)==0,"Source OAM span");for(var i=end;i<512;i+=4)B(0x401+i,240);upload.ExecuteBlankingUpload();
                var layers=Enumerable.Range(0,4).Select(i=>new OriginalMode0Layer(screens[i],tiles[i],(ushort)m.ReadWord(0x17D7+i*4),(ushort)m.ReadWord(0x17D9+i*4))).ToArray();
                var mask=(byte)((m.ReadByte(0xB0)&14)|16);var display=new OriginalTrainingDisplay(layers,mask,(byte)m.ReadByte(0xAE),0x18,15,[(byte)m.ReadByte(0xAE),(byte)m.ReadByte(0xAF),mask,(byte)m.ReadByte(0xB1),(byte)m.ReadByte(0xB2)]);
                var pixels=OriginalTrainingRenderer.RenderArena(source,video,PcHumanTrainingEntry.HdmaSetup(),display,true);
                var arena=pixels.AsSpan(40*256*4,128*256*4).ToArray();
                var native=layerReference.Reference(m,video,actors:true,fill:true);
                Check(native.AsSpan().SequenceEqual(arena),"Copy complete source arena differs from native Mode0/viewport");
                hashes.Add(Hash(arena));nativeHashes.Add(Hash(native));maximumSprites=Math.Max(maximumSprites,end/4);
                var sprites=new List<PcEffectSprite>();
                for(var at=0;at<end;at+=4)
                {
                    var hi=m.ReadByte(0x600+(at>>4))>>((at&12)>>1);var x=m.ReadByte(0x400+at)|((hi&1)<<8);if(x>=256)x-=512;
                    var flags=m.ReadByte(0x403+at);var size=(hi&2)!=0?16:8;var tex=PcBattleEffectReference.Texture(video,m.ReadByte(0x402+at),flags,size);
                    if(!Enumerable.Range(0,size*size).Any(i=>tex[i*4+3]!=0))continue;
                    sprites.Add(new(texture(tex,size,null),x,m.ReadByte(0x401+at),(flags&64)!=0,(flags&128)!=0){Depth=(byte)(3+((flags>>4)&3)*3)});
                }
                effects.Add(new(sprites.ToArray(),[]){Shadows=new(false,false,false)});
                var (overlay,depth)=layerReference.Overlay(m,video);var image=depth.Any(v=>v!=0)?texture(overlay,256,depth):null;
                var rgb=video.Cgram.Span[0]|video.Cgram.Span[1]<<8;byte Expand(int v)=>(byte)((v&31)<<3|(v&31)>>2);
                // Actual retained color0 is always the hardware backdrop,
                // including intervals with no enabled BG plane.
                visuals.Add(new([image],[new(Expand(rgb),Expand(rgb>>5),Expand(rgb>>10))],0,0,false,false,0));
                motionFrames.Add(new(m.ReadWord(0x1424),m.ReadWord(0x1426),m.ReadByte(0x1421)&127,m.ReadByte(0x1422),m.ReadWord(0x1464),m.ReadWord(0x1466),m.ReadByte(0x1461)&127,m.ReadByte(0x1462),m.ReadWord(0x33),m.ReadWord(0x35),m.ReadWord(0x17DF),m.ReadWord(0x17E1),m.ReadWord(0x17E3),m.ReadWord(0x17E5),m.ReadByte(0xB0)));
                camera.ExecuteTick();var old=m.ReadByte(0x143F);var l=actors.ExecuteActorUpdate(0x1400);var e=actors.ExecuteActorUpdate(0x1440);Writes(l.PpuWrites);Writes(e.PpuWrites);
                if(morph<0&&old!=5&&m.ReadByte(0x143F)==5)morph=frame;
                if((m.ReadByte(0xB8)&0xC0)==0xC0){done=true;break;}
                W(0x4F,m.ReadWord(0x4F)+1);W(0x51,m.ReadWord(0x51)+1);
            }
            Check(done&&morph>=0,$"Copy source did not reach3D/both ends:frames{motionFrames.Count},morph{morph},phase{m.ReadByte(0xB6):X2},ready{m.ReadByte(0xB8):X2},sync{m.ReadByte(0xB9):X2},left{actors.Actor(0x1400).CurrentActorStreamCursor3536:X4},right{actors.Actor(0x1440).CurrentActorStreamCursor3536:X4}");
            Check(m.ReadByte(0x1401)==f.Expected.CardId&&m.ReadWord(0x1403)==f.Expected.CurrentHp&&m.ReadWord(0x140A)==f.Expected.MaxHp&&m.ReadLong(0x1407)==f.Expected.BaseBattlePower&&m.ReadWord(0x2F)==beforeRng,"Source3D final body/HP/BP matches actual native Copy and owns no random draw");
            var resultMessage=new OriginalBattleResultApplication(source,m).Apply();
            Check(resultMessage==0x4D&&m.ReadWord(0x1405)==f.Expected.CurrentKi,"Source completed Copy application zeroes active Ki and selects message4D");
            return(new(){Motion=new(){Frames=motionFrames.ToArray(),Cues=sounds.ToArray()},Effects=effects.ToArray(),Visuals=new(){Frames=visuals.ToArray()}},
                new(motionFrames.Count,morph,morph+1,maximumSprites,initialBackdrop,Hash(venue),hashes.ToArray(),nativeHashes.ToArray()));
    }
    private static string Hash(byte[] b)=>Convert.ToHexString(SHA256.HashData(b));
}
