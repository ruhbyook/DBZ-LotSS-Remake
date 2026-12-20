using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeGame;
namespace DbzLotss.RemakeDataCompiler;
public static class PcBodySwitchInvariantProbe
{
    public static void Run(string rom,string output)
    {
        if(File.Exists(output))throw new IOException("Choose a fresh Body Switch invariant report.");
        var bytes=File.ReadAllBytes(rom);var source=new OriginalEffectData(bytes);var graphics=new OriginalBattleGraphics(bytes);var rows=new List<object>();
        string Texture(byte[] pixels,int size,byte[]? depth){using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);hash.AppendData(pixels);if(depth is not null)hash.AppendData(depth);return Convert.ToHexString(hash.GetHashAndReset());}
        string Capture(bool enemy,int hits,int damage,int? favorite=null)
        {
            var (clip,_)=PcRaditzSceneReference.BuildBodySwitch(source,graphics,enemy?57:49,enemy?49:57,enemy,false,0,1,new BattleResultState(hits,3,damage),Texture,playerFavorite:favorite,enemyFavorite:favorite);
            return Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(clip)));
        }
        foreach(var enemy in new[]{false,true})
        {
            var baseline=Capture(enemy,1,0);
            foreach(var hits in new[]{1,3,16,255})foreach(var damage in new[]{0,1,65535,0xFFFFFF})
            {var hash=Capture(enemy,hits,damage);rows.Add(new{Enemy=enemy,Hits=hits,Damage=damage,Favorite=(int?)null,Equivalent=hash==baseline,Hash=hash});}
            foreach(var favorite in new[]{0,1,4,6,7})
            {var hash=Capture(enemy,1,0,favorite);rows.Add(new{Enemy=enemy,Hits=1,Damage=0,Favorite=(int?)favorite,Equivalent=hash==baseline,Hash=hash});}
        }
        File.WriteAllText(output,JsonSerializer.Serialize(new{Rows=rows,OriginalCpuExecuted=false,NativePlaybackQualified=false,PlayerFilesTouched=false},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine("Body Switch hit/damage/affinity full-scene invariants observed; inspect equivalence before selecting native keys.");
    }
}
