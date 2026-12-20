namespace DbzLotss.RemakeRuntime;

public sealed class PcPopoFadeArt { public string[][] Images {get;set;}=[]; }
public sealed partial class PcSession
{
    // Quest3 changes source reload visibility; the live actor buffer remains
    // visible through the pre-fade wait and original graphics dissolve.
    internal bool PopoDissolveVisible=>State.RoomDoor==4&&State.Story?.Stage is PcStoryStage.PopoBeforeFadeWait or PcStoryStage.PopoFade;
    internal string? PopoFadeImage(PcNpcPlacement npc)
        =>State.RoomDoor==4&&npc.HiddenFlag==3&&npc.Type==6&&State.Story is{Stage:PcStoryStage.PopoFade,RemainingTicks:>=1 and <=15} n&&Data.PopoFadeArt is{} art
            ?art.Images[15-n.RemainingTicks][(State.Ticks&8)!=0?1:0]:null;
    // Raditz argument0 is planning-only: actual original combat uses Earth7.
    // Retain separately qualified cached Frieza/warrior arenas; current field
    // coordinates alone do not reconstruct those source entry contexts.
    public int? ScriptedBattleBackground=>InGravityTraining?11:InFriezaCombat||FirstFriezaContactArena||ThirdFriezaInitialArena?4:NamekWarriorBattleActive?4:State.Story?.Stage==PcStoryStage.PopoBattle&&State.Battle is not null?7:null;
}
