using System.Security.Cryptography;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeCore.Battle.Damage;
namespace DbzLotss.RemakeDataCompiler;
public static class PcBodySwitchOwnerProbe
{
    public static void Run(string rom,string output,int player,int opponent)
    {
        if(File.Exists(output))throw new IOException("Choose a fresh single-owner report.");
        var bytes=File.ReadAllBytes(rom);var source=new OriginalEffectData(bytes);var graphics=new OriginalBattleGraphics(bytes);
        var (clip,proof)=PcRaditzSceneReference.BuildBodySwitch(source,graphics,player,opponent,true,false,0,1,new BattleResultState(1,2,0),
            (pixels,size,depth)=>Convert.ToHexString(SHA256.HashData(depth is null?pixels:pixels.Concat(depth).ToArray())),
            playerFavorite:0,enemyFavorite:0);
        File.WriteAllText(output,System.Text.Json.JsonSerializer.Serialize(new{Passed=true,Player=player,Opponent=opponent,Proof=proof,Frames=clip.Motion.Frames.Length,CpuExecuted=false,NativePlaybackQualified=false}));
    }
}
