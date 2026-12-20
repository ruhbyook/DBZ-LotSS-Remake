using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;
public static class PcSkillAnimationConverter
{
    public static void Upgrade(string rom,string previous,string destination,string? ownerFilter=null)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial"))throw new IOException("Choose a fresh skill content output.");
        using var parent=new PcContent(previous);var d=parent.Data;var art=d.BattleArtwork!;
        if(art.Motion?.Visuals is null)throw new InvalidDataException("A physical-visual parent is required.");
        // Skill clips are already keyed by caster. Their renderer selects style0;
        // legacy banks repeated that same entry for every physical palette style.
        // Preserve clip indices and all visible data while removing those repeats.
        foreach(var clip in art.Skills?.Clips??[])
            clip.Visuals.Frames=clip.Visuals.Frames.Select(f=>
            {
                if(f.Overlays.Any(id=>id!=f.Overlays[0])||f.Fills.Any(fill=>fill!=f.Fills[0]))throw new InvalidDataException("A skill requires multiple real color styles.");
                return f with {Overlays=[f.Overlays[0]],Fills=[f.Fills[0]]};
            }).ToArray();
        if(art.Skills is{} previousBank)previousBank.BinaryBank=null;
        d.ImageMasks=null;
        d.Format="lotss-pc-content-55";
        var bytes=File.ReadAllBytes(rom);var source=new OriginalEffectData(bytes);var graphics=new OriginalBattleGraphics(bytes);
        var added=new Dictionary<string,byte[]>();var textureKeys=d.Images.Where(i=>i.Id.StartsWith("battle/skills/",StringComparison.Ordinal)).ToDictionary(i=>i.Id["battle/skills/".Length..],i=>i.Id);var overlayCache=new Dictionary<string,string?>();
        var tracks=art.Skills?.Tracks.ToList()??[];var clips=art.Skills?.Clips.ToList()??[];var earlierContexts=tracks.Count;var earlierClips=clips.Count;
        var keys=clips.Select((c,i)=>(Key:Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(c))),Index:i)).ToDictionary(x=>x.Key,x=>x.Index);
        var retained=tracks.Select(t=>(t.Actor,t.Action,t.Enemy,t.Air,t.Flags,t.Result,t.Context)).ToHashSet();
        var owners=new HashSet<(int Actor,int Action)>();
        foreach(var actor in d.Actors.Where(a=>(art.LargeActors[a.Id]&128)==0))foreach(var slot in actor.Skills.Where(s=>s.Selector!=255))for(byte attack=0;attack<9;attack++)
        {var action=d.ResolveAction(actor.Id,slot.Slot,attack).ActionId;if(action is 2 or 5 or 6 or 8 or 9 or 10 or 12 or 14 or 17 or 25 or 29 or 32 or 38 or 43 or 44 or 48 or 51 or 52 or 63)owners.Add((actor.Id,action));}
        if(ownerFilter is not null)
        {
            var selected=ownerFilter.Split(',').Select(s=>s.Split(':')).Select(p=>(int.Parse(p[0]),int.Parse(p[1]))).ToHashSet();
            owners.RemoveWhere(p=>!selected.Contains(p));
        }
        var frames=0;var rasters=0;var oldCount=d.Images.Count;var unresolved=new List<object>();
        string Texture(byte[] pixels,int size,byte[]? depth=null)
        {
            using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);hash.AppendData(pixels);if(depth is not null)hash.AppendData(depth);var key=Convert.ToHexString(hash.GetHashAndReset());
            if(textureKeys.TryGetValue(key,out var id))return id;id="battle/skills/"+key;var entry="images/"+id+".rgba";
            textureKeys.Add(key,id);added.Add(entry,pixels);d.Images.Add(new(id,entry,size,depth is null?size:128,0,0,Convert.ToHexString(SHA256.HashData(pixels)),depth));return id;
        }
        // Resolve the actual skill lists for every ordinary form; preserve existing saved clip indices.
        foreach(var pair in owners.OrderBy(p=>p.Actor).ThenBy(p=>p.Action))
        foreach(var context in new[]{1,3,5,7})
        foreach(var flags in art.MapFlags.Distinct().Order())foreach(var air in new[]{false,true})foreach(var enemy in new[]{false,true})for(var result=0;result<5;result++)
        {
            if(retained.Contains((pair.Actor,pair.Action,enemy,air,(int)flags,result,context)))continue;
            var reference=new PcSkillLayerReference();var effects=new List<PcEffectFrame>();var visuals=new List<PcVisualFrame>();byte[] columns=[255,255];bool[] guarded=[false,false];bool[] uploaded=[false,false];int?[] masks=[null,null];
            var recipient=(context&2)!=0?0:21;var favorite=(context&4)!=0?6:0;
            var pid=enemy?recipient:pair.Actor;var eid=enemy?pair.Actor:recipient;
            PcMotionClip motion;
            try{motion=PcPhysicalMotionReference.Build(source,pair.Action+31,air,enemy,result,flags,graphics:graphics,skill:true,playerIdentity:pid,enemyIdentity:eid,playerFavorite:enemy?0:favorite,enemyFavorite:enemy?favorite:0,
                observeEffects:(frame,m,v,front,body,back)=>
                {
                    if(m.ReadByte(0x153B)!=0||m.ReadByte(0x153C)!=0||m.ReadByte(0x1480)<128||m.ReadByte(0x14A0)<128)throw new NotSupportedException("This skill context requires another actor/palette owner.");
                    var leftHidden=m.ReadByte(0x1420)==128;var rightHidden=m.ReadByte(0x1460)==128;
                    if((m.ReadByte(0x1420)!=pid&&!(leftHidden&&!enemy&&m.ReadByte(0x14D7)==128))||
                        (m.ReadByte(0x1460)!=eid&&!(rightHidden&&enemy&&m.ReadByte(0x14D7)==128)))throw new NotSupportedException("Unqualified skill display identity change.");
                    for(var side=0;side<2;side++)if(uploaded[side])
                    {var mask=masks[side]??65535;if((mask&255)!=(mask>>8))throw new NotSupportedException("A skill fade requires indexed fighter colors.");columns[side]=(byte)mask;guarded[side]=masks[side].HasValue&&m.ReadByte(0x1429+side*64)<128;}
                    PcEffectSprite[] Range(int start,int end)
                    {
                        var list=new List<PcEffectSprite>();
                        for(var at=start;at<end;at+=4)
                        {
                            var high=m.ReadByte(0x600+(at>>4))>>((at&12)>>1);var x=m.ReadByte(0x400+at)|((high&1)<<8);if(x>=256)x-=512;
                            var f=m.ReadByte(0x403+at);var size=(high&2)!=0?16:8;var pixels=PcBattleEffectReference.Texture(v,m.ReadByte(0x402+at),f,size);
                            if(!Enumerable.Range(0,size*size).Any(i=>pixels[i*4+3]!=0))continue;
                            if(((f>>1)&7)==(enemy?1:2))throw new NotSupportedException("A skill effect uses the unsnapshotted recipient palette.");
                            list.Add(new(Texture(pixels,size),x,m.ReadByte(0x401+at),(f&64)!=0,(f&128)!=0){Depth=(byte)(3+((f>>4)&3)*3)});
                        }
                        return list.ToArray();
                    }
                    var effect=m.ReadByte(0xB7);var sideMode=m.ReadByte(0x1506);var enabled=effect!=0x12;
                    if((sideMode&3)==1&&effect<0x70)enabled&=effect==0x1F?m.ReadByte(0x14C1) is 0x13 or 0x17:effect<0x15||effect is 0x1A or 0x1B;
                    effects.Add(new(Range(0,front),Range(body,back)){Shadows=new(enabled,!leftHidden&&m.ReadByte(0x1429)==0,!rightHidden&&m.ReadByte(0x1469)==0)});
                    var signature=reference.Key(m,v);if(!overlayCache.TryGetValue(signature,out var image))
                    {
                        var (pixels,depth)=reference.Overlay(m,v);var expected=reference.Reference(m,v);
                        if(!pixels.SequenceEqual(expected))throw new InvalidDataException("Skill background differs from unchanged source raster.");rasters++;
                        image=depth.Any(p=>p!=0)?Texture(pixels,256,depth):null;overlayCache.Add(signature,image);
                    }
                    var terrain=reference.Flashed?0:reference.TerrainMask(m);PcBattleBackdrop? fill=null;
                    if(terrain==0){var rgb=v.Cgram.Span[0]|v.Cgram.Span[1]<<8;byte E(int n)=>(byte)((n&31)<<3|(n&31)>>2);fill=new(E(rgb),E(rgb>>5),E(rgb>>10));}
                    visuals.Add(new([image],[fill],leftHidden?(byte)0:columns[0],rightHidden?(byte)0:columns[1],!leftHidden&&guarded[0],!rightHidden&&guarded[1],terrain));frames++;
                },observeDisplay:(frame,lane,tick)=>{if(lane is 0 or 2){uploaded[lane/2]=tick.Display.UploadedBytes.HasValue;masks[lane/2]=tick.Fade.Mask;}},observeWrites:reference.Writes,observePalette:reference.Palette);}
            catch(NotSupportedException ex){unresolved.Add(new{pair.Actor,pair.Action,context,enemy,air,flags,result,Reason=ex.Message});continue;}
            catch(ArgumentOutOfRangeException ex)when(ex.ParamName=="pose"){unresolved.Add(new{pair.Actor,pair.Action,context,enemy,air,flags,result,Reason="Unqualified original identity/pose entry: "+ex.Message});continue;}
            var clip=new PcSkillClip{Motion=motion,Effects=effects.ToArray(),Visuals=new(){Frames=visuals.ToArray()}};var key=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(clip)));
            if(!keys.TryGetValue(key,out var index)){index=clips.Count;clips.Add(clip);keys.Add(key,index);}tracks.Add(new(pair.Actor,pair.Action,enemy,air,flags,result,index){Context=context});
            if(flags==art.MapFlags.Distinct().Max()&&air&&enemy&&result==4)Console.WriteLine($"Qualified owner {pair.Actor}/{pair.Action}, context {context}: {tracks.Count} tracks/{clips.Count} clips.");
        }
        if(tracks.Count==0)throw new InvalidDataException("No skill contexts qualified.");art.Skills=new(){Tracks=tracks.ToArray(),Clips=clips.ToArray()};
        d.PreviousContentIdentities=d.PreviousContentIdentities.Append(parent.Identity).Distinct().ToArray();Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        var native=PcSkillBankCodec.Write(art.Skills.Clips,d.Images);
        art.Skills.BinaryBank=new(PcSkillBankCodec.Entry,Convert.ToHexString(SHA256.HashData(native)),art.Skills.Clips.Length,art.Skills.Clips.Select(c=>new PcSkillAudioClock(c.Motion.Frames.Length,c.Motion.Cues)).ToArray());
        var maskBytes=PcImageMaskCodec.Write(d.Images);
        d.ImageMasks=new(PcImageMaskCodec.Entry,Convert.ToHexString(SHA256.HashData(maskBytes)),d.Images.Count);
        using(var zip=ZipFile.Open(destination+".partial",ZipArchiveMode.Create))
        {
            foreach(var image in d.Images){using var output=zip.CreateEntry(image.Entry,CompressionLevel.Fastest).Open();output.Write(added.TryGetValue(image.Entry,out var pixels)?pixels:parent.Pixels(image.Id));}
            using(var entry=zip.CreateEntry(PcSkillBankCodec.Entry,CompressionLevel.Fastest).Open())entry.Write(native);
            using(var entry=zip.CreateEntry(PcImageMaskCodec.Entry,CompressionLevel.Fastest).Open())entry.Write(maskBytes);
            var storedClips=art.Skills.Clips;var storedImages=d.Images;
            art.Skills.Clips=[];d.Images=d.Images.Select(i=>i with {Priority=null,Columns=null}).ToList();
            try{using var doc=zip.CreateEntry("game.json",CompressionLevel.Fastest).Open();doc.Write(JsonSerializer.SerializeToUtf8Bytes(d));}
            finally{art.Skills.Clips=storedClips;d.Images=storedImages;}
        }
        File.Move(destination+".partial",destination);File.WriteAllText(destination+".skills.json",JsonSerializer.Serialize(new{Passed=true,EarlierContexts=earlierContexts,EarlierClips=earlierClips,Owners=owners.OrderBy(p=>p.Actor).ThenBy(p=>p.Action).Select(p=>new{p.Actor,p.Action}),Contexts=tracks.Count,Clips=clips.Count,SourceFrames=frames,ExactOriginalDynamicRasters=rasters,EarlierImages=oldCount,AddedImages=added.Count,Images=d.Images.Count,Unresolved=unresolved,CpuExecuted=false,FullSkillsComplete=false},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine($"Converted {tracks.Count} skill contexts/{clips.Count} clips/{frames} source frames; {rasters} exact original dynamic rasters; {unresolved.Count} explicit unresolved contexts. No CPU/window/audio device.");
    }
}
