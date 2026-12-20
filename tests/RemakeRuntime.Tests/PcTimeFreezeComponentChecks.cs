using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

internal static partial class PcOrdinaryBarrageBindingChecks
{
    // Reuse only the existing independent Body/Offset test adapters. The old
    // Barrage qualification branches and their admission remain unchanged.
    internal static object RunTimeFreezeComponents(PcContent content,byte[] rom,string fixturePacket,string sourceProof,string componentManifest,string parentContent,string barrageSourceProof)
    {
        var checks=0;var frames=0;var bodies=0;var offsets=0;var nonzeroOffsets=0;var visible=new int[2];
        void Check(bool yes,string why){checks++;if(!yes)throw new InvalidDataException(why);}
        string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes));
        string FileHash(string path){using var stream=File.OpenRead(path);return Convert.ToHexString(SHA256.HashData(stream));}
        var packetBytes=File.ReadAllBytes(fixturePacket);var sourceBytes=File.ReadAllBytes(sourceProof);using var packet=JsonDocument.Parse(packetBytes);using var source=JsonDocument.Parse(sourceBytes);using var report=JsonDocument.Parse(File.ReadAllBytes(componentManifest));
        var p=packet.RootElement;var s=source.RootElement;var exported=report.RootElement;
        Check(Hash(rom)=="F5226E5174E8EEE85FF4700A99BE8E35759F41419C97295C73DD33B3CD16010C"&&Hash(packetBytes)=="83D90FDB3B7A8C717C4AB1A2126545DC598F1789CF00F4B6830BAB2E4C95086F"&&
            Hash(sourceBytes)=="F51C7477F18F6417DF02611701D68E865E5BE13F980DAD5B05023BB2323FA47A","Exact readonly actual fixture/source/cartridge pins");
        Check(s.GetProperty("Passed").GetBoolean()&&s.GetProperty("SourceCases").GetInt32()==5&&s.GetProperty("DeterministicRepeats").GetInt32()>=2&&s.GetProperty("ActualObservedProfileIncluded").GetBoolean()&&
            s.GetProperty("NativeContextSha256").GetString()==Hash(packetBytes)&&!s.GetProperty("OriginalCpuExecuted").GetBoolean()&&s.GetProperty("NativeLibraryCalls").GetInt32()==0&&s.GetProperty("RawFlow14C7").GetInt32()==0&&s.GetProperty("StatusApplicationAfterMovie").GetBoolean(),"Independent five-profile pre-status source owner qualification");
        Check(exported.GetProperty("Passed").GetBoolean()&&exported.GetProperty("ParentSha256").GetString()==FileHash(parentContent)&&exported.GetProperty("ActualTracksAdded").GetInt32()==0&&
            exported.GetProperty("ExistingOwnerTracksUnchanged").GetBoolean()&&exported.GetProperty("OldAnimationPayloadPreserved").GetBoolean()&&exported.GetProperty("CompleteActorSpritesBaked").GetInt32()==0&&exported.GetProperty("CompleteArenaImagesBaked").GetInt32()==0,"Unused typed components preserve previous owners; no actor/venue films");
        const string suffix=".time-freeze-components.json";Check(componentManifest.EndsWith(suffix,StringComparison.Ordinal),"Original Time Freeze converter sidecar");var contentPath=componentManifest[..^suffix.Length];
        Check(exported.GetProperty("ContentSha256").GetString()==FileHash(contentPath),"Actual component archive matches converter report");
        using var parent=new PcContent(parentContent);using var oldZip=ZipFile.OpenRead(parentContent);using var zip=ZipFile.OpenRead(contentPath);
        byte[] Entry(ZipArchive z,string name){using var stream=z.GetEntry(name)!.Open();using var bytes=new MemoryStream();stream.CopyTo(bytes);return bytes.ToArray();}
        var oldJson=Entry(oldZip,"game.json");var json=Entry(zip,"game.json");Check(Hash(json)==content.Identity,"Loaded unused component archive");
        JsonObject Domain(byte[] bytes)
        {var node=JsonNode.Parse(bytes)?.AsObject()??throw new InvalidDataException("Missing game object");if(node["BattleArtwork"] is not JsonObject a||a["Skills"] is not JsonObject b)throw new InvalidDataException("Missing game artwork/skills "+Hash(bytes));node.Remove("Images");node.Remove("ImageMasks");node.Remove("PreviousContentIdentities");b.Remove("BinaryBank");b.Remove("Clips");return node;}
        Check(JsonNode.DeepEquals(Domain(oldJson),Domain(json))&&parent.Data.BattleArtwork!.Skills!.Tracks.SequenceEqual(content.Data.BattleArtwork!.Skills!.Tracks),"All existing world/body metadata and selectors remain exact");
        var oldData=JsonSerializer.Deserialize<PcGameData>(oldJson)!;var binary=oldData.BattleArtwork!.Skills!.BinaryBank!;var current=content.Data.BattleArtwork!.Skills!.BinaryBank!;var oldPayload=Entry(oldZip,binary.Entry);var payload=Entry(zip,current.Entry);
        Check(Hash(oldPayload)==binary.Sha256&&Hash(payload)==current.Sha256&&oldPayload.Length>=18&&payload.Length>=oldPayload.Length&&oldPayload.AsSpan(18).SequenceEqual(payload.AsSpan(18,oldPayload.Length-18)),"Qualified animation payload prefix remains byte-identical");
        Check(content.Data.PreviousContentIdentities.Contains(parent.Identity)&&parent.Data.PreviousContentIdentities.All(content.Data.PreviousContentIdentities.Contains),"Saved content ancestry retained");
        var masks=oldData.ImageMasks!;var priorImages=PcImageMaskCodec.Read(Entry(oldZip,masks.Entry),masks,oldData.Images);Check(content.Data.Images.Count>=priorImages.Count,"Old image prefix retained");
        bool Same(byte[]? a,byte[]? b)=>a is null?b is null:b is not null&&a.AsSpan().SequenceEqual(b);
        for(var i=0;i<priorImages.Count;i++){var a=priorImages[i];var b=content.Data.Images[i];Check(a.Id==b.Id&&a.Entry==b.Entry&&a.Width==b.Width&&a.Height==b.Height&&a.OriginX==b.OriginX&&a.OriginY==b.OriginY&&a.Sha256==b.Sha256&&Same(a.Priority,b.Priority)&&Same(a.Columns,b.Columns),"Prior image/palette/column metadata prefix "+i);}
        var rows=s.GetProperty("Cases").EnumerateArray().ToArray();var actual=rows.Single(r=>r.GetProperty("Hits").GetInt32()==4&&r.GetProperty("Rank").GetInt32()==4&&r.GetProperty("Modifier").GetInt32()==0&&r.GetProperty("Latch").GetInt32()==22&&r.GetProperty("Damage24").GetInt32()==437333);
        var contexts=exported.GetProperty("Contexts").EnumerateArray().ToArray();Check(contexts.Length==5,"All five explicit independent input profiles exported");
        foreach(var row in rows)
        {
            foreach(var field in new[]{"Frames","FrameHashes","MotionFields","DrawComponents","DrawGeometryPaletteHashes","Sounds","PlaneChanges","PaletteEvents","VramTransfers"})Check(JsonNode.DeepEquals(JsonNode.Parse(row.GetProperty(field).GetRawText()),JsonNode.Parse(actual.GetProperty(field).GetRawText())),"Source status duration/miss/rank/damage projections have identical "+field);
            var binding=contexts.Single(c=>new[]{"Hits","Rank","Modifier","Latch","Damage24"}.All(key=>c.GetProperty(key).GetInt32()==row.GetProperty(key).GetInt32()));
            Check(binding.GetProperty("Actor").GetInt32()==37&&binding.GetProperty("Target").GetInt32()==66&&binding.GetProperty("Action").GetInt32()==34&&binding.GetProperty("Enemy").GetBoolean()&&binding.GetProperty("Map").GetInt32()==16&&binding.GetProperty("Flags").GetInt32()==1&&!binding.GetProperty("Air").GetBoolean()&&
                binding.GetProperty("SourceEqual").GetBoolean()&&binding.GetProperty("Frames").GetInt32()==173&&binding.GetProperty("CompleteActorSpritesBaked").GetInt32()==0&&binding.GetProperty("CompleteArenaImagesBaked").GetInt32()==0&&
                binding.GetProperty("FrameHashes").EnumerateArray().Select(x=>x.GetString()).SequenceEqual(row.GetProperty("FrameHashes").EnumerateArray().Select(x=>x.GetString())),"Each typed component binds its exact source profile/hash clock");
        }
        Check(contexts.Select(c=>c.GetProperty("NativeClip").GetInt32()).Distinct().Count()==1,"Five proved equivalent profiles share a single retained clip");var bindingActual=contexts.Single(c=>c.GetProperty("Hits").GetInt32()==4&&c.GetProperty("Rank").GetInt32()==4);var index=bindingActual.GetProperty("NativeClip").GetInt32();
        var art=content.Data.BattleArtwork!;var clip=art.Skills!.Clips[index];var motions=actual.GetProperty("MotionFields").Deserialize<PcMotionFrame[]>()!;var cues=actual.GetProperty("Sounds").Deserialize<PcMotionCue[]>()!;
        Check(clip.Motion.Frames.Length==173&&clip.Motion.Frames.SequenceEqual(motions)&&clip.Motion.Cues.SequenceEqual(cues)&&cues.SequenceEqual(new[]{new PcMotionCue(8,24)}),"Exact173-frame source movie and sole frame8 command24");
        var originalSource=new OriginalEffectData(rom);var draw=actual.GetProperty("DrawComponents").EnumerateArray().ToArray();var projected=bindingActual.GetProperty("Components").EnumerateArray().ToArray();var hashes=actual.GetProperty("FrameHashes").EnumerateArray().Select(x=>x.GetString()).ToArray();
        var arena=actual.GetProperty("BackgroundIndex").GetInt32();var columns=new byte[]{255,255};var guarded=new[]{false,false};var firstColor=actual.GetProperty("PaletteEvents").EnumerateArray().Where(e=>e.GetProperty("BackgroundUpdated").GetBoolean()).Select(e=>e.GetProperty("AfterFrame").GetInt32()+1).DefaultIfEmpty(int.MaxValue).Min();
        for(var f=0;f<173;f++)
        {
            var c=draw[f].GetProperty("Components");var projectedFrame=projected[f];var motion=clip.Motion.Frames[f];var visual=clip.Visuals.Frames[f];var effects=clip.Effects[f];
            Check(!c.GetProperty("AuxiliaryLanePresent").GetBoolean()&&c.GetProperty("PlayerPulse").GetInt32()==0&&c.GetProperty("EnemyPulse").GetInt32()==0,"No unrepresented auxiliary fighter or body palette pulse");
            foreach(var field in new[]{"FrontEnd","ActorEnd","BackEnd","FinalEnd"})Check(c.GetProperty(field).GetInt32()==projectedFrame.GetProperty(field).GetInt32(),"Independent exact OAM boundaries "+field);
            var color=c.GetProperty("Backdrop").GetInt32();byte Expand(int value)=>(byte)(((value&31)<<3)|((value&31)>>2));var backdrop=new PcBattleBackdrop(Expand(color),Expand(color>>5),Expand(color>>10));
            Check((visual.Fills[0]??art.Motion!.Backdrops[arena])==backdrop&&(f<firstColor?visual.Fills[0] is null:visual.Fills[0] is not null),"Inherited source venue/CGRAM0 and exact explicit-color boundary");
            foreach(var side in new[]{0,1})
            {
                var lane=side*2;var identity=side==0?66:37;var body=c.GetProperty("ActorSpans").EnumerateArray().Single(b=>b.GetProperty("Lane").GetInt32()==lane);var pbody=projectedFrame.GetProperty(side==0?"Left":"Right");
                var pose=body.GetProperty("Pose").GetInt32();var flags=body.GetProperty("Flags").GetInt32()^(body.GetProperty("MirrorState").GetInt32()==25?64:0);var hidden=body.GetProperty("Hidden").GetBoolean();var family=body.GetProperty("DistanceIndex").GetInt32();
                Check(pbody.GetProperty("Identity").GetInt32()==identity&&pbody.GetProperty("Pose").GetInt32()==pose&&pbody.GetProperty("Flags").GetInt32()==flags&&pbody.GetProperty("Family").GetInt32()==family&&pbody.GetProperty("Hidden").GetBoolean()==hidden&&
                    art.Poses!.Families[identity]==originalSource.ReadByte(0x1ECB09+identity*4)&&family==art.Poses.Families[identity],"Actual selected recipient66/caster37 family/pose/mirror binding");
                Check(pbody.GetProperty("PaletteSha256").GetString()==c.GetProperty(side==0?"PlayerCgram":"EnemyCgram").GetString(),"Constant exact source body palette");
                if(body.GetProperty("UploadedBytes").ValueKind!=JsonValueKind.Null){var mask=body.GetProperty("Mask");var word=mask.ValueKind==JsonValueKind.Null?65535:mask.GetInt32();Check((word&255)==(word>>8),"Source upload mask uses qualified repeated columns");columns[side]=(byte)word;guarded[side]=mask.ValueKind!=JsonValueKind.Null&&body.GetProperty("Fade").GetInt32()<128;}
                Check((side==0?visual.LeftColumns:visual.RightColumns)==(hidden?0:columns[side])&&(side==0?visual.LeftGuarded:visual.RightGuarded)==(!hidden&&guarded[side]),"Exact native body upload/fade mask");
                var offset=art.Poses.Offset(identity,pose,(flags&64)!=0);Check(offset==Offset(originalSource,identity,pose,(flags&64)!=0),"Independent source actual-family body offset");offsets++;if(offset!=(0,0))nonzeroOffsets++;
                var isolated=Body(content,motion,visual,identity,side);var expected=c.GetProperty("BodyOnly").EnumerateArray().Single(b=>b.GetProperty("Lane").GetInt32()==lane);Check(Hash(isolated)==expected.GetProperty("Sha256").GetString(),"Actual body atlas, INCLUDING Guldo37pose28/F8, equals independent source OAM at "+f+"/"+side);bodies++;if(expected.GetProperty("OpaquePixels").GetInt32()>0)visible[side]++;
            }
            void Effects(PcEffectSprite[] sprites,string key){var rgba=new byte[256*128*4];PcBattleRenderer.RenderEffects(content,sprites,rgba);Clip(rgba);Check(Hash(rgba)==c.GetProperty(key).GetProperty("Sha256").GetString(),"Independent nonbody "+key);}
            Effects(effects.Front,"FrontEffects");Effects(effects.Back,"BackEffects");
            var background=new byte[256*128*4];var depth=new byte[256*128];PcBattleRenderer.RenderBackdrop(content,arena,motion with{Layers=visual.TerrainMask},background,depth,visual.Fills[0]);for(var i=0;i<depth.Length;i++)if(depth[i]==0)background.AsSpan(i*4,4).Clear();if(visual.Overlays.Single() is{} overlay)PcBattleRenderer.RenderImpact(content,overlay,background,depth);Clip(background);
            Check(Hash(background)==c.GetProperty("BackgroundOnlySha256").GetString(),"Independent complete BG equals live venue and resolved overlay");
            var rendered=PcResolvedSkillRenderer.Render(content,clip,f,66,37,arena);Check(Hash(rendered)==hashes[f],"Exact full source Time Freeze arena "+f);frames++;
        }
        Check(visible.All(n=>n>0),"Both actual bodies are visible native projections");
        using var oldProof=JsonDocument.Parse(File.ReadAllBytes(barrageSourceProof));Check(Hash(File.ReadAllBytes(barrageSourceProof))=="65012C9534F8C2B893C43909308B2B622622DA6B12FF59BD68A17863FEF660F3"&&oldProof.RootElement.GetProperty("Passed").GetBoolean(),"Pinned already-qualified old Barrage compatibility control");
        var oldRow=oldProof.RootElement.GetProperty("Cases")[0];var oldClip=art.Skills.Clips[5437];var oldDraw=oldRow.GetProperty("DrawComponents").EnumerateArray().ToArray();
        bool Visible(JsonElement draw,int lane)=>draw.GetProperty("Components").GetProperty("BodyOnly").EnumerateArray().Any(b=>b.GetProperty("Lane").GetInt32()==lane&&b.GetProperty("OpaquePixels").GetInt32()>0);
        var controls=new[]{0,2}.Select(lane=>Array.FindIndex(oldDraw,d=>Visible(d,lane))).ToArray();Check(controls.All(f=>f>=0),"Old control contains a visible source frame for each primary body");controls=controls.Distinct().ToArray();
        foreach(var control in controls)
        {
            var wrapper=PcOrdinaryBarrageRenderer.Render(content,oldClip,control,9,6,0);var generic=PcResolvedSkillRenderer.Render(content,oldClip,control,9,6,0);
            Check(wrapper.SequenceEqual(generic)&&Hash(wrapper)==oldRow.GetProperty("FrameHashes")[control].GetString(),"Old Barrage forwarding wrapper preserves each source-qualified primary-body composition");
        }
        Check(FileHash(p.GetProperty("NativeCheckpoint").GetString()!)==p.GetProperty("NativeCheckpointSha256").GetString()&&FileHash(p.GetProperty("AfterCheckpoint").GetString()!)==p.GetProperty("AfterCheckpointSha256").GetString()&&Hash(File.ReadAllBytes(fixturePacket))==Hash(packetBytes)&&Hash(File.ReadAllBytes(sourceProof))==Hash(sourceBytes),"Actual input/results/source remain read-only");
        return new{Passed=true,Checks=checks,StrictNativeSourceFrames=frames,IsolatedBodyRgbaComparisons=bodies,SourcePoseOffsetComparisons=offsets,NonzeroPoseOffsets=nonzeroOffsets,BodyVisibleFrames=visible,SourceProfilesCompared=5,SourceProfilesRendered=1,NativeClip=index,Frames=173,Actor=37,Target=66,Enemy=true,Map=16,Flags=1,Flow14C7=0,
            ActualProfile=new{Hits=4,RawRank=4,Modifier=0,Latch=22,Damage24=437333},OldBarrageControlFramesRendered=controls.Length,OldBarrageControlFrames=controls,OldBarrageFullMovieRepeated=false,PublicGameplayInputs=0,RuntimeOwnerConnected=false,BodyOrVenueBaked=false,OriginalCpuExecuted=false,CampaignComplete=false};
    }
}
