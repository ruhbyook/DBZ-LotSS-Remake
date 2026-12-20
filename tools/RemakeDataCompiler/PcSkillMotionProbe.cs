using System.Text.Json;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;
public static class PcSkillMotionProbe
{
    public static void Run(string rom,string content,string output,int[]? actions=null)
    {
        if(File.Exists(output))throw new IOException("Choose a fresh skill report.");
        using var pack=new PcContent(content);var data=pack.Data;var source=new OriginalEffectData(File.ReadAllBytes(rom));var graphics=new OriginalBattleGraphics(File.ReadAllBytes(rom));
        var available=new List<(int Actor,int Action)>();
        foreach(var actor in data.Actors.Where(a=>(data.BattleArtwork!.LargeActors[a.Id]&128)==0))foreach(var slot in actor.Skills.Where(s=>s.Selector!=255))for(byte rank=0;rank<9;rank++)
        {
            var action=data.ResolveAction(actor.Id,slot.Slot,rank).ActionId;if(action is >0 and <=64&&!available.Contains((actor.Id,action)))available.Add((actor.Id,action));
        }
        var good=new List<object>();var bad=new List<object>();var profiles=new List<object>();
        foreach(var action in available.Select(p=>p.Action).Distinct().Where(a=>actions is null||actions.Contains(a)).Order())
        {
            var actor=available.First(p=>p.Action==action).Actor;
            foreach(var enemy in new[]{false,true})foreach(var result in new[]{0,1,4})
            {
                try
                {
                    var pulse=0;var flash=0;var aux=0;var ports=new HashSet<int>();var identities=new HashSet<int>();var masks=new HashSet<int>();var near=false;var far=false;
                    var clip=PcPhysicalMotionReference.Build(source,action+31,false,enemy,result,graphics:graphics,playerIdentity:enemy?0:actor,enemyIdentity:enemy?actor:21,skill:true,
                        observeEffects:(frame,m,v,front,body,back)=>{if(m.ReadByte(0x153B)!=0||m.ReadByte(0x153C)!=0)pulse++;if(m.ReadByte(0x153D)!=0)flash++;if(m.ReadByte(0x1480)<128||m.ReadByte(0x14A0)<128)aux++;identities.Add(m.ReadByte(0x1420));identities.Add(m.ReadByte(0x1460));near|=m.ReadByte(0x1507)!=0;far|=m.ReadByte(0x1517)!=0;},
                        observeWrites:(frame,writes)=>{foreach(var w in writes)ports.Add(w.Register);},observeDisplay:(frame,lane,d)=>{if(d.Fade.Mask is{} mask)masks.Add(mask);});
                    profiles.Add(new{actor,action,enemy,result,pulse,flash,aux,near,far,identities=identities.Order(),ports=ports.Order().Select(p=>p.ToString("X4")),masks=masks.Order()});
                    good.Add(new{actor,action,name=data.Actions.Single(a=>a.Id==action).Name,enemy,result,frames=clip.Frames.Length,cues=clip.Cues.Length});
                }
                catch(Exception ex)when(ex is NotSupportedException or InvalidDataException or InvalidOperationException or ArgumentException){bad.Add(new{actor,action,name=data.Actions.Single(a=>a.Id==action).Name,enemy,result,reason=ex.Message});}
            }
        }
        File.WriteAllText(output,JsonSerializer.Serialize(new{SourceActorActions=available.Select(p=>new{p.Actor,p.Action}),Profiles=profiles,Supported=good,Unresolved=bad,CpuExecuted=false,FullSkillsComplete=false},new JsonSerializerOptions{WriteIndented=true}));Console.WriteLine($"Original skill entry probe:{good.Count} finished/{bad.Count} explicit unresolved contexts. No CPU,window or audio.");
    }
}
