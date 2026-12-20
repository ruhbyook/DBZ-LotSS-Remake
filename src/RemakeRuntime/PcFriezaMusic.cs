namespace DbzLotss.RemakeRuntime;

public static partial class PcAudioCues
{
    // 85:9036 restores the recorded battle song with control40. Actual bank2
    // battle echo1 requests41. SPC0B1D..0B40 selects song1 and resets its
    // conductor, while retaining a separate transition flag. Native playback
    // uses the existing score1 PCM with its separately qualified fixed gain
    // profile. Arbitrary prior DSP history/background save position is not replayed.
    private static bool RestoredFriezaScore(PcSave state)=>state.Phase==PcPhase.Field&&state.Story is{Stage:PcStoryStage.NamekFirstFrieza} story&&
        (story.Frieza is{Combat:null,Phase:PcFirstFriezaPhase.EarlyTransformDialogue or PcFirstFriezaPhase.EarlyTransformAnnouncement or PcFirstFriezaPhase.EarlyTransformPlayback}||
         story.Frieza is{Phase:PcFirstFriezaPhase.PostFusionBattle,Combat:{Phase:PcFriezaCombatPhase.TransformDialogue or PcFriezaCombatPhase.TransformAnnouncement or PcFriezaCombatPhase.TransformPlayback or PcFriezaCombatPhase.SecondIntroduction}});
}
