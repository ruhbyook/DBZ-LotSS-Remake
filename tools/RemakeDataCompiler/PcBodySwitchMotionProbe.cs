using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeGame;
namespace DbzLotss.RemakeDataCompiler;

// Offline staging observation only. Completing this probe does not qualify
// native playback or replace the already-owned Body Switch gameplay rules.
public static class PcBodySwitchMotionProbe
{
    public static void Run(string rom,string output)
    {
        if(File.Exists(output))throw new IOException("Choose a fresh Body Switch report.");
        var bytes=File.ReadAllBytes(rom);var data=new OriginalEffectData(bytes);var graphics=new OriginalBattleGraphics(bytes);var rows=new List<object>();
        foreach(var owner in new (int Player,int Enemy,bool EnemyActs)[]{(57,49,true),(58,49,true),(66,49,true),(67,49,true),(80,49,true),(49,57,false)})
        foreach(var air in new[]{false,true})foreach(var profile in new (int State,int Hits,int Rank)[]{(0,0,0),(0,1,0),(1,1,2),(1,3,3),(128,0,0)})
        {
            var state=profile.State;var frames=0;var lastPhase=state;var identities=new HashSet<string>();
            var outcome=new BattleResultState(profile.Hits,profile.Rank,0);
            var result=profile.Hits==0?0:1+profile.Rank;
            try
            {
                var clip=PcPhysicalMotionReference.Build(data,0x4D,air,owner.EnemyActs,result,graphics:graphics,skill:true,
                    playerIdentity:owner.Player,enemyIdentity:owner.Enemy,resultOverride:outcome,bodySwitchState:state,
                    playerFavorite:data.ReadByte(0x02B214+owner.Player*14),enemyFavorite:data.ReadByte(0x02B214+owner.Enemy*14),
                    observeEffects:(frame,m,v,front,actors,back)=>{frames=frame+1;lastPhase=m.ReadByte(0x15F1);identities.Add($"{m.ReadByte(0x1420)}/{m.ReadByte(0x1460)}/{m.ReadByte(0x1480)}/{m.ReadByte(0x14A0)}");});
                rows.Add(new{owner.Player,owner.Enemy,owner.EnemyActs,Air=air,State=state,SourceResult=outcome,Complete=true,Frames=frames,FinalPhase=lastPhase,Identities=identities,Cues=clip.Cues,MotionSha256=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(clip)))});
            }
            catch(Exception ex)when(ex is NotSupportedException or InvalidDataException or ArgumentException)
            {rows.Add(new{owner.Player,owner.Enemy,owner.EnemyActs,Air=air,State=state,SourceResult=outcome,Complete=false,Frames=frames,FinalPhase=lastPhase,Identities=identities,Reason=ex.Message});}
        }
        File.WriteAllText(output,JsonSerializer.Serialize(new{Rows=rows,OriginalCpuExecuted=false,RuntimePlaybackQualified=false,GameplayChanged=false,PlayerFilesTouched=false,CampaignComplete=false},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine("Body Switch source staging probe finished; native scene/render/save/PCM qualification remains separate.");
    }
}
