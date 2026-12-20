using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;
public static class PcBattleSoundReference
{
    public static (int Frame,int Command)[] Dispatch(OriginalEffectData data,PcMotionCue[] cues,byte[] echoes)
    {
        var m=new EffectVmMemory(new byte[0x20000]);var services=new OriginalFrameServices(data,m);var writes=new List<(int,int)>();var index=0;
        for(var frame=0;frame<echoes.Length;frame++)
        {
            while(index<cues.Length&&cues[index].Frame==frame)OriginalSoundQueue.Enqueue(m,cues[index++].Command);
            foreach(var write in services.ExecuteSoundCommands(command=>command==echoes[frame]))
                if(write.Register==0x2141)writes.Add((frame,write.Value));else throw new InvalidOperationException("Unexpected music request in an effect-only timeline.");
        }
        return writes.ToArray();
    }
}
