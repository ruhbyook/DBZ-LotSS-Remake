namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSession
{
    // Script36 requests83/background4 (86:DB64); its unchanged header also
    // covers the pre-menu victory/transformation continuation. Retained919
    // confirms164B=4 at actual map22 contact890,561, where terrain selects0.
    private bool FirstFriezaContactArena=>State.Story?.Frieza is{Combat:null,Phase:
        PcFirstFriezaPhase.Battle or PcFirstFriezaPhase.EarlyVictoryRequest or PcFirstFriezaPhase.EarlyTransformDialogue or
        PcFirstFriezaPhase.EarlyTransformAnnouncement or PcFirstFriezaPhase.EarlyTransformPlayback};
    // Retained1598 confirms script3F/group55 keeps164B=4 at2176,2686.
    // Physical Dende2887..3498 and fresh6E/104 also retain this cached arena.
    // Arrival and ending owners still require their own proof.
    private bool ThirdFriezaInitialArena=>State.Story?.ThirdFrieza is{Phase:PcThirdFriezaPhase.Introduction,SuspendedBattle.Encounter:85}||
        State.Story?.ThirdFrieza is{Phase:PcThirdFriezaPhase.ThirdBattle}&&State.Battle is{Encounter:85}||
        State.Story?.ThirdFrieza is{Ending:null,Phase:PcThirdFriezaPhase.DropReceipt or PcThirdFriezaPhase.TransformThreat or
            PcThirdFriezaPhase.TransformAnnouncement or PcThirdFriezaPhase.TransformPlayback or PcThirdFriezaPhase.DendeDeathPlayback}||
        State.Story?.ThirdFrieza is{Ending:null,Phase:PcThirdFriezaPhase.SurrogateBattle}&&State.Battle is{Encounter:110};
}
