using System.Text.Json;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeCore.Battle.Damage;
namespace DbzLotss.RemakeDataCompiler;
public static class PcProjectileEntryTrace
{
    public static void Run(string rom,string output)
    {
        if(File.Exists(output))throw new IOException("Preserve projectile trace.");var source=new OriginalEffectData(File.ReadAllBytes(rom));var rows=new List<object>();
        foreach(var action in new[]{23,24,50})foreach(var result in new[]{0,1,2,3,4})foreach(var enemy in new[]{false,true})
        {
            var caster=action==50?56:12;var commands=new HashSet<(int Cursor,int Id,int Operand)>();
            var clip=PcPhysicalMotionReference.Build(source,action+31,false,enemy,result,skill:true,playerIdentity:enemy?0:caster,enemyIdentity:enemy?caster:21,resultOverride:new BattleResultState(result==0?0:2,result==0?0:result-1,100),
                observeActorUpdate:(frame,slot,tick)=>
                {
                    foreach(var t in tick.Script.Effect?.Trace??[])if(t.CommandId is 0x36 or 0x3C or 0x4A or 0x4B or 0x66 or 0x79 or 0x83)
                        commands.Add((t.AbsoluteCommandCursor,t.CommandId,source.ReadByte(0x1E0000+t.AbsoluteCommandCursor+1)));
                });
            rows.Add(new{Action=action,Result=result,Enemy=enemy,Frames=clip.Frames.Length,Conditions=commands.OrderBy(c=>c.Cursor).Select(c=>new{c.Cursor,c.Id,c.Operand})});
        }
        File.WriteAllText(output,JsonSerializer.Serialize(new{OriginalCpuExecuted=false,Cases=rows},new JsonSerializerOptions{WriteIndented=true}));Console.WriteLine("Traced30 initial projectile streams without CPU/window/audio.");
    }
}
