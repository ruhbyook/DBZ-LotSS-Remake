using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;

public static class PcTransformationHelperUpgrade
{
    public static void Run(string reference,string previous,string destination,string report)
    {
        if(File.Exists(report))throw new IOException("Choose a new helper qualification output.");
        using var content=new PcContent(previous);var data=content.Data;
        if(data.Transformations is not{} scenes||scenes.Players.Contains(83))throw new InvalidDataException("Expected the qualified ordinary transformation bank.");
        var bytes=File.ReadAllBytes(reference);var source=new OriginalEffectData(bytes);var graphics=new OriginalBattleGraphics(bytes);
        var ids=data.Images.ToDictionary(i=>i.Id);var rows=new List<object>();var checks=0;
        string Texture(byte[] pixels,int size,byte[]? depth)
        {
            using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);hash.AppendData(pixels);if(depth is not null)hash.AppendData(depth);var id="battle/skills/"+Convert.ToHexString(hash.GetHashAndReset());
            if(!ids.TryGetValue(id,out var image)||image.Width!=size||!content.Pixels(id).SequenceEqual(pixels)||!(image.Priority??[]).SequenceEqual(depth??[]))throw new InvalidDataException("Helper needs a new transformation texture.");return id;
        }
        var tracks=scenes.Tracks.ToList();var clips=data.BattleArtwork!.Skills!.Clips.ToList();var oldClips=clips.Count;var expected=new Dictionary<int,List<string>>();
        foreach(var from in new[]{53,55})
        {
            var frames=new List<string>();
            var (clip,proof)=PcRaditzSceneReference.BuildTransformation(source,graphics,83,from,Texture,(frame,m,v,layers)=>frames.Add(Convert.ToHexString(SHA256.HashData(layers.Reference(m,v,actors:true,fill:layers.Flashed||layers.TerrainMask(m)==0)))));
            var hash=SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(clip));
            var match=scenes.Tracks.Where(t=>t.From==from).FirstOrDefault(t=>SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(data.BattleArtwork!.Skills!.Clips[t.Clip])).SequenceEqual(hash));
            var index=match?.Clip??clips.Count;if(match is null)clips.Add(clip);expected.Add(index,frames);
            tracks.Add(new(from,from==53?54:56,83,index));checks+=proof.Frames;
            rows.Add(new{From=from,Player=83,Clip=index,Proof=proof,ExactClipSha256=Convert.ToHexString(hash)});
        }
        var binary=PcSkillBankCodec.Write(clips.ToArray(),data.Images);
        var descriptor=new PcSkillBankAsset(PcSkillBankCodec.Entry,Convert.ToHexString(SHA256.HashData(binary)),clips.Count,clips.Select(c=>new PcSkillAudioClock(c.Motion.Frames.Length,c.Motion.Cues)).ToArray());
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        if(!File.Exists(destination))using(var input=ZipFile.OpenRead(previous))using(var output=ZipFile.Open(destination,ZipArchiveMode.Create))
        {
            foreach(var entry in input.Entries)
            {
                using var target=output.CreateEntry(entry.FullName,CompressionLevel.Fastest).Open();
                if(entry.FullName=="game.json")
                {
                    using var json=JsonDocument.Parse(entry.Open());var root=System.Text.Json.Nodes.JsonNode.Parse(json.RootElement.GetRawText())!;
                    root["Transformations"]=JsonSerializer.SerializeToNode(new PcTransformationData{Players=scenes.Players.Append(83).Order().ToArray(),Tracks=tracks.OrderBy(t=>t.From).ThenBy(t=>t.Player).ToArray()});
                    root["BattleArtwork"]!["Skills"]!["BinaryBank"]=JsonSerializer.SerializeToNode(descriptor);
                    root["PreviousContentIdentities"]=JsonSerializer.SerializeToNode(data.PreviousContentIdentities.Append(content.Identity).Distinct().ToArray());
                    using var writer=new Utf8JsonWriter(target);root.WriteTo(writer);
                }
                else if(entry.FullName==PcSkillBankCodec.Entry)target.Write(binary);
                else{using var stream=entry.Open();stream.CopyTo(target);}
            }
        }
        using var result=new PcContent(destination);
        if(result.Data.Images.Count!=data.Images.Count||result.Data.BattleArtwork!.Skills!.BinaryBank!.Sha256!=descriptor.Sha256)throw new InvalidDataException("Helper extension changed media metadata.");
        for(var i=0;i<oldClips;i++)if(!SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(result.Data.BattleArtwork.Skills.Clips[i])).SequenceEqual(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(data.BattleArtwork!.Skills!.Clips[i]))))throw new InvalidDataException("Helper extension changed a retained clip.");
        foreach(var track in result.Data.Transformations!.Tracks.Where(t=>t.Player==83))for(var frame=0;frame<expected[track.Clip].Count;frame++)
            if(Convert.ToHexString(SHA256.HashData(PcTransformationRenderer.RenderArena(result,result.Data.BattleArtwork!.Skills!.Clips[track.Clip],frame,includeTerrain:false)))!=expected[track.Clip][frame])throw new InvalidDataException("Native helper transformation raster differs.");
        using(var a=ZipFile.OpenRead(previous))using(var b=ZipFile.OpenRead(destination))
            foreach(var entry in a.Entries.Where(e=>e.FullName!="game.json"&&e.FullName!=PcSkillBankCodec.Entry))
            {using var x=entry.Open();using var y=b.GetEntry(entry.FullName)!.Open();if(!SHA256.HashData(x).SequenceEqual(SHA256.HashData(y)))throw new InvalidDataException("Helper extension changed retained media bytes.");}
        File.WriteAllText(report,JsonSerializer.Serialize(new{Passed=true,AddedHelperContexts=rows,ExactSourceFrames=checks,AddedClips=clips.Count-oldClips,RetainedMediaExact=true,PreviousContent=content.Identity,Content=result.Identity,RuntimePlaybackQualified=false,CampaignComplete=false},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine("Qualified two hidden Yajirobe contexts with exact native/source rasters; all prior clips and images remain unchanged.");
    }
}
