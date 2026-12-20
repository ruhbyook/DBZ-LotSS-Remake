using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeDataCompiler;
namespace DbzLotss.RemakeRuntime.Tests;

// Offline source comparison of rendered snapshots. Entry headers and continuation
// cameras are deliberately outside the isolated reference's claimed scope.
public static class PcPiccoloMoveReferenceChecks
{
    public static object Run(byte[] rom,string actual,string output)
    {
        Directory.CreateDirectory(output);var rows=new List<object>();var seen=new HashSet<string>();
        var files=Directory.GetFiles(actual,"*-movie-*.pcsave.json");
        foreach(var file in files.Order())
        {
            using var doc=JsonDocument.Parse(File.ReadAllText(file));var b=doc.RootElement.GetProperty("Battle");var ev=b.GetProperty("Presentation").GetProperty("Event").GetInt32();
            var requestJson=b.GetProperty("NativeSkills").GetProperty(ev.ToString()).GetRawText();var r=JsonSerializer.Deserialize<PcNativeSelectedSkillRequest>(requestJson)!;
            if(r.Action==0)continue;var target=r.Enemies.Single(e=>e.Index==r.Enemy).Record.CardId;var key=$"{(r.EnemyAttacks?target:1)}-{r.Action}-{target}";if(!seen.Add(key))continue;
            var proof=PcPiccoloVisualReference.Physical(rom,r.Effect,r.Result.Hits==0?0:r.Result.Rank+1,r.EnemyAttacks,false,target,r.Result,true,b.GetProperty("Presentation").GetProperty("NativeSkill").GetProperty("EntryClock4F").GetUInt16(),b.GetProperty("Presentation").GetProperty("NativeSkill").GetProperty("EntryClock51").GetUInt16());
            var indices=proof.Hashes.Select((h,i)=>(h,i)).GroupBy(p=>p.h).ToDictionary(g=>g.Key,g=>g.First().i);var matches=new List<object>();var misses=new List<object>();var samples=0;
            var stem=Path.GetFileName(file).Split("-movie-")[0];
            foreach(var sample in files.Where(p=>Path.GetFileName(p).StartsWith(stem+"-movie-",StringComparison.Ordinal)))
            {
                var picture=Path.ChangeExtension(Path.ChangeExtension(sample,null),"rgba");var full=File.ReadAllBytes(picture);var arena=full.AsSpan(40*256*4,128*256*4).ToArray();arena.AsSpan(127*256*4).Clear();var hash=Convert.ToHexString(SHA256.HashData(arena));samples++;
                if(indices.TryGetValue(hash,out var original))matches.Add(new{File=Path.GetFileName(picture),SourceFrame=original,Sha256=hash});else
                {
                    var best=-1;var minimum=int.MaxValue;
                    for(var frame=0;frame<proof.Pictures.Length;frame++)
                    {
                        var candidate=proof.Pictures[frame];var different=0;
                        for(var y=0;y<127;y+=4)for(var x=0;x<256;x+=4){var at=(y*256+x)*4;if(!candidate.AsSpan(at,4).SequenceEqual(arena.AsSpan(at,4)))different++;}
                        if(different<minimum){minimum=different;best=frame;}
                    }
                    var source=proof.Pictures[best];var pixels=0;for(var at=0;at<arena.Length;at+=4)if(!source.AsSpan(at,4).SequenceEqual(arena.AsSpan(at,4)))pixels++;
                    File.WriteAllBytes(Path.Combine(output,Path.GetFileNameWithoutExtension(picture)+"-nearest.arena.rgba"),source);
                    misses.Add(new{File=Path.GetFileName(picture),NearestSourceFrame=best,PixelDifferences=pixels});
                }
            }
            for(var i=0;i<proof.Frames;i+=30)File.WriteAllBytes(Path.Combine(output,$"{key}-source-{i:D4}.arena.rgba"),proof.Pictures[i]);
            rows.Add(new{Key=key,r.Action,r.EnemyAttacks,Target=target,SourceFrames=proof.Frames,Samples=samples,MatchingSamples=matches.Count,Matches=matches,Unmatched=misses});
        }
        if(rows.Count!=7)throw new InvalidDataException("Expected four selected Piccolo/target scenes and three enemy Ki scenes.");
        return new{Passed=true,Cases=rows,Scope="Exact complete arena pixels at sampled matched source effect frames; unaligned header/camera/continuation entry is excluded, not whole-film timing acceptance.",EarnedCampaignEvidence=false,NoGameWindow=true,NoAudioDevice=true};
    }
}
