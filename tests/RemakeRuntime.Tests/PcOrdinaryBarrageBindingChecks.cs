using System.Security.Cryptography;
using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

// Independent-source/component-native equality. This does not create, edit or
// replay a battle, choose a random result or claim public gameplay acceptance.
internal static partial class PcOrdinaryBarrageBindingChecks
{
    internal static object Run(PcContent content,byte[] rom,string sourceGokuProof,string sourceGohanProof,string componentManifest)
    {
        using var goku=JsonDocument.Parse(File.ReadAllBytes(sourceGokuProof));using var gohan=JsonDocument.Parse(File.ReadAllBytes(sourceGohanProof));
        var proofs=new[]{(Document:goku,Path:sourceGokuProof,Hash:Sha(File.ReadAllBytes(sourceGokuProof))),(Document:gohan,Path:sourceGohanProof,Hash:Sha(File.ReadAllBytes(sourceGohanProof)))};
        return Verify(content,rom,proofs,componentManifest,[]);
    }
    // Explicit source list allows several reports for the same actor. Optional
    // pinned prior evidence conserves old controls without rerendering them.
    internal static object RunAdditional(PcContent content,byte[] rom,string sourceProofManifest,string componentManifest)
    {
        using var configuration=JsonDocument.Parse(File.ReadAllBytes(sourceProofManifest));var config=configuration.RootElement;
        var documents=new List<(JsonDocument Document,string Path,string Hash)>();
        try
        {
            foreach(var input in config.GetProperty("Sources").EnumerateArray())
            {
                var path=input.GetProperty("Path").GetString()!;var bytes=File.ReadAllBytes(path);var hash=Sha(bytes);
                if(hash!=input.GetProperty("Sha256").GetString())throw new InvalidDataException("Additional source proof differs from its explicit pin.");
                if(documents.Any(p=>p.Hash==hash))throw new InvalidDataException("Duplicate additional source proof pin.");
                documents.Add((JsonDocument.Parse(bytes),path,hash));
            }
            if(documents.Count==0)throw new InvalidDataException("No additional source proofs.");
            var retained=new HashSet<(int,int,int)>();object? baseline=null;
            if(config.TryGetProperty("PublishedBaseline",out var publishedPin))
            {
                if(config.TryGetProperty("Baseline",out _))throw new InvalidDataException("Choose exactly one explicit retained baseline kind.");
                var verified=VerifyPublishedBaseline(content,config.GetProperty("Content").GetString()!,componentManifest,publishedPin);
                retained=verified.Pairs;baseline=verified.Evidence;
            }
            else if(config.TryGetProperty("Baseline",out var pin))
            {
                var verified=VerifyBaseline(content,config.GetProperty("Content").GetString()!,componentManifest,pin);
                retained=verified.Pairs;baseline=verified.Evidence;
            }
            var result=Verify(content,rom,documents,componentManifest,retained);
            var report=JsonNode.Parse(JsonSerializer.Serialize(result))!.AsObject();
            report["SourceProofManifestSha256"]=Sha(File.ReadAllBytes(sourceProofManifest));
            report["RetainedBaseline"]=JsonSerializer.SerializeToNode(baseline);
            report["RetainedControlsRenderedAgain"]=false;return report;
        }
        finally{foreach(var p in documents)p.Document.Dispose();}
    }
    private static object Verify(PcContent content,byte[] rom,IReadOnlyList<(JsonDocument Document,string Path,string Hash)> proofs,string componentManifest,HashSet<(int,int,int)> retainedPairs,bool beam=false)
    {
        string Hash(byte[] b)=>Sha(b);
        var source=new OriginalEffectData(rom);using var manifest=JsonDocument.Parse(File.ReadAllBytes(componentManifest));var art=content.Data.BattleArtwork!;
        var checks=0;var frames=0;var bodyComparisons=0;var offsets=0;var rows=new List<object>();var seenPairs=new HashSet<(int,int,int)>(retainedPairs);
        void Check(bool yes,string why){checks++;if(!yes)throw new InvalidOperationException(why);}
        Check(proofs.All(p=>p.Document.RootElement.GetProperty("Passed").GetBoolean()&&p.Document.RootElement.GetProperty("ReferenceSha256").GetString()==Hash(rom)),"Exact independent source proofs/cartridge");
        var root=manifest.RootElement;Check(root.GetProperty("Passed").GetBoolean()&&root.GetProperty("CompleteActorSpritesBaked").GetInt32()==0&&root.GetProperty("CompleteArenaImagesBaked").GetInt32()==0,"Component export must not introduce actor or venue bakes");
        Check(root.GetProperty("ActualTracksAdded").GetInt32()==0&&root.GetProperty("ExistingOwnerTracksUnchanged").GetBoolean()&&root.GetProperty("OldAnimationPayloadPreserved").GetBoolean(),"Component-only qualification preserves all registered native owner tracks and payloads");
        foreach(var binding in root.GetProperty("Contexts").EnumerateArray())
        {
            var actor=binding.GetProperty("Actor").GetInt32();var target=binding.GetProperty("Target").GetInt32();var map=binding.GetProperty("Map").GetInt32();var action=binding.GetProperty("Action").GetInt32();
            var hits=binding.GetProperty("Hits").GetInt32();var rank=binding.GetProperty("Rank").GetInt32();var modifier=binding.GetProperty("Modifier").GetInt32();var index=binding.GetProperty("NativeClip").GetInt32();
            Check(beam?action==7&&actor==61&&target==38&&map==22:action==3&&(actor==0&&target==2&&map==0||actor==9&&target==6&&map==9),"Only the explicitly selected actual command controls are claimed");seenPairs.Add((actor,target,map));
            var proof=proofs.Single(p=>p.Hash==binding.GetProperty("SourceProofSha256").GetString());Check(proof.Document.RootElement.GetProperty("Actor").GetInt32()==actor&&proof.Hash==Hash(File.ReadAllBytes(proof.Path)),"Binding owns its exact SHA-selected independent source proof, including multiple reports for one actor");
            var row=proof.Document.RootElement.GetProperty("Cases").EnumerateArray().Single(r=>r.GetProperty("Action").GetInt32()==action&&r.GetProperty("Target").GetInt32()==target&&r.GetProperty("RawHits").GetInt32()==hits&&r.GetProperty("Rank").GetInt32()==rank&&r.GetProperty("Modifier").GetInt32()==modifier);
            var clip=art.Skills!.Clips[index];var arena=row.GetProperty("BackgroundIndex").GetInt32();var expectedFrames=row.GetProperty("FrameHashes").EnumerateArray().Select(v=>v.GetString()).ToArray();
            var motions=JsonSerializer.Deserialize<PcMotionFrame[]>(row.GetProperty("MotionFields").GetRawText())!;var sounds=JsonSerializer.Deserialize<PcMotionCue[]>(row.GetProperty("Sounds").GetRawText())!;
            Check(binding.GetProperty("FrameHashes").EnumerateArray().Select(v=>v.GetString()).SequenceEqual(expectedFrames)&&binding.GetProperty("SourceEqual").GetBoolean(),"Converter retained exact independent source frame hashes");
            var components=row.GetProperty("DrawComponents").EnumerateArray().ToArray();var projected=binding.GetProperty("Components").EnumerateArray().ToArray();
            Check(clip.Motion.Frames.SequenceEqual(motions)&&clip.Motion.Cues.SequenceEqual(sounds)&&clip.Motion.Frames.Length==expectedFrames.Length&&components.Length==expectedFrames.Length&&projected.Length==expectedFrames.Length,"Exact source motion/clock/cues/component spans");
            var visible=new int[2];var nonzeroOffsets=0;var liveTerrain=new HashSet<int>();byte[] columns=[255,255];bool[] guarded=[false,false];
            var firstSourceBackgroundFrame=row.GetProperty("PaletteEvents").EnumerateArray().Where(e=>e.GetProperty("BackgroundUpdated").GetBoolean()).Select(e=>e.GetProperty("AfterFrame").GetInt32()+1).DefaultIfEmpty(int.MaxValue).Min();
            foreach(var identity in new[]{actor,target})Check(art.Poses!.Families[identity]==source.ReadByte(0x1ECB09+identity*4)&&art.LargeActors[identity]==source.ReadByte(0x0D8200+identity),"Actual source pose family/target attributes, not a Goku-only identity alias");
            for(var f=0;f<expectedFrames.Length;f++)
            {
                var c=components[f].GetProperty("Components");var pframe=projected[f];var m=clip.Motion.Frames[f];var effects=clip.Effects[f];var visual=clip.Visuals.Frames[f];
                foreach(var (name,value) in new[]{("FrontEnd",pframe.GetProperty("FrontEnd").GetInt32()),("ActorEnd",pframe.GetProperty("ActorEnd").GetInt32()),("BackEnd",pframe.GetProperty("BackEnd").GetInt32()),("FinalEnd",pframe.GetProperty("FinalEnd").GetInt32())})Check(c.GetProperty(name).GetInt32()==value,"Source/producer exact nonbody/actor OAM boundaries");
                var componentBackdrop=c.GetProperty("Backdrop").GetInt32();byte Expand(int v)=>(byte)((v&31)<<3|(v&31)>>2);var backdrop=new PcBattleBackdrop(Expand(componentBackdrop),Expand(componentBackdrop>>5),Expand(componentBackdrop>>10));
                Check(visual.Fills.Length==1&&(visual.Fills[0]??art.Motion!.Backdrops[arena])==backdrop,"Effective native backdrop inherits actual venue until source CGRAM0 changes, below live terrain");
                Check(f<firstSourceBackgroundFrame?visual.Fills[0] is null:visual.Fills[0] is not null,"Source PaletteEvents own the exact boundary from inherited venue color to explicit effect backdrop");
                Check(c.GetProperty("PlayerPulse").GetInt32()==pframe.GetProperty("PulseLeft").GetInt32()&&c.GetProperty("EnemyPulse").GetInt32()==pframe.GetProperty("PulseRight").GetInt32(),"Source palette-pulse input is not replaced by a guessed palette");
                foreach(var side in new[]{0,1})
                {
                    var lane=side*2;var identity=side==0?actor:target;var body=c.GetProperty("ActorSpans").EnumerateArray().Single(v=>v.GetProperty("Lane").GetInt32()==lane);var projectedBody=pframe.GetProperty(side==0?"Left":"Right");
                    var hidden=body.GetProperty("Hidden").GetBoolean();var pose=body.GetProperty("Pose").GetInt32();var rawFlags=body.GetProperty("Flags").GetInt32();var flags=rawFlags^(body.GetProperty("MirrorState").GetInt32()==25?64:0);var family=body.GetProperty("DistanceIndex").GetInt32();
                    Check(projectedBody.GetProperty("Identity").GetInt32()==body.GetProperty("Identity").GetInt32()&&projectedBody.GetProperty("Pose").GetInt32()==pose&&projectedBody.GetProperty("Flags").GetInt32()==flags&&projectedBody.GetProperty("Family").GetInt32()==family&&projectedBody.GetProperty("Hidden").GetBoolean()==hidden,"Exact body family/pose/mirror/hidden source binding");
                    Check(hidden||family==source.ReadByte(0x1ECB09+identity*4),"Working source actor family belongs to this actual body");
                    var palette=c.GetProperty(side==0?"PlayerCgram":"EnemyCgram").GetString();Check(projectedBody.GetProperty("PaletteSha256").GetString()==palette,"Source per-body CGRAM palette is retained in component proof");
                    var upload=body.GetProperty("UploadedBytes");var fadeMask=body.GetProperty("Mask");
                    if(upload.ValueKind!=JsonValueKind.Null){var mask=fadeMask.ValueKind==JsonValueKind.Null?65535:fadeMask.GetInt32();Check((mask&255)==(mask>>8),"Only proved native column-mask fades admitted");columns[side]=(byte)mask;guarded[side]=fadeMask.ValueKind!=JsonValueKind.Null&&body.GetProperty("Fade").GetInt32()<128;}
                    var expectedColumns=hidden?0:columns[side];Check((side==0?visual.LeftColumns:visual.RightColumns)==expectedColumns&&(side==0?visual.LeftGuarded:visual.RightGuarded)==(!hidden&&guarded[side]),"Source column fade/guard binds actual body atlas");
                    var actualOffset=art.Poses!.Offset(identity,pose,(flags&64)!=0);var expectedOffset=Offset(source,identity,pose,(flags&64)!=0);Check(actualOffset==expectedOffset,"Independent source family-distance/poseoffset/mirror");offsets++;if(actualOffset!=(0,0))nonzeroOffsets++;
                    var bodyExpected=c.GetProperty("BodyOnly").EnumerateArray().Single(v=>v.GetProperty("Lane").GetInt32()==lane);var pixels=Body(content,m,visual,identity,side);
                    Check(Hash(pixels)==bodyExpected.GetProperty("Sha256").GetString(),"Native actor atlas/palette/offset/fade equals isolated source OAM body at "+actor+"->"+target+"/"+f+"/"+side);bodyComparisons++;
                    if(bodyExpected.GetProperty("OpaquePixels").GetInt32()>0){Check(expectedColumns!=0,"Visible fighter is native body projection, not effect pixels");visible[side]++;}
                }
                Effects(effects.Front,c.GetProperty("FrontEffects").GetProperty("Sha256").GetString()!,"front");Effects(effects.Back,c.GetProperty("BackEffects").GetProperty("Sha256").GetString()!,"back");
                var bg=new byte[256*128*4];var depth=new byte[256*128];PcBattleRenderer.RenderBackdrop(content,arena,m with{Layers=visual.TerrainMask},bg,depth,visual.Fills[0]);
                for(var at=0;at<depth.Length;at++)if(depth[at]==0)bg.AsSpan(at*4,4).Clear();if(visual.Overlays.Single() is{} overlay)PcBattleRenderer.RenderImpact(content,overlay,bg,depth);Clip(bg);
                Check(Hash(bg)==c.GetProperty("BackgroundOnlySha256").GetString(),"Independent source all-BG pixels equal live venue plus dynamic overlay");
                var dynamicHash=c.GetProperty("DynamicBackgroundOnlySha256");
                {var dynamic=visual.Overlays[0] is{} image?content.Pixels(image).ToArray():new byte[256*128*4];Clip(dynamic);Check(Hash(dynamic)==dynamicHash.GetString(),"Source layout-classified dynamic subset matches; full-BG/full-frame equality additionally qualifies live venue ownership");}
                var rendered=PcOrdinaryBarrageRenderer.Render(content,clip,f,actor,target,arena);Check(Hash(rendered)==expectedFrames[f],"Actual native component renderer full source arena equality: "+actor+"->"+target+"/"+hits+"/"+rank+"/"+modifier+"/"+f);frames++;liveTerrain.Add(visual.TerrainMask);
                void Effects(PcEffectSprite[] sprites,string expected,string name){var pixels=new byte[256*128*4];PcBattleRenderer.RenderEffects(content,sprites,pixels);Clip(pixels);Check(Hash(pixels)==expected,"ONLY source nonbody "+name+" effects, excluding actor OAM");}
            }
            Check(visible.All(n=>n>0),"Both isolated source body controls are actually visible");
            rows.Add(new{Actor=actor,Target=target,Map=map,Action=action,RawHits=hits,Rank=rank,Modifier=modifier,Clip=index,Frames=expectedFrames.Length,BodyVisibleFrames=visible,NonzeroPoseOffsetFrames=nonzeroOffsets,LiveTerrainMasks=liveTerrain.Order().ToArray()});
        }
        Check(beam?seenPairs.SetEquals(new[]{(61,38,22)}):seenPairs.Contains((0,2,0))&&seenPairs.Contains((9,6,9)),"Every required actual body/venue control qualifies on the same native binder");
        return new{Passed=true,Checks=checks,StrictNativeSourceFrames=frames,IsolatedBodyRgbaComparisons=bodyComparisons,SourcePoseOffsetComparisons=offsets,ResolvedComponentCases=rows,PublicGameplayCases=0,RuntimeOwnerConnected=false,PerVenueBodyBake=false,GameplayOrRngEdited=false,SourceCpuExecuted=false,CampaignComplete=false};
    }
    private static string Sha(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes));
    private static (HashSet<(int,int,int)> Pairs,object Evidence) VerifyBaseline(PcContent content,string currentContent,string componentManifest,JsonElement pin)
    {
        var checks=0;void Check(bool yes,string why){checks++;if(!yes)throw new InvalidDataException(why);}
        byte[] Pinned(string key,string hashKey){var bytes=File.ReadAllBytes(pin.GetProperty(key).GetString()!);Check(Sha(bytes)==pin.GetProperty(hashKey).GetString(),"Retained "+key+" differs from its immutable pin.");return bytes;}
        var priorPath=pin.GetProperty("Content").GetString()!;var priorBytes=Pinned("Content","ContentSha256");var priorHash=Sha(priorBytes);
        var oldComponentBytes=Pinned("ComponentProof","ComponentProofSha256");var oldNativeBytes=Pinned("NativeProof","NativeProofSha256");
        using var oldComponent=JsonDocument.Parse(oldComponentBytes);using var oldNative=JsonDocument.Parse(oldNativeBytes);using var added=JsonDocument.Parse(File.ReadAllBytes(componentManifest));
        var before=oldComponent.RootElement;var native=oldNative.RootElement;var after=added.RootElement;
        Check(before.GetProperty("Passed").GetBoolean()&&native.GetProperty("Passed").GetBoolean()&&after.GetProperty("Passed").GetBoolean()&&
            before.GetProperty("ContentSha256").GetString()==priorHash&&after.GetProperty("ParentSha256").GetString()==priorHash,"Additional pack must directly descend from the pinned native-qualified component pack.");
        var currentBytes=File.ReadAllBytes(currentContent);Check(Sha(currentBytes)==after.GetProperty("ContentSha256").GetString(),"Additional report must match actual supplied content archive.");
        using var priorZip=ZipFile.OpenRead(priorPath);using var currentZip=ZipFile.OpenRead(currentContent);
        static byte[] Entry(ZipArchive zip,string name){using var input=(zip.GetEntry(name)??throw new InvalidDataException("Missing retained asset "+name)).Open();using var output=new MemoryStream();input.CopyTo(output);return output.ToArray();}
        var oldJson=Entry(priorZip,"game.json");var newJson=Entry(currentZip,"game.json");Check(Sha(newJson)==content.Identity,"Loaded native content is the additional archive being verified.");
        var oldData=JsonSerializer.Deserialize<PcGameData>(oldJson)!;var oldBank=oldData.BattleArtwork!.Skills!.BinaryBank!;var currentBank=content.Data.BattleArtwork!.Skills!.BinaryBank!;
        var oldPayload=Entry(priorZip,oldBank.Entry);var newPayload=Entry(currentZip,currentBank.Entry);
        Check(Sha(oldPayload)==oldBank.Sha256&&Sha(newPayload)==currentBank.Sha256&&oldPayload.Length>=18&&newPayload.Length>=oldPayload.Length&&oldPayload.AsSpan(18).SequenceEqual(newPayload.AsSpan(18,oldPayload.Length-18)),"Retained animation payload prefix changed; do not reuse its old native proof.");
        Check(after.GetProperty("OldAnimationPayloadPreserved").GetBoolean()&&after.GetProperty("OldClips").GetInt32()==oldBank.ClipCount&&
            JsonSerializer.Serialize(oldBank.Audio)==JsonSerializer.Serialize(currentBank.Audio.Take(oldBank.Audio.Length)),"Retained animation and finite sound clocks stay at identical indices.");
        static string Domain(byte[] json){var n=JsonNode.Parse(json)!.AsObject();n.Remove("Images");n.Remove("ImageMasks");n.Remove("PreviousContentIdentities");var skills=n["BattleArtwork"]!["Skills"]!.AsObject();skills.Remove("BinaryBank");skills.Remove("Clips");return n.ToJsonString();}
        Check(Domain(oldJson)==Domain(newJson)&&after.GetProperty("ActualTracksAdded").GetInt32()==0&&after.GetProperty("ExistingOwnerTracksUnchanged").GetBoolean(),"Existing owner tracks/world/body metadata changed; baseline proof cannot be inherited.");
        Check(content.Data.PreviousContentIdentities.Contains(Sha(oldJson))&&oldData.PreviousContentIdentities.All(content.Data.PreviousContentIdentities.Contains),"Retained component save ancestry changed.");
        var masks=oldData.ImageMasks!;var oldImages=PcImageMaskCodec.Read(Entry(priorZip,masks.Entry),masks,oldData.Images);Check(content.Data.Images.Count>=oldImages.Count,"Retained image prefix truncated.");
        static bool Same(byte[]? a,byte[]? b)=>a is null?b is null:b is not null&&a.AsSpan().SequenceEqual(b);
        for(var i=0;i<oldImages.Count;i++)
        {
            var a=oldImages[i];var b=content.Data.Images[i];Check(a.Id==b.Id&&a.Entry==b.Entry&&a.Width==b.Width&&a.Height==b.Height&&a.OriginX==b.OriginX&&a.OriginY==b.OriginY&&a.Sha256==b.Sha256&&Same(a.Priority,b.Priority)&&Same(a.Columns,b.Columns),"Retained actor/effect/venue image or mask changed at index "+i+".");
        }
        var pairs=new HashSet<(int,int,int)>();var nativeCases=native.GetProperty("ResolvedComponentCases").EnumerateArray().ToArray();var oldContexts=before.GetProperty("Contexts").EnumerateArray().ToArray();
        Check(nativeCases.Length==oldContexts.Length&&nativeCases.Length>0,"Retained native proof does not cover its component contexts.");
        foreach(var c in nativeCases)
        {
            var actor=c.GetProperty("Actor").GetInt32();var target=c.GetProperty("Target").GetInt32();var map=c.GetProperty("Map").GetInt32();
            var matches=oldContexts.Where(x=>x.GetProperty("Actor").GetInt32()==actor&&x.GetProperty("Target").GetInt32()==target&&x.GetProperty("Map").GetInt32()==map&&
                x.GetProperty("Action").GetInt32()==c.GetProperty("Action").GetInt32()&&x.GetProperty("Hits").GetInt32()==c.GetProperty("RawHits").GetInt32()&&x.GetProperty("Rank").GetInt32()==c.GetProperty("Rank").GetInt32()&&x.GetProperty("Modifier").GetInt32()==c.GetProperty("Modifier").GetInt32()&&x.GetProperty("NativeClip").GetInt32()==c.GetProperty("Clip").GetInt32()).ToArray();
            Check(matches.Length==1&&matches[0].GetProperty("SourceEqual").GetBoolean()&&matches[0].GetProperty("FrameHashes").GetArrayLength()==c.GetProperty("Frames").GetInt32(),"Retained native receipt differs in pair/profile/clip/frame count.");pairs.Add((actor,target,map));
        }
        Check(pairs.Contains((0,2,0))&&pairs.Contains((9,6,9)),"Pinned historical native evidence must cover both actual pairs.");
        return(pairs,new{ValidationChecks=checks,Content=priorPath,ContentSha256=priorHash,ComponentProofSha256=Sha(oldComponentBytes),NativeProofSha256=Sha(oldNativeBytes),NativeCases=nativeCases.Length,OldNativeFrames=native.GetProperty("StrictNativeSourceFrames").GetInt32(),OldNativeFramesRenderedAgain=0,AnimationPrefixPreserved=true,OldBodyVenueImagesAndMasksPreserved=true,OldOwnerAndWorldMetadataPreserved=true});
    }
    private static void Clip(byte[] rgba)=>rgba.AsSpan(127*256*4,256*4).Clear();
    private static (int X,int Y) Offset(OriginalEffectData source,int id,int pose,bool mirror)
    {if(pose is <6 or >=18)return(0,0);var mask=source.ReadByte(0x059C0B+pose-6);var distance=source.ReadWord(0x059C17+(source.ReadByte(0x1ECB09+id*4)&31)*2);if((mask&4)!=0)return(0,-distance);if((mask&8)!=0)return(0,distance);var x=(mask&1)!=0?-distance:(mask&2)!=0?distance:0;return(mirror?-x:x,0);}
    // Test-only isolated-body adapter. Full-frame equality above separately
    // exercises the real native binder, so this cannot hide its renderer bugs.
    private static byte[] Body(PcContent content,PcMotionFrame motion,PcVisualFrame visual,int id,int side)
    {
        var result=new byte[256*128*4];var columns=side==0?visual.LeftColumns:visual.RightColumns;if(columns==0)return result;
        var x=side==0?motion.LeftX:motion.RightX;var y=side==0?motion.LeftY:motion.RightY;var pose=side==0?motion.LeftPose:motion.RightPose;var flags=side==0?motion.LeftFlags:motion.RightFlags;var mirror=(flags&64)!=0;var flip=(flags&128)!=0;
        var delta=content.Data.BattleArtwork!.Poses!.Offset(id,pose,mirror);x=(x+delta.X)&65535;y=(y+delta.Y)&65535;if(!(x>=56&&x<200&&y<192)){x=(x-motion.CameraX)&65535;y=(y-motion.CameraY)&65535;}if(x>=32768)x-=65536;if(y>=32768)y-=65536;
        var image=content.Image($"actors/{id}/{pose}");var pixels=content.Pixels(image.Id);var origin=mirror?image.OriginX-image.Width:-image.OriginX;
        for(var yy=0;yy<image.Height;yy++)for(var xx=0;xx<image.Width;xx++){var at=((flip?image.Height-1-yy:yy)*image.Width+(mirror?image.Width-1-xx:xx))*4;if(pixels[at+3]==0||image.Columns is{} groups&&(columns&(1<<groups[at/4]))==0)continue;var dx=x+origin+xx;var dy=y+(flip?image.OriginY-image.Height:-image.OriginY)+yy-40;if((uint)dx<256&&(uint)dy<128)pixels.AsSpan(at,4).CopyTo(result.AsSpan((dy*256+dx)*4,4));}Clip(result);return result;
    }
}
