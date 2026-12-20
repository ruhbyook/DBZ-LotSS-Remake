using System.Text.Json;
using System.Security.Cryptography;
using DbzLotss.RemakeGame;
namespace DbzLotss.RemakeDataCompiler;
public static class PcSuperSaiyanProbe
{
    public static void Run(string reference,string destination)
    {
        if(Directory.Exists(destination))throw new IOException("Choose a new probe directory.");Directory.CreateDirectory(destination);
        var rom=File.ReadAllBytes(reference);var source=new OriginalEffectData(rom);var graphics=new OriginalBattleGraphics(rom);var rows=new List<object>();
        foreach(var player in new[]{57,58,0})
        {
            var textures=new Dictionary<string,byte[]>();var forms=new HashSet<int>();var hashes=new List<string>();
            string Texture(byte[] rgba,int size,byte[]? depth){var id=Convert.ToHexString(SHA256.HashData(rgba.Concat(depth??[]).ToArray()));textures.TryAdd(id,rgba);return id;}
            var (clip,proof)=PcRaditzSceneReference.BuildSuperSaiyan(source,graphics,player,56,false,1,Texture,(frame,m,v,layers)=>
            {
                forms.Add(m.ReadByte(0x1420));var pixels=layers.Reference(m,v,actors:true,fill:layers.Flashed||layers.TerrainMask(m)==0);hashes.Add(Convert.ToHexString(SHA256.HashData(pixels)));
                if(frame%90==0)File.WriteAllBytes(Path.Combine(destination,$"{player}-{frame}.rgba"),pixels);
            });
            var clipHash=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(clip)));rows.Add(new{Player=player,Proof=proof,ClipSha256=clipHash,Forms=forms.Order(),Cues=clip.Motion.Cues,Textures=textures.Count,FrameHashes=hashes});
            Console.WriteLine($"Super Saiyan{player}:{clip.Motion.Frames.Length} frames,forms[{string.Join(',',forms)}],{clip.Motion.Cues.Length} cues");
        }
        File.WriteAllText(Path.Combine(destination,"probe.json"),JsonSerializer.Serialize(new{ProbeCompleted=true,Rows=rows,OriginalCpuExecuted=false,RuntimeQualified=false},new JsonSerializerOptions{WriteIndented=true}));
    }
}
