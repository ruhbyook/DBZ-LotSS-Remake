using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;

// Offline exploration of actual giant-to-normal identity ownership. No player
// metadata is attached until complete finite media and native checks pass.
public static class PcGiantDiscProbe
{
    public static void Run(string rom,string output,bool repairZeroRankWait=false)
    {
        if(File.Exists(output))throw new IOException("Choose a fresh giant-disc probe.");
        var source=new OriginalEffectData(File.ReadAllBytes(rom));var graphics=source.CreateBattleGraphics();
        var cases=new List<object>();var failed=new List<object>();
        foreach(var giant in new[]{16,17,77})foreach(var enemy in new[]{false,true})foreach(var air in new[]{false,true})
        foreach(var result in new[]{0,1,2,3,4})foreach(var hits in result==0?new[]{0}:result==1&&repairZeroRankWait?new[]{1,2,3,4}:new[]{2})foreach(var returning in result==0?new[]{false}:new[]{false,true})
        {
            object? last=null;
            try
            {
                var recoveries=new List<int>();var frames=0;var normals=0;var giants=0;var textures=new HashSet<string>();
                var (clip,proof)=PcRaditzSceneReference.BuildGiantDisc(source,graphics,giant,enemy,air,0,hits,result==0?0:result-1,returning,
                    (pixels,size,depth)=>{var key=Convert.ToHexString(SHA256.HashData(pixels));textures.Add(key);return key;},
                    (frame,m,v,layers)=>{frames++;last=new{Frame=frame,LeftCursor=m.ReadWord(0x1435),RightCursor=m.ReadWord(0x1475),LeftSubstate=m.ReadByte(0x1433),RightSubstate=m.ReadByte(0x1473),ImpactTier=m.ReadByte(0x1540),ImpactHandler=source.ReadWord(0x05E117+m.ReadByte(0x1540)*2),ImpactLane=m.ReadByte(0x1541),ImpactPhase=m.ReadByte(0x1546),ImpactState=m.ReadByte(0x1548),LeftReady=m.ReadByte(0xB8),Sync=m.ReadByte(0xB9)};var id=m.ReadByte(enemy?0x1420:0x1460);if(id==giant)giants++;else if(id==PcGiantForms.NormalIdentity(giant))normals++;},repairZeroRankWait:repairZeroRankWait,observeRecovery:frame=>recoveries.Add(frame));
                if(repairZeroRankWait&&recoveries.Count!=(result==1?1:0))throw new InvalidDataException("Giant zero-rank cleanup was not owned exactly once.");
                if(clip.Motion.Frames.Length!=frames||(result==0?normals!=0:normals==0)||returning&&giants!=0)throw new InvalidDataException("Giant disc identity observations differ from the resolved stage.");
                cases.Add(new{Giant=giant,Enemy=enemy,Air=air,Result=result,Hits=hits,Returning=returning,Recoveries=recoveries,ClipSha256=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(clip))),Frames=frames,GiantFrames=giants,NormalFrames=normals,Textures=textures.Count,Proof=proof});
            }
            catch(Exception e)when(e is InvalidDataException or NotSupportedException or ArgumentException){failed.Add(new{Giant=giant,Enemy=enemy,Air=air,Result=result,Returning=returning,Reason=e.Message,Last=last});}
            Console.WriteLine($"Giant disc {giant}/{enemy}/{air}/{result}/{returning}: complete{cases.Count}, unresolved{failed.Count}.");
        }
        File.WriteAllText(output,JsonSerializer.Serialize(new{Passed=failed.Count==0,Cases=cases,Failed=failed,PcZeroRankWaitCorrection=repairZeroRankWait,OriginalCpuExecuted=false,RuntimeConnected=false,FullCampaignComplete=false},new JsonSerializerOptions{WriteIndented=true}));
        if(failed.Count!=0)throw new InvalidDataException($"Unresolved giant-disc entries:{failed.Count}.");
    }
}
