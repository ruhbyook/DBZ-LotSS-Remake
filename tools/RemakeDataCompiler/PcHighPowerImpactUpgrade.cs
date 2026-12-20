using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;

// Offline repair of the physical fallback's shared BG2 uploads. Runtime keeps
// resolved PC textures; no original program or video service is packaged.
public static class PcHighPowerImpactUpgrade
{
    public static void Run(string rom, string previous, string destination)
    {
        if (File.Exists(destination) || File.Exists(destination + ".partial"))
            throw new IOException("Choose a fresh high-power impact package.");
        using var parent = new PcContent(previous, validateImagePixels:false, deferAnimations:true);
        using var original = ZipFile.OpenRead(previous);
        var bank = parent.Data.BattleArtwork!.Motion!;
        var visuals = bank.Visuals!;
        var source = new OriginalEffectData(File.ReadAllBytes(rom));
        var graphics = new OriginalBattleGraphics(File.ReadAllBytes(rom));
        var palette = new PcBattlePaletteSampler(source);
        var images = parent.Data.Images.ToList();
        var added = new Dictionary<string, byte[]>();
        var known = images.Select(i=>i.Id).ToHashSet();
        var views = new Dictionary<string,string?>();
        var clips = visuals.Clips.ToList();
        var clipKeys = clips.Select((c,i)=>(Key:Hash(JsonSerializer.SerializeToUtf8Bytes(c)),Index:i))
            .GroupBy(x=>x.Key).ToDictionary(g=>g.Key,g=>g.First().Index);
        var tracks = bank.Tracks.Where(t=>t.Strong).ToArray();
        var framesChecked=0; var overlaysCompared=0; var changedTracks=0;
        var watch=System.Diagnostics.Stopwatch.StartNew();
        string? Image(PcBattleVisualReference reference,EffectVmMemory m,OriginalVideoMemory v,byte[] colors)
        {
            var key=reference.Key(m,v,colors);
            if(views.TryGetValue(key,out var cached))return cached;
            var (pixels,depth)=reference.Overlay(m,v,colors);
            if(!pixels.SequenceEqual(reference.ReferenceOverlay(m,v,colors)))
                throw new InvalidDataException("Repaired BG2 differs from original Mode0 composition.");
            overlaysCompared++;
            string? id=null;
            if(depth.Any(p=>p!=0))
            {
                using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                hash.AppendData(pixels);hash.AppendData(depth);
                id="battle/impacts/"+Convert.ToHexString(hash.GetHashAndReset());
                if(known.Add(id))
                {
                    var entry="images/"+id+".rgba";
                    images.Add(new(id,entry,256,128,0,0,Hash(pixels),depth));
                    added.Add(entry,pixels);
                }
            }
            views.Add(key,id);return id;
        }
        for(var n=0;n<tracks.Length;n++)
        {
            var t=tracks[n]; var old=visuals.Clips[t.Visuals!.Value];
            var frames=new List<PcVisualFrame>(); var reference=new PcBattleVisualReference();
            palette.Reset();
            var motion=PcPhysicalMotionReference.Build(source,t.Effect,t.Air,t.Enemy,t.Result,t.Flags,true,graphics,
                observeEffects:(frame,m,v,front,actorEnd,back)=>
                {
                    var prior=old.Frames[frame]; var ids=new string?[visuals.StyleCount];
                    var fills=new PcBattleBackdrop?[visuals.StyleCount];
                    var colors=palette.Current??Enumerable.Range(0,visuals.StyleCount).Select(_=>v.Cgram.Slice(64,64).ToArray()).ToArray();
                    if((m.ReadByte(0xB0)&2)!=0)
                        for(var i=0;i<ids.Length;i++)ids[i]=Image(reference,m,v,colors[i]);
                    if((m.ReadByte(0xB0)&12)==0)
                        for(var i=0;i<fills.Length;i++)
                        {
                            var rgb=(m.ReadByte(0xB0)&2)!=0?colors[i][0]|colors[i][1]<<8:v.Cgram.Span[0]|v.Cgram.Span[1]<<8;
                            byte E(int value)=>(byte)((value&31)<<3|(value&31)>>2);
                            fills[i]=new(E(rgb),E(rgb>>5),E(rgb>>10));
                        }
                    frames.Add(prior with {Overlays=ids,Fills=fills});framesChecked++;
                },observeWrites:reference.Writes,observePalette:palette.Tick);
            if(!motion.Frames.SequenceEqual(bank.Clips[t.Clip].Frames)||
               !motion.Cues.SequenceEqual(bank.Clips[t.Clip].Cues)||frames.Count!=old.Frames.Length)
                throw new InvalidDataException($"Impact repair changed motion/cues: {t.Effect}/{t.Air}/{t.Enemy}/{t.Flags}/{t.Result}.");
            var clip=new PcVisualClip{Frames=frames.ToArray()};
            var signature=Hash(JsonSerializer.SerializeToUtf8Bytes(clip));
            if(!clipKeys.TryGetValue(signature,out var index))
            {index=clips.Count;clips.Add(clip);clipKeys.Add(signature,index);}
            if(t.Visuals!=index)changedTracks++;
            t.Visuals=index;
            if(n%10==0||n+1==tracks.Length)
                Console.WriteLine($"Impact contexts {n+1}/{tracks.Length}; new images {added.Count}; seconds {watch.Elapsed.TotalSeconds:F1}.");
        }
        using var input=original.GetEntry("game.json")!.Open();var root=JsonNode.Parse(input)!;
        root["PreviousContentIdentities"]=JsonSerializer.SerializeToNode(parent.Data.PreviousContentIdentities.Append(parent.Identity).Distinct().ToArray());
        root["BattleArtwork"]!["Motion"]!["Tracks"]=JsonSerializer.SerializeToNode(bank.Tracks);
        root["BattleArtwork"]!["Motion"]!["Visuals"]!["Clips"]=JsonSerializer.SerializeToNode(clips);
        foreach(var im in images.Skip(parent.Data.Images.Count))
            root["Images"]!.AsArray().Add(JsonSerializer.SerializeToNode(im with {Priority=null,Columns=null}));
        var changed=new Dictionary<string,byte[]>(added);
        foreach(var name in new[]{"BinaryBank","PaletteBank"})
        {
            var descriptor=root["BattleArtwork"]!["Skills"]![name]!.AsObject();
            var entry=descriptor["Entry"]!.GetValue<string>();
            using var stream=original.GetEntry(entry)!.Open();using var buffer=new MemoryStream();stream.CopyTo(buffer);
            var bytes=buffer.ToArray();
            if(System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(14))!=parent.Data.Images.Count)
                throw new InvalidDataException("Image ancestry differs.");
            System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(14),images.Count);
            descriptor["Sha256"]=Hash(bytes);if(name=="PaletteBank")descriptor["CatalogueCount"]=images.Count;
            changed[entry]=bytes;
        }
        var masks=PcImageMaskCodec.Write(images);
        root["ImageMasks"]=JsonSerializer.SerializeToNode(new PcImageMaskBankAsset(PcImageMaskCodec.Entry,Hash(masks),images.Count));
        changed[PcImageMaskCodec.Entry]=masks;
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        using(var output=ZipFile.Open(destination+".partial",ZipArchiveMode.Create))
        {
            foreach(var entry in original.Entries)
            {
                using var target=output.CreateEntry(entry.FullName,CompressionLevel.Fastest).Open();
                if(entry.FullName=="game.json")JsonSerializer.Serialize(target,root);
                else if(changed.TryGetValue(entry.FullName,out var bytes))target.Write(bytes);
                else{using var stream=entry.Open();stream.CopyTo(target);}
            }
            foreach(var (entry,pixels) in added)
            {using var target=output.CreateEntry(entry,CompressionLevel.Fastest).Open();target.Write(pixels);}
        }
        using var check=new PcContent(destination+".partial",validateImagePixels:false,deferAnimations:true);
        using var result=ZipFile.OpenRead(destination+".partial");var retained=0;
        foreach(var entry in original.Entries.Where(e=>e.FullName!="game.json"&&!changed.ContainsKey(e.FullName)))
        {
            using var a=entry.Open();using var b=result.GetEntry(entry.FullName)!.Open();
            if(!SHA256.HashData(a).SequenceEqual(SHA256.HashData(b)))throw new InvalidDataException("Unrelated package entry changed.");
            retained++;
        }
        var identity=check.Identity;check.Dispose();result.Dispose();File.Move(destination+".partial",destination);
        File.WriteAllText(destination+".upgrade.json",JsonSerializer.Serialize(new{Passed=true,ParentIdentity=parent.Identity,
            ContentIdentity=identity,TracksChecked=tracks.Length,ChangedTracks=changedTracks,FramesChecked=framesChecked,
            UniqueOverlayComparisons=overlaysCompared,AddedImages=added.Count,RetainedEntries=retained,
            MotionAndCuesUnchanged=true,OriginalImagesUnchanged=true,CpuExecuted=false,OutputSha256=Hash(File.ReadAllBytes(destination))}));
    }
    private static string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes));
}
