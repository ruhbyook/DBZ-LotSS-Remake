namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSession
{
    public bool ThirdFriezaIntroductionActive=>State.Phase==PcPhase.Field&&State.Story?.ThirdFrieza is{Phase:PcThirdFriezaPhase.Introduction,SuspendedBattle.Encounter:85};
    public PcBattleHudFrame? ThirdFriezaIntroductionHud=>ThirdFriezaIntroductionActive?new(State.Party.Select(HudFighter).ToArray(),State.Story!.ThirdFrieza!.SuspendedBattle!.Enemies.Select(HudFighter).ToArray()):null;
    internal byte[] RenderThirdFriezaIntroduction()
    {
        if(!ThirdFriezaIntroductionActive)throw new InvalidOperationException("No third-Frieza introduction is active.");
        var arena=PcBattleRenderer.RenderSuspended(this,State.Story!.ThirdFrieza!.SuspendedBattle!,ThirdFriezaIntroductionHud!);
        var image=new byte[256*224*4];for(var i=3;i<image.Length;i+=4)image[i]=255;arena.CopyTo(image,256*PcBattleRenderer.FirstRow*4);return image;
    }
}
