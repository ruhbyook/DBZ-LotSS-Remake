using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

internal static partial class PcOrdinaryBarrageBindingChecks
{
    internal static object RunTimeFreezeVegetaComponents(PcContent content,byte[] rom,string fixturePacket,string sourceProof,string priorSourceProof,string priorNativeProof,string componentManifest)
    {
        var checks=0;var frames=0;var bodies=0;var offsets=0;var nonzero=0;var visible=new int[2];var differentRecipientFrames=0;
        void Check(bool yes,string why){checks++;if(!yes)throw new InvalidDataException(why);}
        string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes));
        string FileHash(string path){using var stream=File.OpenRead(path);return Convert.ToHexString(SHA256.HashData(stream));}
        var packetBytes=File.ReadAllBytes(fixturePacket);var sourceBytes=File.ReadAllBytes(sourceProof);var oldSourceBytes=File.ReadAllBytes(priorSourceProof);var nativeBytes=File.ReadAllBytes(priorNativeProof);
        using var packet=JsonDocument.Parse(packetBytes);using var source=JsonDocument.Parse(sourceBytes);using var priorSource=JsonDocument.Parse(oldSourceBytes);using var priorNative=JsonDocument.Parse(nativeBytes);using var manifest=JsonDocument.Parse(File.ReadAllBytes(componentManifest));
        var p=packet.RootElement;var s=source.RootElement;var old=priorSource.RootElement;var retained=priorNative.RootElement;var report=manifest.RootElement;
        Check(Hash(rom)=="F5226E5174E8EEE85FF4700A99BE8E35759F41419C97295C73DD33B3CD16010C"&&Hash(packetBytes)=="E9C528E0E48958F6EB7E36D9CEE07EBF37BA8D6D39DDF336B3B8F8961D4FF343"&&
            Hash(sourceBytes)=="251888BE80ACD36466E45E1DD780F9A5AC1241AD46DD4D218A0D77885B773B22"&&Hash(oldSourceBytes)=="F51C7477F18F6417DF02611701D68E865E5BE13F980DAD5B05023BB2323FA47A"&&Hash(nativeBytes)=="8A48984D6F0F15122DB36934A92197EED118FA78D8A474BE91AC79D40F72C3F7","Exact alternate/retained native/source/cartridge pins");
        Check(s.GetProperty("Passed").GetBoolean()&&s.GetProperty("SourceCases").GetInt32()==1&&s.GetProperty("DeterministicRepeats").GetInt32()==1&&s.GetProperty("ActualObservedProfileIncluded").GetBoolean()&&
            s.GetProperty("Actor").GetInt32()==37&&s.GetProperty("Target").GetInt32()==80&&s.GetProperty("NativeContextSha256").GetString()==Hash(packetBytes)&&s.GetProperty("NativeLibraryCalls").GetInt32()==0&&!s.GetProperty("OriginalCpuExecuted").GetBoolean()&&s.GetProperty("RawFlow14C7").GetInt32()==0,"Independent actual GuldoAttack2/Vegeta80 source projection");
        Check(retained.GetProperty("Passed").GetBoolean()&&retained.GetProperty("NativeClip").GetInt32()==5459&&retained.GetProperty("StrictNativeSourceFrames").GetInt32()==173&&retained.GetProperty("IsolatedBodyRgbaComparisons").GetInt32()==346&&retained.GetProperty("Target").GetInt32()==66,"Full first-recipient173/body proof retained by hash without rerendering");
        const string suffix=".time-freeze-components.json";Check(componentManifest.EndsWith(suffix,StringComparison.Ordinal),"Original shared component sidecar");var archivePath=componentManifest[..^suffix.Length];var contentSha=FileHash(archivePath);
        Check(report.GetProperty("Passed").GetBoolean()&&report.GetProperty("ContentSha256").GetString()==contentSha&&report.GetProperty("Contexts").GetArrayLength()==5&&report.GetProperty("Contexts").EnumerateArray().All(r=>r.GetProperty("NativeClip").GetInt32()==5459)&&
            report.GetProperty("ActualTracksAdded").GetInt32()==0&&report.GetProperty("CompleteActorSpritesBaked").GetInt32()==0&&report.GetProperty("CompleteArenaImagesBaked").GetInt32()==0,"Existing unused clip5459 only; no additional conversion, track, body or venue film");
        using(var archive=ZipFile.OpenRead(archivePath)){using var input=archive.GetEntry("game.json")!.Open();using var bytes=new MemoryStream();input.CopyTo(bytes);Check(Hash(bytes.ToArray())==content.Identity,"Loaded native data is the unchanged shared component archive");}
        var row=s.GetProperty("Cases")[0];var first=old.GetProperty("Cases").EnumerateArray().Single(r=>r.GetProperty("Hits").GetInt32()==4&&r.GetProperty("Rank").GetInt32()==4);
        Check(row.GetProperty("RawHits").GetInt32()==4&&row.GetProperty("Rank").GetInt32()==4&&row.GetProperty("Modifier").GetInt32()==0&&row.GetProperty("Latch").GetInt32()==22&&row.GetProperty("Damage24").GetInt32()==291618&&row.GetProperty("EnemyIndex").GetInt32()==1&&row.GetProperty("PlayerIndex").GetInt32()==1&&
            p.GetProperty("SelectedActorRecord").GetProperty("CardAttack").GetInt32()==2&&p.GetProperty("SelectedTargetRecord").GetProperty("CardId").GetInt32()==80,"Actual second recipient and naturalAttack2 local result; no forcedAttack5/Gohan substitution");
        foreach(var field in new[]{"Frames","MotionFields","Sounds","PlaneChanges","PaletteEvents"})Check(JsonNode.DeepEquals(JsonNode.Parse(row.GetProperty(field).GetRawText()),JsonNode.Parse(first.GetProperty(field).GetRawText())),"Shared typed motion/cues/planes/palette plan exact across real recipients: "+field);
        var art=content.Data.BattleArtwork!;var clip=art.Skills!.Clips[5459];var motions=row.GetProperty("MotionFields").Deserialize<PcMotionFrame[]>()!;var cues=row.GetProperty("Sounds").Deserialize<PcMotionCue[]>()!;
        Check(clip.Motion.Frames.Length==173&&clip.Motion.Frames.SequenceEqual(motions)&&clip.Motion.Cues.SequenceEqual(cues)&&cues.SequenceEqual(new[]{new PcMotionCue(8,24)}),"Same existing173-frame/cue8-command24 clip");
        var draw=row.GetProperty("DrawComponents").EnumerateArray().ToArray();var originalDraw=first.GetProperty("DrawComponents").EnumerateArray().ToArray();var hashes=row.GetProperty("FrameHashes").EnumerateArray().Select(v=>v.GetString()).ToArray();
        var original=new OriginalEffectData(rom);var columns=new byte[]{255,255};var guarded=new[]{false,false};var arena=row.GetProperty("BackgroundIndex").GetInt32();
        for(var f=0;f<173;f++)
        {
            var c=draw[f].GetProperty("Components");var prior=originalDraw[f].GetProperty("Components");var motion=clip.Motion.Frames[f];var visual=clip.Visuals.Frames[f];var effects=clip.Effects[f];
            Check(c.GetProperty("BackgroundOnlySha256").GetString()==prior.GetProperty("BackgroundOnlySha256").GetString()&&c.GetProperty("EnemyCgram").GetString()==prior.GetProperty("EnemyCgram").GetString()&&
                c.GetProperty("BodyOnly").EnumerateArray().Single(v=>v.GetProperty("Lane").GetInt32()==2).GetProperty("Sha256").GetString()==prior.GetProperty("BodyOnly").EnumerateArray().Single(v=>v.GetProperty("Lane").GetInt32()==2).GetProperty("Sha256").GetString(),"Actual source retains shared BG/Guldo body and palette");
            Check(!c.GetProperty("AuxiliaryLanePresent").GetBoolean()&&c.GetProperty("PlayerPulse").GetInt32()==0&&c.GetProperty("EnemyPulse").GetInt32()==0,"No extra unrepresented actor/palette pulse");
            var color=c.GetProperty("Backdrop").GetInt32();byte Expand(int v)=>(byte)(((v&31)<<3)|((v&31)>>2));Check((visual.Fills[0]??art.Motion!.Backdrops[arena])==new PcBattleBackdrop(Expand(color),Expand(color>>5),Expand(color>>10)),"Same inherited source arena backdrop");
            foreach(var side in new[]{0,1})
            {
                var lane=side*2;var identity=side==0?80:37;var span=c.GetProperty("ActorSpans").EnumerateArray().Single(v=>v.GetProperty("Lane").GetInt32()==lane);var hidden=span.GetProperty("Hidden").GetBoolean();var pose=span.GetProperty("Pose").GetInt32();var flags=span.GetProperty("Flags").GetInt32()^(span.GetProperty("MirrorState").GetInt32()==25?64:0);
                Check(span.GetProperty("Identity").GetInt32()==identity&&art.Poses!.Families[identity]==original.ReadByte(0x1ECB09+identity*4)&&span.GetProperty("DistanceIndex").GetInt32()==art.Poses.Families[identity]&&
                    (side==0?motion.LeftPose:motion.RightPose)==pose&&(side==0?motion.LeftFlags:motion.RightFlags)==flags,"Actual80/37 pose/family/mirror uses shared motion and each actor's own atlas");
                if(span.GetProperty("UploadedBytes").ValueKind!=JsonValueKind.Null){var mask=span.GetProperty("Mask");var word=mask.ValueKind==JsonValueKind.Null?65535:mask.GetInt32();Check((word&255)==(word>>8),"Qualified source repeated column mask");columns[side]=(byte)word;guarded[side]=mask.ValueKind!=JsonValueKind.Null&&span.GetProperty("Fade").GetInt32()<128;}
                Check((side==0?visual.LeftColumns:visual.RightColumns)==(hidden?0:columns[side])&&(side==0?visual.LeftGuarded:visual.RightGuarded)==(!hidden&&guarded[side]),"Reused component has exact actual80 body visibility/upload mask");
                var offset=art.Poses.Offset(identity,pose,(flags&64)!=0);Check(offset==Offset(original,identity,pose,(flags&64)!=0),"Independent actual-family body offset");offsets++;if(offset!=(0,0))nonzero++;
                var body=Body(content,motion,visual,identity,side);var expected=c.GetProperty("BodyOnly").EnumerateArray().Single(v=>v.GetProperty("Lane").GetInt32()==lane);
                Check(Hash(body)==expected.GetProperty("Sha256").GetString(),"Actual native80/37 atlas palette/geometry equals isolated source at "+f+"/"+side);bodies++;if(expected.GetProperty("OpaquePixels").GetInt32()>0)visible[side]++;
                if(side==0&&expected.GetProperty("Sha256").GetString()!=prior.GetProperty("BodyOnly").EnumerateArray().Single(v=>v.GetProperty("Lane").GetInt32()==0).GetProperty("Sha256").GetString())differentRecipientFrames++;
            }
            void Effects(PcEffectSprite[] sprites,string name){var rgba=new byte[256*128*4];PcBattleRenderer.RenderEffects(content,sprites,rgba);Clip(rgba);Check(Hash(rgba)==c.GetProperty(name).GetProperty("Sha256").GetString()&&c.GetProperty(name).GetProperty("Sha256").GetString()==prior.GetProperty(name).GetProperty("Sha256").GetString(),"Same exact nonbody "+name);}
            Effects(effects.Front,"FrontEffects");Effects(effects.Back,"BackEffects");
            var background=new byte[256*128*4];var depth=new byte[256*128];PcBattleRenderer.RenderBackdrop(content,arena,motion with{Layers=visual.TerrainMask},background,depth,visual.Fills[0]);for(var at=0;at<depth.Length;at++)if(depth[at]==0)background.AsSpan(at*4,4).Clear();if(visual.Overlays.Single() is{} overlay)PcBattleRenderer.RenderImpact(content,overlay,background,depth);Clip(background);
            Check(Hash(background)==c.GetProperty("BackgroundOnlySha256").GetString(),"Same resolved background/live-plane plan");
            Check(Hash(PcResolvedSkillRenderer.Render(content,clip,f,80,37,arena))==hashes[f],"ALL actual80 full source frames with existing clip5459: "+f);frames++;
        }
        Check(visible.All(n=>n>0)&&differentRecipientFrames==60,"Both real bodies visible and actual80 differs from66 for its60 visible recipient frames");
        Check(FileHash(p.GetProperty("NativeCheckpoint").GetString()!)==p.GetProperty("NativeCheckpointSha256").GetString()&&FileHash(p.GetProperty("AfterCheckpoint").GetString()!)==p.GetProperty("AfterCheckpointSha256").GetString()&&Hash(File.ReadAllBytes(fixturePacket))==Hash(packetBytes)&&Hash(File.ReadAllBytes(sourceProof))==Hash(sourceBytes),"Alternate actual fixture/source remain read-only");
        return new{Passed=true,Checks=checks,ContentSha256=contentSha,SourceProofSha256=Hash(sourceBytes),ActualRecipient=80,NativeClip=5459,SourceFrames=frames,StrictNativeSourceFrames=frames,IsolatedBodyRgbaComparisons=bodies,SourcePoseOffsetComparisons=offsets,NonzeroPoseOffsets=nonzero,BodyVisibleFrames=visible,DifferentRecipientBodyFrames=differentRecipientFrames,
            Retained66NativeProofSha256=Hash(nativeBytes),Retained66SourceSha256=Hash(oldSourceBytes),Old66FramesRenderedAgain=0,SourceGuldoAttack=2,SameTypedMotionEffectsBackgroundAndClip=true,PerRecipientFilmAdded=false,NewClips=0,NewImages=0,NewAudio=0,PublicGameplayInputs=0,RuntimeOwnerConnected=false,OriginalCpuExecuted=false,CampaignComplete=false};
    }
}
