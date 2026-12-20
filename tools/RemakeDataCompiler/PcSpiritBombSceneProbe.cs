using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeGame;
namespace DbzLotss.RemakeDataCompiler;
public static class PcSpiritBombSceneProbe
{
    public static void Run(string rom,string output)
    {
        if(File.Exists(output))throw new IOException("Choose a fresh source scene report.");
        var bytes=File.ReadAllBytes(rom);var source=new OriginalEffectData(bytes);var graphics=new OriginalBattleGraphics(bytes);var rows=new List<object>();
        foreach(var target in new[]{21,47,99,100,102})foreach(var air in new[]{false,true})
        foreach(var effect in new[]{0x59,0x54,0x55})
        {
            var states=new HashSet<int>();var textures=new HashSet<string>();var frames=0;
            try
            {
                var (clip,proof)=PcRaditzSceneReference.BuildSpiritBomb(source,graphics,target,air,0,0,effect,effect==0x59?129:0,new(1,3,100),
                    (pixels,size,depth)=>{using var h=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);h.AppendData(pixels);if(depth is not null)h.AppendData(depth);var key=Convert.ToHexString(h.GetHashAndReset());textures.Add(key);return key;},
                    (frame,m,v,layers)=>{frames=frame+1;states.Add(m.ReadByte(0xC37));});
                rows.Add(new{Target=target,Air=air,Effect=effect,Complete=true,Proof=proof,States=states,Textures=textures.Count,Cues=clip.Motion.Cues,ClipSha256=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(clip)))});
                Console.WriteLine($"Spirit source target{target}/air{air}/effect{effect:X2} completed{proof.Frames}frames.");
            }
            catch(Exception ex)when(ex is NotSupportedException or InvalidDataException or ArgumentException)
            {rows.Add(new{Target=target,Air=air,Effect=effect,Complete=false,Frames=frames,States=states,Reason=ex.Message});Console.WriteLine($"Unresolved Spirit target{target}/air{air}/effect{effect:X2}:{ex.Message}");}
        }
        File.WriteAllText(output,JsonSerializer.Serialize(new{Rows=rows,CpuExecuted=false,NativePlaybackQualified=false,PlayerFilesTouched=false,CampaignComplete=false},new JsonSerializerOptions{WriteIndented=true}));
    }
}
