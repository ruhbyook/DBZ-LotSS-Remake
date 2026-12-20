using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;

public static class PcTransformationQualification
{
    public static void Run(string reference,string previous,string candidate,string report)
    {
        var bytes=File.ReadAllBytes(reference);var source=new OriginalEffectData(bytes);var graphics=new OriginalBattleGraphics(bytes);
        using var parent=new PcContent(previous);using var content=new PcContent(candidate);var scenes=content.Data.Transformations!;var bank=content.Data.BattleArtwork!.Skills!;
        var pool=Enumerable.Range(0,105).Where(p=>p==83||graphics.HasIdentity(p)&&(graphics.PoseCount(p)>5||(source.ReadByte(0x0D8200+p)&128)!=0)).ToArray();
        if(!scenes.Players.SequenceEqual(pool)||source.ReadWord(0x05E217)!=0xE38E||source.ReadWord(0x05E16D)!=0xF6FE)throw new InvalidDataException("Source transformation context/handler domain differs.");
        var ids=content.Data.Images.ToDictionary(i=>i.Id,StringComparer.Ordinal);var rows=new List<object>();var rasters=0;var textureChecks=0;
        string Hash(PcSkillClip c)=>Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(c)));
        string Texture(byte[] pixels,int size,byte[]? depth)
        {
            using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);hash.AppendData(pixels);if(depth is not null)hash.AppendData(depth);var id="battle/skills/"+Convert.ToHexString(hash.GetHashAndReset());
            if(!ids.TryGetValue(id,out var image)||image.Width!=size||image.Height!=(depth is null?size:128))throw new InvalidDataException("Missing resolved transformation texture.");return id;
        }
        foreach(var t in scenes.Tracks.GroupBy(t=>t.Clip).Select(g=>g.First()))
        {
            var c=bank.Clips[t.Clip];var (actual,proof)=PcRaditzSceneReference.BuildTransformation(source,graphics,t.Player,t.From,(pixels,size,depth)=>
            {
                var id=Texture(pixels,size,depth);if(!content.Pixels(id).SequenceEqual(pixels)||!(ids[id].Priority??[]).SequenceEqual(depth??[]))throw new InvalidDataException("Transformation source texture/depth differs.");textureChecks++;return id;
            },(frame,m,v,layers)=>
            {
                var actual=PcTransformationRenderer.RenderArena(content,c,frame,includeTerrain:false);var expected=layers.Reference(m,v,actors:true,fill:layers.Flashed||layers.TerrainMask(m)==0);
                if(!actual.SequenceEqual(expected)){File.WriteAllBytes(report+$".{t.From}-{t.Player}-{frame}.actual.rgba",actual);File.WriteAllBytes(report+$".{t.From}-{t.Player}-{frame}.expected.rgba",expected);throw new InvalidDataException($"Native transformation frame differs:{t.From}/player{t.Player}/frame{frame}.");}
                if(frame is 0 or 118 or 246||frame==c.Motion.Frames.Length-1)File.WriteAllBytes(report+$".{t.From}-{t.Player}-{frame}.rgba",actual);rasters++;
            });
            if(Hash(actual)!=Hash(c))throw new InvalidDataException("Transformation codec changed source records.");rows.Add(new{t.From,t.To,t.Player,t.Clip,Proof=proof,ClipSha256=Hash(c)});
            Console.WriteLine($"Qualified transformation{t.From}/player{t.Player}: {proof.Frames} exact native/source frames.");
        }
        var owners=new List<object>();foreach(var t in scenes.Tracks)
        {
            var (c,_)=PcRaditzSceneReference.BuildTransformation(source,graphics,t.Player,t.From,Texture);var hash=Hash(c);
            if(hash!=Hash(bank.Clips[t.Clip]))throw new InvalidDataException("Transformation player context changed source records.");owners.Add(new{t.From,t.Player,t.Clip,ClipSha256=hash});
            if(owners.Count%30==0||owners.Count==scenes.Tracks.Length)Console.WriteLine($"Qualified source scene owners{owners.Count}/{scenes.Tracks.Length}.");
        }
        var oldCount=parent.Data.Images.Count;if(!content.Data.Images.Take(oldCount).Select(i=>(i.Id,i.Sha256)).SequenceEqual(parent.Data.Images.Select(i=>(i.Id,i.Sha256))))throw new InvalidDataException("A prior qualified image changed.");
        var oldClips=parent.Data.BattleArtwork!.Skills!.Clips;for(var i=0;i<oldClips.Length;i++)if(Hash(oldClips[i])!=Hash(bank.Clips[i]))throw new InvalidDataException("A prior qualified clip changed.");
        var refused=0;
        void Reject(Action<PcGameData> change)
        {
            var d=new PcGameData{Format=content.Data.Format,BattleArtwork=new(){Skills=new(){Clips=bank.Clips.ToArray()}},Transformations=new(){Players=scenes.Players.ToArray(),Tracks=scenes.Tracks.Select(t=>t with{}).ToArray()}};change(d);
            try{PcTransformationData.Validate(d);}catch(InvalidDataException){refused++;return;}throw new InvalidOperationException("Invalid transformation data accepted.");
        }
        Reject(d=>d.Transformations=null);Reject(d=>d.Transformations!.Players=[]);Reject(d=>d.Transformations!.Players=[..scenes.Players,scenes.Players[0]]);Reject(d=>d.Transformations!.Tracks=[]);
        Reject(d=>d.Transformations!.Tracks[0]=null!);Reject(d=>d.Transformations!.Tracks[0]=d.Transformations.Tracks[0] with{To=56});Reject(d=>d.Transformations!.Tracks[0]=d.Transformations.Tracks[0] with{Clip=-1});Reject(d=>d.Transformations!.Tracks[0]=d.Transformations.Tracks[0] with{Player=105});
        Reject(d=>d.Transformations!.Tracks[0]=d.Transformations.Tracks[1]);Reject(d=>d.BattleArtwork!.Skills!.Clips[scenes.Tracks[0].Clip]=new());
        File.WriteAllText(report,JsonSerializer.Serialize(new{Passed=true,NativeRasterQualified=true,SourceContexts=owners,Variants=rows,Players=pool,ExcludedNonBattleGraphicsSlots=Enumerable.Range(0,105).Except(pool),ExactNativeRasters=rasters,TextureChecks=textureChecks,MalformedRefusals=refused,PreviousImagesPreserved=oldCount,PreviousClipsPreserved=oldClips.Length,NewImages=content.Data.Images.Count-oldCount,NewClips=bank.Clips.Length-oldClips.Length,NewIdentity=content.Identity,CandidateSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(candidate))),PreviousIdentity=parent.Identity,OriginalCpuExecuted=false,RuntimePlaybackConnected=false,AudioQualified=false,CampaignComplete=false},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine($"Qualified {rows.Count} variants,{rasters} exact rasters,{owners.Count} source owners,{refused} malformed refusals; native story/audio still pending.");
    }
}
