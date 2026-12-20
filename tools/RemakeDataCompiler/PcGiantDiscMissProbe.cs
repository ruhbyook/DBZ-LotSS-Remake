using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeCore.Content.Effects;
namespace DbzLotss.RemakeDataCompiler;
public static class PcGiantDiscMissProbe
{
    public static void Run(string rom,string output)
    {
        if(File.Exists(output))throw new IOException("Choose a fresh missed giant-disc report.");
        var source=new OriginalEffectData(File.ReadAllBytes(rom));var graphics=source.CreateBattleGraphics();var cases=new List<object>();var failed=new List<object>();
        foreach(var giant in new[]{16,17,77})foreach(var enemy in new[]{false,true})foreach(var air in new[]{false,true})foreach(var favorite in new[]{0,6})foreach(var rank in new[]{0,1,2,3})
        {
            try
            {
                EffectVmMemory? last=null;var giantFrames=0;var normalFrames=0;var recoveries=new List<int>();
                var (clip,proof)=PcRaditzSceneReference.BuildGiantDisc(source,graphics,giant,enemy,air,0,0,rank,true,
                    (pixels,size,depth)=>Convert.ToHexString(SHA256.HashData(pixels)),
                    (frame,m,v,layers)=>{last=m;var id=m.ReadByte(enemy?0x1420:0x1460);if(id==giant)giantFrames++;else if(id==PcGiantForms.NormalIdentity(giant))normalFrames++;},
                    repairZeroRankWait:true,observeRecovery:frame=>recoveries.Add(frame),favorite:favorite);
                var at=enemy?0x1400:0x1440;
                if(last is null||last.ReadByte(at+1)!=giant||last.ReadByte(at+0x20)!=PcGiantForms.NormalIdentity(giant)||giantFrames==0||normalFrames==0||recoveries.Count!=(rank==0?1:0))
                    throw new InvalidDataException("Missed first disc did not retain its giant into the real returning restoration.");
                var before=last.ReadWord(at+3);var message=new OriginalBattleResultApplication(source,last).Apply();
                if(message!=0x40||last.ReadByte(at+1)!=PcGiantForms.NormalIdentity(giant)||last.ReadLong(at+7)!=2000||last.ReadWord(at+3)!=before||last.ReadWord(0x1527)!=0)
                    throw new InvalidDataException("Return after a missed giant disc must restore before HP damage.");
                cases.Add(new{Giant=giant,Enemy=enemy,Air=air,Favorite=favorite,Rank=rank,Frames=clip.Motion.Frames.Length,GiantFrames=giantFrames,NormalFrames=normalFrames,Recoveries=recoveries,RestoredIdentity=last.ReadByte(at+1),HpBefore=before,HpAfter=last.ReadWord(at+3),Message=message,Proof=proof});
            }
            catch(Exception e)when(e is InvalidDataException or NotSupportedException or ArgumentException){failed.Add(new{Giant=giant,Enemy=enemy,Air=air,Favorite=favorite,Rank=rank,Reason=e.Message});}
            Console.WriteLine($"Missed giant origin {giant}/{enemy}/{air}/{favorite}/{rank}: complete{cases.Count}, unresolved{failed.Count}.");
        }
        File.WriteAllText(output,JsonSerializer.Serialize(new{Passed=failed.Count==0,Cases=cases,Failed=failed,PcZeroRankWaitCorrection=true,OriginalCpuExecuted=false,RuntimeConnected=false,FullCampaignComplete=false},new JsonSerializerOptions{WriteIndented=true}));
        if(failed.Count!=0)throw new InvalidDataException($"Unresolved missed giant origins:{failed.Count}.");
    }
}
