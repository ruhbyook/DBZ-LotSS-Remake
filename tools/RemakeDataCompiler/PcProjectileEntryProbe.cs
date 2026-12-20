using System.Text.Json;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeCore.Battle.Damage;
namespace DbzLotss.RemakeDataCompiler;
public static class PcProjectileEntryProbe
{
    public static void Run(string rom,string pack,string output)
    {
        if(File.Exists(output))throw new IOException("Choose a fresh projectile report.");
        using var content=new PcContent(pack);var d=content.Data;var art=d.BattleArtwork!;
        var source=new OriginalEffectData(File.ReadAllBytes(rom));var graphics=source.CreateBattleGraphics();
        var owners=new HashSet<(int Actor,int Action)>();
        foreach(var actor in d.Actors.Where(a=>(art.LargeActors[a.Id]&128)==0))foreach(var slot in actor.Skills.Where(s=>s.Selector!=255))for(byte attack=0;attack<9;attack++)
        {var action=d.ResolveAction(actor.Id,slot.Slot,attack).ActionId;if(action is 23 or 24 or 50)owners.Add((actor.Id,action));}
        var cases=new List<object>();var failed=new List<object>();
        foreach(var owner in owners.OrderBy(o=>o.Actor).ThenBy(o=>o.Action))foreach(var enemy in new[]{false,true})foreach(var air in new[]{false,true})foreach(var result in new[]{0,1,2,3,4})
        {
            var effect=owner.Action==23?0x57:owner.Action==24?0x5D:0x58;
            try
            {
                var textures=0;var rasters=0;
                var resolved=PcProjectileAnimationReference.Resolve(source,graphics,enemy?0:owner.Actor,enemy?owner.Actor:21,enemy,air,0,result,owner.Action,2,0,0,
                    (rgba,size,depth)=>{textures++;return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(rgba));},(frame,rgba)=>rasters++,sample:frame=>frame%128==0,firstShot:true);
                cases.Add(new{owner.Actor,owner.Action,Enemy=enemy,Air=air,Result=result,Frames=resolved.Motion.Frames.Length,Cues=resolved.Motion.Cues,Textures=textures,Rasters=rasters});
                Console.WriteLine($"Projectile entry {owner.Actor}/{owner.Action}/{enemy}/{air}/{result}: {resolved.Motion.Frames.Length} frames.");
            }
            catch(Exception ex) when(ex is NotSupportedException or InvalidDataException or ArgumentException){failed.Add(new{owner.Actor,owner.Action,Enemy=enemy,Air=air,Result=result,Reason=ex.Message});}
        }
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);
        File.WriteAllText(output,JsonSerializer.Serialize(new{Passed=failed.Count==0,Owners=owners.Select(o=>new{o.Actor,o.Action}),Cases=cases,Failed=failed,OriginalCpuExecuted=false,RuntimeConnected=false},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine($"Projectile entry: {cases.Count} complete, {failed.Count} unresolved; no CPU/window/audio device.");
    }
}
