using System.Text.Json;
using System.Security.Cryptography;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeCore.Content.Effects;
namespace DbzLotss.RemakeDataCompiler;

public static class PcTransformationProbe
{
    public static void Run(string reference,string report)
    {
        var bytes=File.ReadAllBytes(reference);var source=new OriginalEffectData(bytes);var graphics=new OriginalBattleGraphics(bytes);var rows=new List<object>();
        foreach(var form in new[]{53,55})foreach(var player in new[]{0,9,67})
        {
            var visible=0;var left=new HashSet<int>();var right=new HashSet<int>();var pixels=new Dictionary<string,byte[]>();
            string Texture(byte[] rgba,int size,byte[]? depth){var key=Convert.ToHexString(SHA256.HashData(rgba.Concat(depth??[]).ToArray()));pixels.TryAdd(key,rgba);return key;}
            var (clip,proof)=PcRaditzSceneReference.BuildTransformation(source,graphics,player,form,Texture,(frame,m,v,layers)=>{left.Add(m.ReadByte(0x1420));right.Add(m.ReadByte(0x1460));if((m.ReadByte(0x1421)&128)==0)visible++;});
            rows.Add(new{Player=player,Form=form,Flags=1,Proof=proof,ClipSha256=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(clip))),VisiblePlayerFrames=visible,LeftForms=left.Order(),RightForms=right.Order(),Cues=clip.Motion.Cues,Textures=pixels.Count});
            Console.WriteLine($"Transformation{form},player{player}:{clip.Motion.Frames.Length} frames,left[{string.Join(',',left)}],right[{string.Join(',',right)}]");
        }
        File.WriteAllText(report,JsonSerializer.Serialize(new{ProbeCompleted=true,Rows=rows,OriginalCpuExecuted=false,RuntimeQualified=false},new JsonSerializerOptions{WriteIndented=true}));
    }
}
