using System.Collections.Concurrent;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;

// One offline conversion job, with independent source state per worker. Native
// output order is deterministic; previous clip/image indices are retained.
public static class PcBodySwitchSceneConverter
{
    private sealed record Job(int Player,int Opponent,bool Enemy,bool Air,int Flags,int State,int Result,int PlayerFavorite,int EnemyFavorite);
    private sealed record NewTexture(byte[] Pixels,int Size,byte[]? Depth);
    public static void Upgrade(string rom,string previous,string destination,bool focused=false)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial"))throw new IOException("Choose a fresh Body Switch output.");
        using var parent=new PcContent(previous);var d=parent.Data;var bank=d.BattleArtwork!.Skills!;
        if(d.Format!="lotss-pc-content-55")throw new InvalidDataException("Expected retained native format55 parent.");
        var bytes=File.ReadAllBytes(rom);var source=new OriginalEffectData(bytes);
        var known=d.Images.Where(i=>i.Id.StartsWith("battle/skills/",StringComparison.Ordinal)).Select(i=>i.Id).ToHashSet(StringComparer.Ordinal);
        var added=new ConcurrentDictionary<string,NewTexture>(StringComparer.Ordinal);
        string Texture(byte[] pixels,int size,byte[]? depth)
        {
            using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);hash.AppendData(pixels);if(depth is not null)hash.AppendData(depth);var id="battle/skills/"+Convert.ToHexString(hash.GetHashAndReset());
            if(!known.Contains(id))added.TryAdd(id,new(pixels,size,depth));return id;
        }
        var pool=Enumerable.Range(0,8).Select(i=>(int)source.ReadByte(0x008AE5+i)).Concat(d.Guru.PoweredIdentities.Select(i=>(int)i)).Concat(new[]{16,17,49,57,58,74,77,79,80}).Distinct().Order().ToArray();
        var jobs=new List<Job>();
        foreach(var player in pool)foreach(var enemy in player==49?new[]{false,true}:new[]{true})
        foreach(var opponent in enemy?new[]{49,98}:new[]{49})
        foreach(var air in new[]{false,true})foreach(var flags in d.BattleArtwork.MapFlags.Distinct().Order())
        foreach(var state in new[]{0,1,128})foreach(var result in state==0?new[]{0,1,2}:state==1?new[]{3,4}:new[]{0})
        foreach(var pf in new[]{0,6})foreach(var ef in new[]{0,6})jobs.Add(new(player,opponent,enemy,air,flags,state,result,pf,ef));
        var retained=bank.Tracks.Select(t=>(t.Actor,t.Action,t.Enemy,t.Air,t.Flags,t.Result,t.Context,t.Scene,t.Target)).ToHashSet();
        jobs.RemoveAll(j=>retained.Contains((j.Enemy?j.Opponent:j.Player,46,j.Enemy,j.Air,j.Flags,j.Result,PcBodySwitchVisualContext.Create(j.State,j.PlayerFavorite,j.EnemyFavorite),5,(int?)(j.Enemy?j.Player:j.Opponent))));
        // First qualify actual saved-turn bindings with a small append-only
        // candidate. The full conversion later retains it and adds every
        // remaining source owner; this is not full-scene coverage.
        if(focused)jobs.RemoveAll(j=>j.Air||j.Flags!=d.BattleArtwork.MapFlags[16]||
            !new (int,int,bool)[]{(57,49,true),(49,49,false),(66,49,true),(66,98,true),(80,98,true)}.Contains((j.Player,j.Opponent,j.Enemy)));
        if(jobs.Count==0)throw new InvalidDataException("All requested Body Switch owners are already retained.");
        var tracks=bank.Tracks.ToList();var clips=bank.Clips.ToList();var oldTracks=tracks.Count;var oldClips=clips.Count;var oldImages=d.Images.Count;var rows=new List<object>();
        var keys=clips.Select((c,i)=>(Key:Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(c))),Index:i)).ToDictionary(p=>p.Key,p=>p.Index);
        var degree=Math.Min(8,Math.Max(1,Environment.ProcessorCount/2));
        using var workers=new ThreadLocal<(OriginalEffectData Source,OriginalBattleGraphics Graphics)>(()=>(new(bytes),new(bytes)));
        var done=0;
        foreach(var batch in jobs.Chunk(16))
        {
            var results=new (PcSkillClip Clip,PcRaditzSceneReference.Evidence Proof)[batch.Length];
            Parallel.For(0,batch.Length,new ParallelOptions{MaxDegreeOfParallelism=degree},i=>
            {
                var job=batch[i];var worker=workers.Value;var outcome=new BattleResultState(job.Result==0?0:1,job.Result==0?0:job.Result-1,0);
                try{results[i]=PcRaditzSceneReference.BuildBodySwitch(worker.Source,worker.Graphics,job.Player,job.Opponent,job.Enemy,job.Air,job.Flags,job.State,outcome,Texture,playerFavorite:job.PlayerFavorite,enemyFavorite:job.EnemyFavorite);}
                catch(Exception ex){throw new InvalidDataException($"Body Switch source owner {JsonSerializer.Serialize(job)}: {ex.Message}",ex);}
            });
            for(var i=0;i<batch.Length;i++)
            {
                var job=batch[i];var (clip,proof)=results[i];var key=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(clip)));
                if(!keys.TryGetValue(key,out var index)){index=clips.Count;clips.Add(clip);keys.Add(key,index);}
                var context=PcBodySwitchVisualContext.Create(job.State,job.PlayerFavorite,job.EnemyFavorite);
                tracks.Add(new(job.Enemy?job.Opponent:job.Player,46,job.Enemy,job.Air,job.Flags,job.Result,index){Scene=5,Context=context,Target=job.Enemy?job.Player:job.Opponent});
                rows.Add(new{Owner=job,Context=context,Clip=index,Proof=proof});
            }
            done+=batch.Length;if(done%128==0||done==jobs.Count)Console.WriteLine($"Resolved {done}/{jobs.Count} Body Switch owners; {clips.Count-oldClips} new clips; {degree} independent source workers.");
        }
        foreach(var pair in added.OrderBy(p=>p.Key,StringComparer.Ordinal))
        {
            var im=pair.Value;var entry="images/"+pair.Key+".rgba";d.Images.Add(new(pair.Key,entry,im.Size,im.Depth is null?im.Size:128,0,0,Convert.ToHexString(SHA256.HashData(im.Pixels)),im.Depth));
        }
        bank.Tracks=tracks.ToArray();bank.Clips=clips.ToArray();d.PreviousContentIdentities=d.PreviousContentIdentities.Append(parent.Identity).Distinct().ToArray();
        var native=PcSkillBankCodec.Write(bank.Clips,d.Images);bank.BinaryBank=new(PcSkillBankCodec.Entry,Convert.ToHexString(SHA256.HashData(native)),bank.Clips.Length,bank.Clips.Select(c=>new PcSkillAudioClock(c.Motion.Frames.Length,c.Motion.Cues)).ToArray());
        var masks=PcImageMaskCodec.Write(d.Images);d.ImageMasks=new(PcImageMaskCodec.Entry,Convert.ToHexString(SHA256.HashData(masks)),d.Images.Count);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        using(var zip=ZipFile.Open(destination+".partial",ZipArchiveMode.Create))
        {
            foreach(var image in d.Images){using var output=zip.CreateEntry(image.Entry,CompressionLevel.Fastest).Open();output.Write(added.TryGetValue(image.Id,out var im)?im.Pixels:parent.Pixels(image.Id));}
            using(var output=zip.CreateEntry(PcSkillBankCodec.Entry,CompressionLevel.Fastest).Open())output.Write(native);
            using(var output=zip.CreateEntry(PcImageMaskCodec.Entry,CompressionLevel.Fastest).Open())output.Write(masks);
            var stored=bank.Clips;var images=d.Images;bank.Clips=[];d.Images=images.Select(i=>i with{Priority=null,Columns=null}).ToList();
            try{using var output=zip.CreateEntry("game.json",CompressionLevel.Fastest).Open();JsonSerializer.Serialize(output,d);}finally{bank.Clips=stored;d.Images=images;}
        }
        File.Move(destination+".partial",destination);
        File.WriteAllText(destination+".body-switch.json",JsonSerializer.Serialize(new{Passed=true,Focused=focused,OldTracks=oldTracks,OldClips=oldClips,OldImages=oldImages,Tracks=tracks.Count,Clips=clips.Count,Images=d.Images.Count,Pool=pool,Owners=rows,OriginalCpuExecuted=false,RuntimeQualified=false,CampaignComplete=false},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine("Body Switch native source conversion finished; actual-turn/render/save/PCM qualification remains separate.");
    }
}
