using System.Text.Json;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeCore.Battle.Damage;
namespace DbzLotss.RemakeDataCompiler;
public static class PcProjectileMotionProbe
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
        foreach(var owner in owners.OrderBy(o=>o.Actor).ThenBy(o=>o.Action))foreach(var enemy in new[]{false,true})foreach(var air in new[]{false,true})
        {
            var effect=owner.Action==23?0x57:owner.Action==24?0x5D:0x58;
            try
            {
                var boundary=0;var boundaryState="";
                var clip=PcPhysicalMotionReference.Build(source,effect,air,enemy,4,graphics:graphics,skill:true,playerIdentity:enemy?0:owner.Actor,enemyIdentity:enemy?owner.Actor:21,
                    resultOverride:new(1,3,100),projectileOrigin:owner.Action==50?new(1,3,100):new(0,0,100),observeProjectileBoundary:(before,after)=>
                    {
                        foreach(var address in new[]{0x1424,0x1426,0x1464,0x1466,0x33,0x35,0x17DF,0x17E1})
                            if(before[address]!=after[address]||before[address+1]!=after[address+1])throw new InvalidDataException("Projectile restart changed retained geometry.");
                        boundaryState=JsonSerializer.Serialize(new{Left=after[0x1420],Right=after[0x1460],Ready=after[0xB8],Mode=after[0x14C2],Effect=after[0xB7]});boundary++;
                    });
                if(boundary!=1)throw new InvalidDataException("Missing projectile handoff.");
                var textures=0;var rasters=0;
                var resolved=PcProjectileAnimationReference.Resolve(source,graphics,enemy?0:owner.Actor,enemy?owner.Actor:21,enemy,air,0,4,owner.Action,1,owner.Action==50?4:0,0,
                    (rgba,size,depth)=>{textures++;return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(rgba));},(frame,rgba)=>rasters++);
                if(JsonSerializer.Serialize(resolved.Motion)!=JsonSerializer.Serialize(clip))throw new InvalidDataException("Observer changes projectile motion.");
                cases.Add(new{owner.Actor,owner.Action,Enemy=enemy,Air=air,Frames=clip.Frames.Length,Cues=clip.Cues,First=clip.Frames[0],Boundary=boundaryState,Textures=textures,Rasters=rasters});
                Console.WriteLine($"Projectile {owner.Actor}/{owner.Action}/{enemy}/{air}: {clip.Frames.Length} frames.");
            }
            catch(Exception ex) when(ex is NotSupportedException or InvalidDataException or ArgumentException){failed.Add(new{owner.Actor,owner.Action,Enemy=enemy,Air=air,Reason=ex.Message});}
        }
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);
        File.WriteAllText(output,JsonSerializer.Serialize(new{Passed=failed.Count==0,Owners=owners.Select(o=>new{o.Actor,o.Action}),Cases=cases,Failed=failed,OriginalCpuExecuted=false,RuntimeConnected=false},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine($"Projectile handoff: {cases.Count} complete, {failed.Count} unresolved; no CPU/window/audio device.");
    }
}
