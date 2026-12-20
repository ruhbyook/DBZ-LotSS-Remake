using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

public static class PcGiantPartyAlliesConverter
{
    public static void Upgrade(string reference,string previous,string sourceProof,string destination)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial")||File.Exists(destination+".giant-party-allies.json"))throw new IOException("Choose fresh Earth-survivor media outputs.");
        string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes));var rom=File.ReadAllBytes(reference);
        using var packet=JsonDocument.Parse(File.ReadAllText(sourceProof));var proof=packet.RootElement;int[] allies=[1,9,10,11,12,13];
        if(!proof.GetProperty("Passed").GetBoolean()||!proof.GetProperty("Allies").EnumerateArray().Select(a=>a.GetInt32()).SequenceEqual(allies)||proof.GetProperty("SourceCases").GetInt32()!=72||proof.GetProperty("DeterministicRepeats").GetInt32()!=12||proof.GetProperty("ActualStoryMap").GetInt32()!=5||proof.GetProperty("Flags").GetInt32()!=0||proof.GetProperty("Air").GetBoolean()||proof.GetProperty("BackgroundIndex").GetInt32()!=7||proof.GetProperty("OriginalCpuExecuted").GetBoolean()||proof.GetProperty("NativeLibraryCalls").GetInt32()!=0||Hash(rom)!=proof.GetProperty("ReferenceSha256").GetString())throw new InvalidDataException("Expected complete actual Earth-survivor source evidence.");
        using var parent=new PcContent(previous);var data=parent.Data;var art=data.BattleArtwork!;var bank=art.Skills!;
        if(art.MapFlags[5]!=0||bank.Tracks.Any(t=>t.Scene==12&&allies.Contains(t.Enemy?t.Target??-1:t.Actor)))throw new InvalidDataException("Expected actual Earth content before these six body layouts.");
        var source=new OriginalEffectData(rom);var graphics=new OriginalBattleGraphics(rom);var clips=bank.Clips.ToList();var tracks=bank.Tracks.ToList();var oldClips=clips.Count;var oldTracks=tracks.Count;var oldImages=data.Images.Count;
        var priorAudio=bank.Tracks.Where(t=>t.Scene==12).Select(t=>PcBattleAudioPlayback.Key(bank.Clips[t.Clip].Motion)).ToHashSet();
        var added=new Dictionary<string,byte[]>();var known=data.Images.Select(i=>i.Id).ToHashSet(StringComparer.Ordinal);
        string Texture(byte[] pixels,int size,byte[]? depth)
        {
            using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);hash.AppendData(pixels);if(depth is not null)hash.AppendData(depth);var id="battle/giant-physical/"+Convert.ToHexString(hash.GetHashAndReset());
            if(known.Add(id)){added.Add(id,pixels);data.Images.Add(new(id,"images/"+id+".rgba",size,depth is null?size:128,0,0,Hash(pixels),depth));}return id;
        }
        var cache=new Dictionary<(int Ally,bool Enemy,int Hits,int Rank),(PcSkillClip Clip,PcGiantPhysicalReference.Evidence Proof)>();
        (PcSkillClip Clip,PcGiantPhysicalReference.Evidence Proof) Build(int ally,bool enemy,int hits,int rank)
        {
            var key=(ally,enemy,hits,rank);if(!cache.TryGetValue(key,out var built))
            {
                built=PcGiantPhysicalReference.Build(source,graphics,0,false,false,hits,rank,Texture,reverse:!enemy,playerIdentity:ally);cache.Add(key,built);
            }
            return built;
        }
        var comparisons=new List<object>();var sourceRows=new HashSet<(int Ally,bool Enemy,int Hits,int Rank)>();var sources=proof.GetProperty("SourcePackets").EnumerateArray().ToArray();
        if(sources.Length!=12)throw new InvalidDataException("Expected both source directions for every legal survivor.");
        foreach(var sourcePacket in sources)
        {
            var path=sourcePacket.GetProperty("Path").GetString()!;var bytes=File.ReadAllBytes(path);if(Hash(bytes)!=sourcePacket.GetProperty("Sha256").GetString())throw new InvalidDataException("Earth-survivor source packet changed.");
            using var child=JsonDocument.Parse(bytes);var evidence=child.RootElement;
            if(!evidence.GetProperty("Passed").GetBoolean()||!evidence.GetProperty("DeterministicRepeat").GetBoolean()||!evidence.GetProperty("OrdinarySelectedEntry894A").GetBoolean()||!evidence.GetProperty("SetupNmiOutsideMovie").GetBoolean()||!evidence.GetProperty("OrdinaryTier5Unconditional").GetBoolean()||evidence.GetProperty("OriginalCpuExecuted").GetBoolean()||evidence.GetProperty("NativeLibraryCalls").GetInt32()!=0)throw new InvalidDataException("Unqualified ordinary survivor source packet.");
            foreach(var row in evidence.GetProperty("Cases").EnumerateArray())
            {
                var ally=row.GetProperty("Player").GetInt32();var enemy=row.GetProperty("EnemyAttacks").GetBoolean();var hits=row.GetProperty("Hits").GetInt32();var rank=row.GetProperty("Rank").GetInt32();
                if(!allies.Contains(ally)||row.GetProperty("Enemy").GetInt32()!=17||row.GetProperty("Map").GetInt32()!=5||row.GetProperty("Flags").GetInt32()!=0||row.GetProperty("Air").GetBoolean()||!row.GetProperty("OpaqueBackdrop").GetBoolean()||!sourceRows.Add((ally,enemy,hits,rank)))throw new InvalidDataException("Changed/duplicate Earth-survivor source owner.");
                var built=Build(ally,enemy,hits,rank);var expected=row.GetProperty("NativeFrameHashes").EnumerateArray().Select(h=>h.GetString()!).ToArray();var actual=built.Proof.NativeFrameHashes;
                var first=Enumerable.Range(0,Math.Min(expected.Length,actual.Length)).FirstOrDefault(i=>expected[i]!=actual[i],-1);var sounds=JsonSerializer.Serialize(built.Clip.Motion.Cues)==JsonSerializer.Serialize(row.GetProperty("Sounds"));
                var passed=first<0&&expected.Length==actual.Length&&sounds;
                comparisons.Add(new{Ally=ally,Enemy=enemy,Hits=hits,Rank=rank,Passed=passed,ExpectedFrames=expected.Length,ActualFrames=actual.Length,FirstDifferentFrame=first,ExpectedHash=first<0?null:expected[first],ActualHash=first<0?null:actual[first],SoundMatch=sounds});
                if(!passed)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);File.WriteAllText(destination+".giant-party-allies.json",JsonSerializer.Serialize(new{Passed=false,Stage="IndependentSourceNativeComposite",Comparisons=comparisons,OriginalCpuExecuted=false},new JsonSerializerOptions{WriteIndented=true}));
                    throw new InvalidDataException($"Earth-survivor producer differs: ally{ally}/enemy{enemy}/hits{hits}/rank{rank}/frame{first}; no pack emitted.");
                }
            }
        }
        foreach(var ally in allies)foreach(var enemy in new[]{false,true})foreach(var outcome in new[]{(Hits:0,Rank:0),(1,0),(1,1),(1,2),(1,3),(4,3)})
            if(!sourceRows.Contains((ally,enemy,outcome.Item1,outcome.Item2)))throw new InvalidDataException("Incomplete bounded survivor source result coverage.");
        var keys=new Dictionary<string,int>();var hashes=new Dictionary<int,string[]>();var contexts=new List<object>();var cues=new HashSet<string>();var count=0;
        foreach(var ally in allies)foreach(var enemy in new[]{false,true})foreach(var hits in Enumerable.Range(0,5))foreach(var rank in Enumerable.Range(0,4))
        {
            // Ordinary894A always sets tier5; the strong selector bit does not
            // change this source entry. Capture each hit/rank body layout once.
            var built=Build(ally,enemy,hits,rank);var key=Hash(JsonSerializer.SerializeToUtf8Bytes(built.Clip));
            if(!keys.TryGetValue(key,out var index)){index=clips.Count;clips.Add(built.Clip);keys.Add(key,index);hashes.Add(index,built.Proof.NativeFrameHashes);}
            cues.Add(PcBattleAudioPlayback.Key(built.Clip.Motion));
            foreach(var strong in new[]{false,true})
            {
                var result=hits==0?0:1+rank;var context=PcGiantPhysicalContext.Create(hits,rank,strong);tracks.Add(new(enemy?17:ally,0,enemy,false,0,result,index){Scene=12,Context=context,Target=enemy?ally:17});
                contexts.Add(new{Ally=ally,Actor=enemy?17:ally,Target=enemy?ally:17,Enemy=enemy,Flags=0,Air=false,Hits=hits,Rank=rank,Strong=strong,Result=result,Context=context,Clip=index,built.Proof.Frames,built.Proof.MaximumSprites});count++;
            }
            if(count%40==0)Console.WriteLine($"Qualified Earth-survivor physical: {count}/480 mappings, {keys.Count} clips, {added.Count} images.");
        }
        if(count!=480)throw new InvalidDataException("Incomplete actual Earth-survivor mappings.");
        bank.Clips=clips.ToArray();bank.Tracks=tracks.ToArray();data.PreviousContentIdentities=data.PreviousContentIdentities.Append(parent.Identity).Distinct().ToArray();var native=PcSkillBankCodec.Write(bank.Clips,data.Images);byte[] oldNative;
        using(var zip=ZipFile.OpenRead(previous)){using var input=zip.GetEntry(PcSkillBankCodec.Entry)!.Open();using var bytes=new MemoryStream();input.CopyTo(bytes);oldNative=bytes.ToArray();}
        if(!oldNative.AsSpan(18).SequenceEqual(native.AsSpan(18,oldNative.Length-18)))throw new InvalidDataException("Prior movie/palette/effect payload changed in survivor expansion.");
        bank.BinaryBank=new(PcSkillBankCodec.Entry,Hash(native),clips.Count,clips.Select(c=>new PcSkillAudioClock(c.Motion.Frames.Length,c.Motion.Cues)).ToArray());var masks=PcImageMaskCodec.Write(data.Images);data.ImageMasks=new(PcImageMaskCodec.Entry,Hash(masks),data.Images.Count);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);using(var zip=ZipFile.Open(destination+".partial",ZipArchiveMode.Create))
        {
            foreach(var image in data.Images){using var output=zip.CreateEntry(image.Entry,CompressionLevel.Fastest).Open();output.Write(added.TryGetValue(image.Id,out var pixels)?pixels:parent.Pixels(image.Id));}
            using(var output=zip.CreateEntry(PcSkillBankCodec.Entry,CompressionLevel.Fastest).Open())output.Write(native);using(var output=zip.CreateEntry(PcImageMaskCodec.Entry,CompressionLevel.Fastest).Open())output.Write(masks);
            var savedClips=bank.Clips;var savedImages=data.Images;bank.Clips=[];data.Images=savedImages.Select(i=>i with{Priority=null,Columns=null}).ToList();
            try{using var output=zip.CreateEntry("game.json",CompressionLevel.Fastest).Open();JsonSerializer.Serialize(output,data);}finally{bank.Clips=savedClips;data.Images=savedImages;}
        }
        File.Move(destination+".partial",destination);File.WriteAllText(destination+".giant-party-allies.json",JsonSerializer.Serialize(new{Passed=true,ReferenceSha256=Hash(rom),SourceProofSha256=Hash(File.ReadAllBytes(sourceProof)),SourceComparisons=comparisons,SourceContexts=count,ActualStoryMap=5,Flags=0,Air=false,BackgroundIndex=7,OldClips=oldClips,OldTracks=oldTracks,OldImages=oldImages,NewClips=keys.Count,NewImages=added.Count,OldAnimationPayloadPreserved=true,PriorTracksUnchanged=true,FullSourceBodiesCaptured=true,Contexts=contexts,NativeFrameHashes=hashes,FiniteCueKeys=cues.Order().ToArray(),NewFiniteCueKeys=cues.Except(priorAudio).Order().ToArray(),OriginalCpuExecuted=false,RuntimeConnected=false,FullEarthPartyPresentationComplete=false,CampaignComplete=false},new JsonSerializerOptions{WriteIndented=true}));
    }
}
