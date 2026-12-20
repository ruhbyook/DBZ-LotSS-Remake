using System.Text.Json;
using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeGame;
namespace DbzLotss.RemakeDataCompiler;
// Offline source observation of the original grab/held-beam display paths.
// No presentation is qualified merely by this diagnostic finishing.
public static class PcRaditzMotionProbe
{
    public static void Run(string rom,string output)
    {
        if(File.Exists(output))throw new IOException("Choose a fresh Raditz motion report.");
        var bytes=File.ReadAllBytes(rom);var source=new OriginalEffectData(bytes);var graphics=new OriginalBattleGraphics(bytes);var rows=new List<object>();
        // A394 forces the held beam to three hits/rank three/FFFF damage;
        // ordinary resultKey4 alone would incorrectly supply only one hit.
        // 9D:8FB4 is60, so the subsequent action flags do not force one hit.
        foreach(var (actor,action,staged,result,favorite) in new[]{(0,60,1,0,0),(0,60,1,1,0),(0,60,1,4,0),(0,60,2,4,0),(1,9,0,4,0),(1,9,2,4,0),(1,9,2,4,6)})
        {
            var outcome=action==9&&staged==2?new BattleResultState(3,3,65535):new BattleResultState(result==0?0:1,result==0?0:result-1,100);
            var auxiliary=0;var hidden=0;var frames=0;var ids=new HashSet<string>();var ranges=new List<object>();var intervals=new List<object>();
            try
            {
                var clip=PcPhysicalMotionReference.Build(source,action+31,false,false,result,graphics:graphics,skill:true,playerIdentity:actor,enemyIdentity:2,presentationCounter:staged,playerFavorite:favorite,resultOverride:outcome,
                    observeActorSprites:(frame,lane,first,last)=>{if(lane==4&&last>first){auxiliary++;if(ranges.Count<16)ranges.Add(new{frame,lane,first,last});}},
                    observeEffects:(frame,m,v,front,body,back)=>
                    {
                        frames=frame+1;var id=m.ReadByte(0x1420)+"/"+m.ReadByte(0x1460)+"/"+m.ReadByte(0x1480)+"/"+m.ReadByte(0x14A0);ids.Add(id);
                        if(m.ReadByte(0x1420)>=128)hidden++;
                        if(frame%60==0)intervals.Add(new{frame,id,stage=m.ReadByte(0x14E8),ready=m.ReadByte(0xB8),leftPose=m.ReadByte(0x1421),rightPose=m.ReadByte(0x1461),auxPose=m.ReadByte(0x1481),auxX=m.ReadWord(0x1484),auxY=m.ReadWord(0x1486),front,body,back});
                    });
                rows.Add(new{actor,action,staged,result,favorite,SourceResult=outcome,Complete=true,Frames=clip.Frames.Length,Cues=clip.Cues,AuxiliaryFrames=auxiliary,HiddenActiveFrames=hidden,Identities=ids,FirstAuxiliaryRanges=ranges,Intervals=intervals});
            }
            catch(Exception ex)when(ex is NotSupportedException or InvalidDataException or ArgumentException)
            {rows.Add(new{actor,action,staged,result,favorite,SourceResult=outcome,Complete=false,FramesObserved=frames,AuxiliaryFrames=auxiliary,HiddenActiveFrames=hidden,Identities=ids,FirstAuxiliaryRanges=ranges,Intervals=intervals,Reason=ex.Message});}
        }
        File.WriteAllText(output,JsonSerializer.Serialize(new{Rows=rows,RuntimeImplemented=false,FullRaditzPresentationAccepted=false,CpuExecuted=false,PlayerFilesTouched=false},new JsonSerializerOptions{WriteIndented=true}));Console.WriteLine("Raditz source diagnostics written; runtime staging remains unqualified.");
    }
}
