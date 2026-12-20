using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;
public static class PcProjectileCountQualification
{
    public static void Run(string rom,string pack,string output)
    {
        if(File.Exists(output))throw new IOException("Preserve projectile count qualification.");
        using var content=new PcContent(pack);var bank=content.Data.BattleArtwork!.Skills!;var source=new OriginalEffectData(File.ReadAllBytes(rom));var graphics=source.CreateBattleGraphics();
        var proof=JsonDocument.Parse(File.ReadAllText(pack+".projectiles.json")).RootElement;var images=content.Data.Images.Select(i=>i.Id).ToHashSet(StringComparer.Ordinal);var verified=new HashSet<string>();var layers=new Dictionary<string,string?>();var count=0;var frames=0;
        string Texture(byte[] rgba,int size,byte[]? depth)
        {
            using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);hash.AppendData(rgba);if(depth is not null)hash.AppendData(depth);var id="battle/projectiles/"+Convert.ToHexString(hash.GetHashAndReset());
            if(!images.Contains(id)||verified.Add(id)&&!content.Pixels(id).AsSpan().SequenceEqual(rgba))throw new InvalidDataException("First hit count changes projectile pixels.");return id;
        }
        foreach(var row in proof.GetProperty("Contexts").EnumerateArray().Where(r=>r.GetProperty("Action").GetInt32()==50&&r.GetProperty("Origin").GetInt32()!=0))
        foreach(var initialHits in new[]{1,3,4})
        {
            var expected=bank.Clips[row.GetProperty("Clip").GetInt32()];
            var clip=PcProjectileAnimationReference.Resolve(source,graphics,row.GetProperty("Player").GetInt32(),row.GetProperty("Opponent").GetInt32(),row.GetProperty("Enemy").GetBoolean(),row.GetProperty("Air").GetBoolean(),row.GetProperty("Flags").GetInt32(),row.GetProperty("Result").GetInt32(),50,1,row.GetProperty("Origin").GetInt32(),row.GetProperty("Favorite").GetInt32(),Texture,sharedLayers:layers,originHits:initialHits);
            if(JsonSerializer.Serialize(clip)!=JsonSerializer.Serialize(expected))
            {File.WriteAllText(output+".mismatch.json",JsonSerializer.Serialize(new{InitialHits=initialHits,Context=row.Clone(),Actual=clip,Expected=expected}));throw new InvalidDataException("Projectile origin count requires a distinct native track.");}
            frames+=clip.Motion.Frames.Length;count++;if(count%84==0)Console.WriteLine($"Qualified original projectile hit counts:{count}.");
        }
        File.WriteAllText(output,JsonSerializer.Serialize(new{Passed=true,SourceClipsCompared=count,SourceFrameObservations=frames,DistinctDynamicLayersCompared=layers.Count,OriginalHitCounts=new[]{1,2,3,4},AllFiniteRecordsEqual=true,OriginalCpuExecuted=false,FullCampaignComplete=false},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine($"Projectile origin counts: {count} complete source clips agree ({frames} frame observations).");
    }
}
