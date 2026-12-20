namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSession
{
    private void TickEarlyFirstFriezaVictory()
    {
        var n=State.Story!.Frieza!;
        if(n.Phase!=PcFirstFriezaPhase.EarlyVictoryRequest)throw new InvalidOperationException("No first-contact Frieza victory to reward.");
        // 1D:949A's four zero bytes select no item at any latch (strict >).
        // Rewards finish before05:9010's battle-family248/61 transformation.
        State.Ticks++;AwardExperience(Data.Actor(53).Experience);
        n.Phase=PcFirstFriezaPhase.EarlyTransformDialogue;StartFriezaBattleText(248);
    }

    private void ContinueEarlyFirstFriezaVictory()
    {
        var n=State.Story!.Frieza!;
        if(n.Phase==PcFirstFriezaPhase.EarlyTransformDialogue)
        {n.Phase=PcFirstFriezaPhase.EarlyTransformAnnouncement;StartFriezaBattleText(61);return;}
        if(n.Phase!=PcFirstFriezaPhase.EarlyTransformAnnouncement)throw new InvalidOperationException("No early Frieza transformation dialogue.");
        if(BeginTransformation(53)){n.Phase=PcFirstFriezaPhase.EarlyTransformPlayback;return;}
        FinishEarlyFirstFriezaTransformation();
    }

    private void FinishEarlyFirstFriezaTransformation()
    {
        var n=State.Story!.Frieza!;n.Transformation=null;
        // 05:9832 loads fresh group54/actor36, then field reconstruction
        // calls03:FD25. The still-active script36 and positive planning
        // counter request scene8 before another planning turn can start.
        // Preserve that new opponent and the setup's ordinary RNG draws.
        BeginBattleCore(84);State.FirstFriezaField!.Opponent=CloneFighter(State.Battle!.Enemies.Single());
        State.FirstFriezaField.EarlyFormVictory=true;RestoreBattlePower();foreach(var p in State.Party)p.BattleDefense=null;
        State.Battle=null;State.Phase=PcPhase.Field;n.Phase=PcFirstFriezaPhase.CaptionFadeOut;n.Timer=0;
        State.Story.Scene=new(){Kind=PcEarlySceneKind.NamekFirstFrieza};
    }
}
