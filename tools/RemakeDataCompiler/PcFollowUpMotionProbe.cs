using System.Text.Json;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeCore.Battle.Damage;
namespace DbzLotss.RemakeDataCompiler;
public static class PcFollowUpMotionProbe
{
    public static void Run(string reference,string output)
    {
        if(File.Exists(output))throw new IOException("Choose a fresh follow-up report.");
        var rom=File.ReadAllBytes(reference);var data=new OriginalEffectData(rom);var graphics=new OriginalBattleGraphics(rom);
        var good=new List<object>();var bad=new List<object>();
        foreach(var player in new[]{0,58})foreach(var enemyId in new[]{21,56})foreach(var air in new[]{false,true})
        foreach(var enemy in new[]{false,true})foreach(var continuation in new[]{1,240})
        {
            if(continuation==240&&enemy)continue;
            try
            {
                var pulse=0;var auxiliary=0;
                var clip=PcPhysicalMotionReference.Build(data,18,air,enemy,3,graphics:graphics,playerIdentity:player,enemyIdentity:enemyId,continuation:continuation,resultOverride:new BattleResultState(continuation,2,100),
                    observeEffects:(frame,m,v,front,body,back)=>{if(m.ReadByte(0x153B)!=0||m.ReadByte(0x153C)!=0)pulse++;if(m.ReadByte(0x1480)<128||m.ReadByte(0x14A0)<128)auxiliary++;});
                good.Add(new{Player=player,Enemy=enemyId,Air=air,EnemyAttacks=enemy,Continuation=continuation,PulseFrames=pulse,AuxiliaryFrames=auxiliary,Motion=clip});
            }
            catch(Exception ex)when(ex is NotSupportedException or InvalidDataException or InvalidOperationException){bad.Add(new{Player=player,Enemy=enemyId,Air=air,EnemyAttacks=enemy,Continuation=continuation,Reason=ex.Message});}
        }
        File.WriteAllText(output,JsonSerializer.Serialize(new{Supported=good,Unresolved=bad,OriginalCpuExecuted=false,RuntimeConnected=false}));
        Console.WriteLine($"Follow-up startup: {good.Count} finished,{bad.Count} unresolved contexts.");
    }
}
