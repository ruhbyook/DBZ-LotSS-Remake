namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSession
{
    private int TimedFriezaIntroFrames=>Data.TimedFriezaCinematic?.Frames.Length??PcTimedFriezaCinematic.FrameCount;
    public bool TimedFriezaIntroActive=>State.Story?.Frieza?.Phase==PcFirstFriezaPhase.TimedIntro;

    private bool TryTimedFriezaEncounter()
    {
        // 02:D2F1: this special request precedes the ordinary INC01B0.
        if(State.Map!=22||!QuestFlag(152))return false;
        // Older native saves did not retain01B0. Observe new requests from
        // this point; do not claim to reconstruct their unknown prior count.
        State.FieldEncounterCount??=0;
        if(State.FieldEncounterCount<5)return false;
        QuestFlag(152,false);State.PendingFieldScript=66;StartPendingStory();return true;
    }
    private void BeginTimedFrieza()
    {
        if(State.Map!=22||State.RoomDoor is not null||State.PendingFieldScript!=66||State.FirstFriezaField is not null||State.FieldEncounterCount is null or <5||QuestFlag(152))
            throw new InvalidOperationException("No timed Frieza encounter request.");
        InitializeFirstFriezaField();State.FirstFriezaField!.TimedEncounter=true;State.PendingFieldScript=null;
        // Exact script86:DD93..DDA9: flags, native12, background4/header22,
        // auxiliary29/class2/return2. EA3 was already set to encounter83.
        QuestFlag(26,false);QuestFlag(27,false);QuestFlag(29,true);
        State.Story=new(){Stage=PcStoryStage.NamekFirstFrieza,Frieza=new(){Phase=PcFirstFriezaPhase.TimedIntro},Scene=new(){Kind=PcEarlySceneKind.NamekFirstFrieza}};
    }
    private void TickTimedFriezaIntro()
    {
        var n=State.Story!.Frieza!;State.Ticks++;
        if(++n.Timer<TimedFriezaIntroFrames)return;
        n.Timer=0;n.Phase=PcFirstFriezaPhase.Battle;State.Story.Scene=null;
        // Actual reference continuation keeps C40=0 at the planning menu.
        // DA55 increments it only after an ordered round has played; FD25
        // then requests Piccolo. Battle.Round=1 represents source C40=0.
        BeginBattleCore(83);
    }
    private static void ValidateTimedFriezaIntro(PcSave s,PcGameData data)
    {
        var n=s.Story!.Frieza!;var f=s.FirstFriezaField!;
        if(!f.TimedEncounter||f.Arrived||f.Fused||f.EarlyFormVictory||f.Opponent is not null||n.Frame!=0||n.Timer<0||n.Timer>=(data.TimedFriezaCinematic?.Frames.Length??PcTimedFriezaCinematic.FrameCount)||n.BlinkHidden||n.Transformation is not null||n.Combat is not null||s.Phase!=PcPhase.Field||s.Battle is not null||s.Dialogue is not null||s.X!=f.OriginX||s.Y!=f.OriginY||s.FieldEncounterCount is null or <5||s.StoryFlags.Contains("quest:152")||!s.StoryFlags.Contains("quest:29")||s.StoryFlags.Contains("quest:26")||s.StoryFlags.Contains("quest:27")||s.Story.Scene is not{Kind:PcEarlySceneKind.NamekFirstFrieza,Frames:0,Step:0,Timer:0,PlayerX:0,PlayerY:0,Takeoff:0,ExitFadeTicks:0,Departure:null} scene||scene.Actors.Count!=0)
            throw new InvalidDataException("Invalid timed Frieza introduction.");
    }
}
