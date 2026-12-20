using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeGame;
namespace DbzLotss.RemakeDataCompiler;
public static class PcSpiritBombSceneInvariantProbe
{
    public static void Run(string rom,string output)
    {
        if(File.Exists(output))throw new IOException("Choose a fresh Spirit invariant report.");
        var bytes=File.ReadAllBytes(rom);var source=new OriginalEffectData(bytes);var graphics=new OriginalBattleGraphics(bytes);var checks=0;var rows=new List<object>();
        string Texture(byte[] pixels,int size,byte[]? depth){using var h=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);h.AppendData(pixels);if(depth is not null)h.AppendData(depth);return Convert.ToHexString(h.GetHashAndReset());}
        foreach(var target in new[]{0,21,47,99,100,102})foreach(var favorite in new[]{0,6})
        {
            string? expected=null;
            foreach(var state in new[]{129,130,133})foreach(var result in new[]{0,4})
            {
                var (clip,proof)=PcRaditzSceneReference.BuildSpiritBomb(source,graphics,target,false,0,favorite,0x59,state,new(result==0?0:1,result==0?0:3,100),Texture);
                var hash=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(clip)));expected??=hash;
                if(hash!=expected)throw new InvalidDataException($"Gathering scene depends on charge/outcome:{target}/{favorite}/{state}/{result}");checks++;
            }
            rows.Add(new{Target=target,Favorite=favorite,GatherHash=expected});
        }
        File.WriteAllText(output,JsonSerializer.Serialize(new{Passed=true,Checks=checks,Rows=rows,CpuExecuted=false,NativePlaybackQualified=false,CampaignComplete=false}));Console.WriteLine($"Spirit gathering:{checks} full-scene charge/outcome invariants pass.");
    }
}
