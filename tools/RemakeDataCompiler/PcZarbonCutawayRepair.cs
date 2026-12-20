using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;

// Offline repair of the fixed cutaway only. Reuses qualified score-specific
// PCM components; no ROM, sound driver or machine snapshot enters the player.
internal static class PcZarbonCutawayRepair
{
    private delegate void Echo(int dryLeft,int dryRight,ref int left,ref int right);
    internal static void Run(string contentPath,string audioPath,string attackPath,string returnPath,string directory,string? repairedAudioPath=null)
    {
        Directory.CreateDirectory(directory);
        var output=Path.Combine(directory,"game.pcdata");var audioOutput=Path.Combine(directory,"audio.pcaudio");
        if(File.Exists(output)||File.Exists(audioOutput))throw new IOException("Preserve previous cutaway candidates.");
        if(FileHash(contentPath)!="9396C0F0C54C1752DDEF66A16C4357C5DE248B3556DCD88C1FC68E1A4B194D58")throw new InvalidDataException("Qualified visual parent changed.");
        using var content=new PcContent(contentPath,validateImagePixels:false,deferAnimations:true);
        using var old=ZipFile.OpenRead(contentPath);
        var root=JsonNode.Parse(old.GetEntry("game.json")!.Open())!;
        root["PreviousContentIdentities"]=JsonSerializer.SerializeToNode(content.Data.PreviousContentIdentities.Append(content.Identity).Distinct().ToArray());
        var added=new Dictionary<string,byte[]>();var images=content.Data.Images.ToList();var known=images.Select(i=>i.Id).ToHashSet();
        var changedFrames=new Dictionary<string,int[]>();
        foreach(var (path,key,listKey) in new[]{(attackPath,"AttackFrames","attack"),(returnPath,"ReturnFrames","Frames")})
        {
            var proof=JsonNode.Parse(File.ReadAllText(path+".conversion.json"))!;
            if(proof["VisibleScanlineRaster"]!.GetValue<bool>()!=true||!proof["RetainedFirstLastRastersMatch"]!.GetValue<bool>()||!proof["RetainedTerminalMemoryMatchesOutsideDeclaredScratch"]!.GetValue<bool>())throw new InvalidDataException("Missing source raster boundary proof.");
            using var media=ZipFile.OpenRead(path);var timeline=JsonNode.Parse(media.GetEntry("manifest.json")!.Open())![listKey]!.Deserialize<string[]>()!;
            var previous=root["NamekCutaway"]![key]!.Deserialize<string[]>()!;
            if(previous.Length!=timeline.Length||previous[0]!=timeline[0]||previous[^1]!=timeline[^1])throw new InvalidDataException("Retained cutaway boundaries changed.");
            changedFrames[key]=Enumerable.Range(0,timeline.Length).Where(i=>previous[i]!=timeline[i]).ToArray();
            var expected=key=="AttackFrames"?new[]{145,304,584,735}:new[]{18,60,81,157,159,294,322,340,346,352,358,364,370,376,382,396,401,406,411,416,421,426,431,434,498,512};
            if(!changedFrames[key].SequenceEqual(expected))throw new InvalidDataException("Visible raster transition scope differs.");
            root["NamekCutaway"]![key]=JsonSerializer.SerializeToNode(timeline);
            foreach(var id in timeline.Distinct().Where(id=>known.Add(id)))
            {
                var entry="images/"+id+".rgba";using var stream=media.GetEntry(entry)!.Open();using var bytes=new MemoryStream();stream.CopyTo(bytes);var raw=bytes.ToArray();
                if(raw.Length!=256*224*4||!id.EndsWith(Hash(raw),StringComparison.Ordinal))throw new InvalidDataException("Converted raster hash differs.");
                var descriptor=content.Data.Images.First(i=>i.Id==previous[0]) with{Id=id,Entry=entry,Sha256=Hash(raw)};images.Add(descriptor);
                root["Images"]!.AsArray().Add(JsonSerializer.SerializeToNode(descriptor with{Priority=null,Columns=null}));added[entry]=raw;
            }
        }
        var replacements=new Dictionary<string,byte[]>();
        foreach(var name in new[]{"BinaryBank","PaletteBank"})
        {
            var descriptor=root["BattleArtwork"]!["Skills"]![name]!;var entry=descriptor["Entry"]!.GetValue<string>();using var stream=old.GetEntry(entry)!.Open();using var bytes=new MemoryStream();stream.CopyTo(bytes);var raw=bytes.ToArray();
            if(System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(raw.AsSpan(14))!=content.Data.Images.Count)throw new InvalidDataException("Image ancestry differs.");
            System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(raw.AsSpan(14),images.Count);descriptor["Sha256"]=Hash(raw);if(name=="PaletteBank")descriptor["CatalogueCount"]=images.Count;replacements[entry]=raw;
        }
        var masks=PcImageMaskCodec.Write(images);root["ImageMasks"]=JsonSerializer.SerializeToNode(new PcImageMaskBankAsset(PcImageMaskCodec.Entry,Hash(masks),images.Count));replacements[PcImageMaskCodec.Entry]=masks;
        using(var target=ZipFile.Open(output,ZipArchiveMode.Create))
        {
            foreach(var entry in old.Entries){using var stream=target.CreateEntry(entry.FullName,CompressionLevel.Fastest).Open();if(entry.FullName=="game.json")JsonSerializer.Serialize(stream,root);else if(replacements.TryGetValue(entry.FullName,out var raw))stream.Write(raw);else{using var source=entry.Open();source.CopyTo(stream);}}
            foreach(var (entry,raw) in added){using var stream=target.CreateEntry(entry,CompressionLevel.Fastest).Open();stream.Write(raw);}
        }
        using var check=new PcContent(output,validateImagePixels:false,deferAnimations:true);using var candidate=ZipFile.OpenRead(output);var retained=0;
        foreach(var entry in old.Entries.Where(e=>e.FullName!="game.json"&&!replacements.ContainsKey(e.FullName))){using var a=entry.Open();using var b=candidate.GetEntry(entry.FullName)!.Open();if(!SHA256.HashData(a).SequenceEqual(SHA256.HashData(b)))throw new InvalidDataException("Unrelated content changed.");retained++;}
        Console.WriteLine($"Retained {retained} content entries; corrected {changedFrames.Values.Sum(a=>a.Length)} frames.");
        if(repairedAudioPath is null)WriteAudio(content.Data.BattleEffectAudio??throw new InvalidDataException("Missing score1 catalogue."),audioPath,directory);
        else
        {
            var receipt=JsonNode.Parse(File.ReadAllText(Path.ChangeExtension(repairedAudioPath,".export.json")))!;
            if(!receipt["Passed"]!.GetValue<bool>()||receipt["BasePackSha256"]!.GetValue<string>()!=FileHash(audioPath)||receipt["PackSha256"]!.GetValue<string>()!=FileHash(repairedAudioPath)||receipt["SourceNamekCutawayAudio"]!["Phrases"]!.AsArray().Single(p=>p!["Id"]!.GetValue<string>()==PcNamekCutawayAudio.Prefix)!["ScoreInstrumentContext"]!.GetValue<int>()!=1)throw new InvalidDataException("Reused attack audio provenance differs.");
            File.Copy(repairedAudioPath,audioOutput);File.Copy(Path.ChangeExtension(repairedAudioPath,".export.json"),Path.ChangeExtension(audioOutput,".export.json"));
        }
        File.WriteAllText(Path.Combine(directory,"repair.json"),JsonSerializer.Serialize(new{Passed=true,ParentIdentity=content.Identity,ContentIdentity=check.Identity,ParentContentSha256=FileHash(contentPath),ContentSha256=FileHash(output),AudioSha256=FileHash(audioOutput),ChangedFrames=changedFrames,AddedImages=added.Count,RetainedEntries=retained,OnlyCutawayChanged=true,SourceCommitAddress="05:830D after scanline180",NoPlayerFilesChanged=true,NoWindow=true,NoAudioDevice=true},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine($"Cutaway repaired: {added.Count} new pictures, score1 attack PCM phrase; unrelated content/audio retained exactly.");
    }
    internal static void Audio(string cataloguePath,string audioPath,string directory)
    {
        var catalogue=JsonSerializer.Deserialize<PcNativeEffectAudioData>(File.ReadAllText(cataloguePath))!;
        Directory.CreateDirectory(directory);WriteAudio(catalogue,audioPath,directory);
    }
    private static void WriteAudio(PcNativeEffectAudioData catalogue,string audioPath,string directory)
    {
        var audioOutput=Path.Combine(directory,"audio.pcaudio");
        if(File.Exists(audioOutput))throw new IOException("Preserve previous PCM candidates.");
        if(FileHash(audioPath)!="5E32DF798900E12AF2F11EAEE732F771FF6D18DBB1619F296C3B2EB80FFC8381")throw new InvalidDataException("Qualified PCM parent changed.");
        var bank=new PcAudioBank(audioPath,deferSamples:true);
        var prefix=new[]{(0,128),(115,4),(448,28),(466,28),(484,28),(502,28),(519,29),(551,29),(676,28),(746,128),(746,17),(799,31),(843,128),(861,31)};
        // The independently qualified counterattack phrase is retained byte for byte.
        var phrases=new Dictionary<string,byte[]>();var proofs=new List<object>();
        foreach(var (id,ticks,cues) in new[]{(PcNamekCutawayAudio.Prefix,991,prefix)})
        {
            var requests=cues.Select(c=>new PcNativeEffectAudioRequest(c.Item1,c.Item2,0)).ToArray();var plan=PcNativeEffectAudioPlan.Build(catalogue,requests);
            if(plan.MissingCommands.Count!=0||plan.DroppedRequests!=0)throw new InvalidDataException("Incomplete source sound queue.");
            byte[] Render()
            {
                var player=new PcNativeEffectAudioPlayer(bank,plan);var type=typeof(PcAudioMixer).Assembly.GetType("DbzLotss.RemakeRuntime.PcBattleEcho",true)!;var echo=Activator.CreateInstance(type,true)!;
                type.GetMethod("SetMusic")!.Invoke(echo,new object?[]{"music-2-01",false});var process=type.GetMethod("Process")!.CreateDelegate<Echo>(echo);
                var pcm=new byte[ticks*32000/60*4];for(var sample=0;sample<pcm.Length/4;sample++){player.Read(out var left,out var right);var dryLeft=left;var dryRight=right;process(dryLeft,dryRight,ref left,ref right);System.Buffers.Binary.BinaryPrimitives.WriteInt16LittleEndian(pcm.AsSpan(sample*4),(short)Math.Clamp(left,short.MinValue,short.MaxValue));System.Buffers.Binary.BinaryPrimitives.WriteInt16LittleEndian(pcm.AsSpan(sample*4+2),(short)Math.Clamp(right,short.MinValue,short.MaxValue));player.Advance(1);}return pcm;
            }
            var raw=Render();if(!raw.SequenceEqual(Render()))throw new InvalidDataException("PCM composition is not deterministic.");var end=raw.Length/4;while(end>0&&raw.AsSpan((end-1)*4,4).SequenceEqual(new byte[4]))end--;
            if(raw.AsSpan(raw.Length-640*4).ContainsAnyExcept((byte)0))throw new InvalidDataException($"{id} has not released before its live page gate: end {end}/{raw.Length/4}.");
            var oldHash=bank.Checksum(id);phrases[id]=raw;proofs.Add(new{Id=id,DisplayTicks=ticks,Cues=cues.Select(c=>new{Frame=c.Item1,Command=c.Item2}),QualifiedReleaseEnd=end,NaturalReleaseBeforeLivePage=true,DeterministicRepeat=true,MusicPortTouched=false,ScoreInstrumentContext=1,OldPcmSha256=oldHash,PcmSha256=Hash(raw),Dispatches=plan.Dispatches,Parts=plan.Segments.Select(s=>s.Part).Distinct(),ComponentPcmReusedExactly=true,MusicNotesBaked=false});
        }
        using var originalAudio=ZipFile.OpenRead(audioPath);var audioRoot=JsonNode.Parse(originalAudio.GetEntry("audio.json")!.Open())!;var audioReplacements=new Dictionary<string,byte[]>();
        foreach(var clip in audioRoot["Clips"]!.AsArray()){var id=clip!["Id"]!.GetValue<string>();if(!phrases.TryGetValue(id,out var raw))continue;clip["Sha256"]=Hash(raw);clip["Peak"]=System.Runtime.InteropServices.MemoryMarshal.Cast<byte,short>(raw).ToArray().Max(s=>Math.Abs((int)s));audioReplacements[clip["Entry"]!.GetValue<string>()]=raw;}
        using(var target=ZipFile.Open(audioOutput,ZipArchiveMode.Create)){foreach(var entry in originalAudio.Entries){using var stream=target.CreateEntry(entry.FullName,CompressionLevel.Fastest).Open();if(entry.FullName=="audio.json")JsonSerializer.Serialize(stream,audioRoot);else if(audioReplacements.TryGetValue(entry.FullName,out var raw))stream.Write(raw);else{using var source=entry.Open();source.CopyTo(stream);}}}
        using var checkedAudio=ZipFile.OpenRead(audioOutput);var audioRetained=0;foreach(var entry in originalAudio.Entries.Where(e=>e.FullName!="audio.json"&&!audioReplacements.ContainsKey(e.FullName))){using var a=entry.Open();using var b=checkedAudio.GetEntry(entry.FullName)!.Open();if(!SHA256.HashData(a).SequenceEqual(SHA256.HashData(b)))throw new InvalidDataException("Unrelated PCM changed.");audioRetained++;}
        var sourceAudio=JsonNode.Parse(File.ReadAllText("generated/pc-cutaway-audio13932/audio.export.json"))!["SourceNamekCutawayAudio"]!.DeepClone();
        var originalPhrases=sourceAudio["Phrases"]!.AsArray();
        var prefixIndex=Enumerable.Range(0,originalPhrases.Count).Single(i=>originalPhrases[i]!["Id"]!.GetValue<string>()==PcNamekCutawayAudio.Prefix);
        originalPhrases[prefixIndex]=JsonSerializer.SerializeToNode(proofs[0]);

        File.WriteAllText(Path.ChangeExtension(audioOutput,".export.json"),JsonSerializer.Serialize(new{Passed=true,PackSha256=FileHash(audioOutput),BasePackSha256=FileHash(audioPath),SourceNamekCutawayAudio=sourceAudio,RetainedClips=audioRetained,NoAudioDevice=true,NoOriginalCpu=true,NoOfflineSpcNeeded=true,NoRuntimeRom=true},new JsonSerializerOptions{WriteIndented=true}));
    }
    private static string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes));
    private static string FileHash(string path){using var stream=File.OpenRead(path);return Convert.ToHexString(SHA256.HashData(stream));}
}
