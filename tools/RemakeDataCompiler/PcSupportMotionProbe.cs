using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeGame;
namespace DbzLotss.RemakeDataCompiler;
public static class PcSupportMotionProbe
{
    public static void Run(string rom,string output,bool allTargets=false)
    {
        if(File.Exists(output))throw new IOException("Choose a fresh support report.");
        var bytes=File.ReadAllBytes(rom);var source=new OriginalEffectData(bytes);var graphics=new OriginalBattleGraphics(bytes);var rows=new List<object>();
        foreach(var actor in new[]{9,83})foreach(var target in actor==9?new[]{2}:allTargets?Enumerable.Range(0,105).ToArray():new[]{2,4,15,16,18,21,40,50})
        foreach(var air in new[]{false,true})foreach(var stage in target==2?new[]{0,1,2}:new[]{0})foreach(var result in allTargets?new[]{0,1,2,3,4}:new[]{0,1,4})
        {
            var frames=0;var aux=0;var palettes=new HashSet<int>();var layers=new HashSet<int>();
            try
            {
                var clip=PcPhysicalMotionReference.Build(source,actor==9?0x5C:0x6B,air,false,result,graphics:graphics,playerIdentity:actor,enemyIdentity:target,presentationCounter:stage,supportActor:actor,
                    observeEffects:(frame,m,v,front,body,back)=>{frames=frame+1;if(m.ReadByte(0x1480)<128||m.ReadByte(0x14A0)<128)aux++;layers.Add(m.ReadByte(0xB0));palettes.Add(m.ReadByte(0x153B));});
                rows.Add(new{actor,target,air,stage,result,Complete=true,Frames=clip.Frames.Length,Cues=clip.Cues,AuxiliaryFrames=aux,Layers=layers,PaletteControls=palettes,MotionSha256=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(clip)))});
            }
            catch(Exception ex)when(ex is NotSupportedException or InvalidDataException or ArgumentException)
            {rows.Add(new{actor,target,air,stage,result,Complete=false,Frames=frames,AuxiliaryFrames=aux,Layers=layers,PaletteControls=palettes,Reason=ex.Message});}
        }
        File.WriteAllText(output,JsonSerializer.Serialize(new{Rows=rows,RuntimeImplemented=false,OriginalCpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine("Support source probe complete; native data/playback qualification remains separate.");
    }
}
