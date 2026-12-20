namespace DbzLotss.RemakeRuntime;

public sealed class PcNamekVillageData
{
    public string FirstImage { get; set; }="story/namek/village-frieza-a";
    public string SecondImage { get; set; }="story/namek/village-frieza-b";
    public string[] FirstBattleFrames { get; set; }=[];
    public string[] SecondBattleFrames { get; set; }=[];
    public int Ally { get; set; }
    public int FirstScenario { get; set; }
    public int FirstEffect { get; set; }
    public int FirstActor { get; set; }
    public int FirstTarget { get; set; }
}
public enum PcVillagePhase { Prelude, EntryFade, FriezaDialogue, BattleFade, FirstBattleBoundary, FirstBattle, PostAttackDialogue, RescueFade, SecondBattle, CatchDialogue, RescueBoundary, RescueUpload, RescueNarration, Pursuit, ReturnFade, OutcomeDialogue }
public sealed class PcNamekVillageState
{
    public PcVillageAudioState? Audio { get; set; }
    public PcNamekPursuitState? Pursuit { get; set; }
    public PcVillagePhase Phase { get; set; }
    public int OriginX { get; set; }
    public int OriginY { get; set; }
    public int Timer { get; set; }
    public int FloatY { get; set; }=96;
    public int[] PartyOrder { get; set; }=[];
}
