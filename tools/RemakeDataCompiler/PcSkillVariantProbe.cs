using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;
public static class PcSkillVariantProbe
{
    public static void Run(string rom,string content,string output)
    {
        if(File.Exists(output))throw new IOException("Choose a fresh variant report.");using var pack=new PcContent(content);var data=new OriginalEffectData(File.ReadAllBytes(rom));var graphics=new OriginalBattleGraphics(File.ReadAllBytes(rom));var rows=new List<object>();var rejected=new List<object>();
        foreach(var (actor,action) in new[]{(0,5),(1,9),(9,17),(15,29),(54,10),(56,10)})foreach(var enemy in new[]{false,true})foreach(var result in new[]{0,2,4})foreach(var recipient in new[]{0,1,2,9,14,15,21,40,46,50,57})foreach(var favorite in new[]{0,6})
        {
            var pid=enemy?recipient:actor;var eid=enemy?actor:recipient;var pulse=0;var aux=0;var leftHidden=0;var rightHidden=0;var ids=new HashSet<string>();
            try
            {
                var clip=PcPhysicalMotionReference.Build(data,action+31,false,enemy,result,graphics:graphics,skill:true,playerIdentity:pid,enemyIdentity:eid,playerFavorite:enemy?0:favorite,enemyFavorite:enemy?favorite:0,
                    observeEffects:(frame,m,v,front,body,back)=>{if(m.ReadByte(0x153B)!=0||m.ReadByte(0x153C)!=0)pulse++;if(m.ReadByte(0x1480)<128||m.ReadByte(0x14A0)<128)aux++;var left=m.ReadByte(0x1420);var right=m.ReadByte(0x1460);if(left>=128)leftHidden++;if(right>=128)rightHidden++;if(left!=pid||right!=eid)ids.Add(left+"/"+right);});
                string Hash(object x)=>Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(x)));
                var targetGate=(pack.Data.BattleArtwork!.LargeActors[recipient]&128)==0&&pack.Data.BattleArtwork.Poses!.Families[recipient] is 0 or 1 or 4 or 10 or 26 or 27;
                rows.Add(new{actor,action,enemy,result,recipient,favorite,targetGate,frames=clip.Frames.Length,geometry=Hash(clip.Frames),cues=Hash(clip.Cues),pulse,aux,leftHidden,rightHidden,identities=ids.Order()});
            }
            catch(Exception ex)when(ex is NotSupportedException or InvalidDataException or ArgumentException){rejected.Add(new{actor,action,enemy,result,recipient,favorite,reason=ex.Message});}
        }
        File.WriteAllText(output,JsonSerializer.Serialize(new{Passed=rejected.Count==0,Rows=rows,Unresolved=rejected,CpuExecuted=false,FullGameComplete=false},new JsonSerializerOptions{WriteIndented=true}));Console.WriteLine($"Source skill variants: {rows.Count} completed/{rejected.Count} explicit exceptions; native context design remains unqualified until comparisons pass.");
    }
}
