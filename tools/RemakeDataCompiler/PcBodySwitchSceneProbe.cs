using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeGame;
namespace DbzLotss.RemakeDataCompiler;

public static class PcBodySwitchSceneProbe
{
    public static void Run(string rom,string output)
    {
        if(File.Exists(output))throw new IOException("Choose a fresh resolved Body Switch report.");
        var bytes=File.ReadAllBytes(rom);var data=new OriginalEffectData(bytes);var graphics=new OriginalBattleGraphics(bytes);var rows=new List<object>();
        foreach(var owner in new (int Player,int Enemy,bool EnemyActs)[]{(57,49,true),(58,49,true),(66,49,true),(67,49,true),(71,49,true),(72,49,true),(73,49,true),(80,49,true),(49,57,false)})
        foreach(var air in new[]{false,true})foreach(var p in new (int State,int Hits,int Rank)[]{(0,0,0),(0,1,0),(1,1,2),(1,3,3),(128,0,0)})
        {
            var textures=new HashSet<string>();var frames=0;var states=new HashSet<string>();
            string Texture(byte[] pixels,int size,byte[]? depth)
            {using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);hash.AppendData(pixels);if(depth is not null)hash.AppendData(depth);var id=Convert.ToHexString(hash.GetHashAndReset());textures.Add(id);return id;}
            try
            {
                var (clip,proof)=PcRaditzSceneReference.BuildBodySwitch(data,graphics,owner.Player,owner.Enemy,owner.EnemyActs,air,0,p.State,new BattleResultState(p.Hits,p.Rank,0),Texture,
                    observe:(frame,m,v,layers)=>{frames=frame+1;states.Add($"{m.ReadByte(0x1420)}/{m.ReadByte(0x1460)}/{m.ReadByte(0x1480)}/{m.ReadByte(0x14A0)}");});
                rows.Add(new{owner.Player,owner.Enemy,owner.EnemyActs,Air=air,Profile=new{p.State,p.Hits,p.Rank},Complete=true,Proof=proof,Textures=textures.Count,Identities=states,ClipSha256=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(clip))),Cues=clip.Motion.Cues});
            }
            catch(Exception ex)when(ex is NotSupportedException or InvalidDataException or ArgumentException)
            {rows.Add(new{owner.Player,owner.Enemy,owner.EnemyActs,Air=air,Profile=new{p.State,p.Hits,p.Rank},Complete=false,Frames=frames,Identities=states,Reason=ex.Message});}
        }
        File.WriteAllText(output,JsonSerializer.Serialize(new{Rows=rows,OriginalCpuExecuted=false,NativePlaybackQualified=false,PlayerFilesTouched=false,CampaignComplete=false},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine("Resolved Body Switch scenes recorded; native owner/assets/save/sound qualification remains separate.");
    }
}
