namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSession
{
    // These three dialogue stops retain the same actual second-form battle.
    // A field phase suspends commands; it does not change the visible arena.
    public bool FriezaCombatDialogueActive=>State.Phase==PcPhase.Field&&State.Story?.Frieza?.Combat is
        {Phase:PcFriezaCombatPhase.SecondIntroduction or PcFriezaCombatPhase.CallPiccolo or PcFriezaCombatPhase.ArrivalDialogue,SuspendedBattle.Encounter:84};
    public PcBattleHudFrame? FriezaCombatDialogueHud=>FriezaCombatDialogueActive
        ?new(State.Party.Select(HudFighter).ToArray(),State.Story!.Frieza!.Combat!.SuspendedBattle!.Enemies.Select(HudFighter).ToArray()):null;
    internal byte[] RenderFriezaCombatDialogue()
    {
        if(!FriezaCombatDialogueActive)throw new InvalidOperationException("No second-form Frieza battle dialogue is active.");
        var arena=PcBattleRenderer.RenderSuspended(this,State.Story!.Frieza!.Combat!.SuspendedBattle!,FriezaCombatDialogueHud!);
        var pixels=new byte[256*224*4];for(var i=3;i<pixels.Length;i+=4)pixels[i]=255;
        arena.CopyTo(pixels,256*PcBattleRenderer.FirstRow*4);return pixels;
    }
}
