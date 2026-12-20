namespace DbzLotss.RemakeRuntime;

public enum PcCopyFriezaPhase { Battle, RevealRequest, FastWait, FriezaOut, AfterFrieza, PuffIn, PuffHold, PuffOut, TimedFriezaOut, TimedWait, ImiteIn, ImiteHold, Reload, BeforeRise, Rise, AfterRise, Dialogue, Receipt, Cleanup }
public sealed class PcCopyFriezaState
{
    public PcCopyFriezaPhase Phase { get; set; }
    public int OriginX { get; set; }
    public int OriginY { get; set; }
    public bool TimedExit { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? RevealHandCount {get;set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int RevealCadence {get;set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcNativeResultPlayback? ExitCaption {get;set;}
    public int CompletedRounds { get; set; }
    public PcFighter? Opponent { get; set; }
    public int Timer { get; set; }
    public int RisePixels { get; set; }
    public int NextBall { get; set; }=34;
    public bool KrillinPresent { get; set; }
}

public sealed partial class PcSession
{
    private void BeginCopyFrieza()
    {
        if(State.Map!=17||State.RoomDoor is not null||State.Flying||!QuestFlag(12)||QuestFlag(10))
            throw new InvalidOperationException("Copy-Frieza requires the post-Ginyu cave contact.");
        State.PendingFieldScript=null;
        State.Story=new(){Stage=PcStoryStage.NamekCopyFrieza,CopyFrieza=new(){OriginX=State.X,OriginY=State.Y}};
        // Field script33,06:D9E3: native12; encounter58/background03.
        BeginBattleCore(88);
    }

    private void RetainCopyFriezaVictory(PcBattleState battle)
    {
        if(State.Story?.CopyFrieza is not{Phase:PcCopyFriezaPhase.Battle} n)return;
        n.Opponent=CloneFighter(battle.Enemies.Single());n.CompletedRounds=battle.Round;
        n.Phase=PcCopyFriezaPhase.RevealRequest;n.RevealCadence=2;
        // CompleteVictory owns the original650XP once. Flag19 is deliberately
        // unchanged: an ordinary fifth-round KO uses the fast reveal branch.
    }

    private void RetainCopyFriezaExitCaption(PcNativeResultPlayback? caption)
    {if(State.Story?.CopyFrieza is{RevealCadence:2} n&&caption is not null)n.ExitCaption=caption;}
    private static void ValidateCopyFriezaExitCaption(PcContent content,PcSave state)
    {
        if(state.Story?.CopyFrieza?.ExitCaption is not{} caption)return;
        _=content.ResolveNativeBattleGraphics(caption.Current.ModuleSha256);_=caption.Current.Graphics();
    }

    private void TryFinishCopyFriezaRound()
    {
        if(State.Story?.CopyFrieza is not{Phase:PcCopyFriezaPhase.Battle} n||State.Phase!=PcPhase.Battle||
            State.Battle is not{Round:>=6} b||b.EventCursor!=b.Events.Count)return;
        // 03:D8F5 tests zero-based C40>=5 at the next planning boundary,
        // returns to D9EB and sets flags19/98. The living foe is not killed.
        n.Opponent=CloneFighter(b.Enemies.Single());n.CompletedRounds=b.Round-1;n.TimedExit=true;
        n.Phase=PcCopyFriezaPhase.RevealRequest;n.RevealCadence=1;QuestFlag(25,true);QuestFlag(152,true);
        RestoreBattlePower();RemoveVegetaSupport(b);
        foreach(var p in State.Party)p.BattleDefense=null;
        State.Battle=null;State.Phase=PcPhase.Field;State.EncounterDelay=59;
    }

    private static void ValidateCopyFrieza(PcSave s,PcGameData data)
    {
        var story=s.Story!;var n=story.CopyFrieza;
        if(n is null||!Enum.IsDefined(n.Phase)||s.Map!=17||s.RoomDoor is not null||s.Flying||
            s.PendingFieldScript is not null||s.X!=n.OriginX||s.Y!=n.OriginY||
            s.X is <0 or >=1024||s.Y is <0 or >=1792||s.WorldPlayerGroup!=1||
            !s.StoryFlags.Contains("quest:12")||s.StoryFlags.Contains("quest:10")!=(n.Phase>=PcCopyFriezaPhase.Dialogue)||
            s.NamekField is not null||s.GokuShipField is not null||s.PiccoloField is not null||story.Scene is not null||story.RemainingTicks!=0)
            throw new InvalidDataException("Invalid copy-Frieza cave owner.");
        if(story.GinyuParty is not null||story.GinyuSolo is not null||story.GokuCapsule is not null||story.GinyuDuo is not null||story.GinyuField is not null||story.GinyuArrival is not null||story.TrainingReturn is not null||story.Zarbon is not null||story.Guru is not null||story.Bobo is not null||story.Fairy is not null||story.CaveQuest is not null||story.FieldReturn is not null||story.Cutaway is not null||story.Piccolo is not null||story.Gravity is not null||story.GokuShip is not null||story.Dodoria is not null||story.Cui is not null||story.Child is not null||story.Village is not null||story.Survivors is not null||story.Namek is not null||story.Saiyan is not null||story.Recruitment is not null)
            throw new InvalidDataException("Conflicting copy-Frieza story owners.");
        if(n.RevealCadence is <0 or >2||n.RevealCadence==1&&(!n.TimedExit||n.Phase==PcCopyFriezaPhase.Battle)||
            n.RevealCadence==2&&(n.TimedExit||n.Phase==PcCopyFriezaPhase.Battle||n.Phase is >=PcCopyFriezaPhase.TimedFriezaOut and <=PcCopyFriezaPhase.Rise))
            throw new InvalidDataException("Invalid cave reveal cadence.");
        if(n.ExitCaption is{} caption&&(n.RevealCadence!=2||
            !(n.Phase==PcCopyFriezaPhase.RevealRequest||n.Phase==PcCopyFriezaPhase.FastWait&&n.Timer<33)||
            caption.Current is null||caption.Steps<0))throw new InvalidDataException("Invalid cave exit caption.");
        if(n.RevealHandCount is{} remaining&&(remaining is <0 or >5||
            (n.Phase==PcCopyFriezaPhase.Battle?s.Battle is not{Round:6}:!n.TimedExit)))
            throw new InvalidDataException("Invalid timed cave reveal hand count.");
        ValidateCopyFriezaReveal(s,data,n);
        if(n.Phase==PcCopyFriezaPhase.Battle)
        {
            if(s.Phase is not(PcPhase.Battle or PcPhase.Victory or PcPhase.Defeat)||s.Battle is not{Encounter:88} b||
                b.Enemies.Count!=1||!EnemyHasIdentity(b.Enemies[0],99)||b.Enemies[0].FormationSlot!=0||s.EnemyCardIdentities[0]!=99||
                b.Round is <1 or >6||b.Round==6&&s.Phase!=PcPhase.Battle||b.RewardsGranted||b.EscapedSlots.Count!=0||n.Opponent is not null||n.TimedExit||n.CompletedRounds!=0||
                s.Phase==PcPhase.Victory&&!EnemyDefeated(b.Enemies[0])||s.Phase==PcPhase.Battle&&EnemyDefeated(b.Enemies[0])||
                s.Phase==PcPhase.Battle&&b.Round==6&&b.EventCursor==b.Events.Count)
                throw new InvalidDataException("Invalid copy-Frieza battle.");
        }
        else
        {
            if(s.Phase!=PcPhase.Field||s.Battle is not null||n.Opponent is not{FormationSlot:0,Curve:null,Unavailable:false} e||!EnemyHasIdentity(e,99)||
                e.Level>255||e.Level<(e.BodyChangeOrigin is null?1:0)||e.MaxHp is <1 or >65535||e.Hp<0||e.Hp>e.MaxHp||e.Ki<0||e.Ki>e.MaxKi||
                e.MaxKi is <0 or >65535||e.Bp is <0 or >0xFFFFFF||e.BattlePowerBackup is not null||e.Kaioken is not null||
                n.CompletedRounds is <1 or >5||(n.TimedExit?(n.CompletedRounds!=5||e.Hp<=0||!s.StoryFlags.Contains("quest:25")||!s.StoryFlags.Contains("quest:152")):!EnemyDefeated(e)))
                throw new InvalidDataException("Invalid retained copy-Frieza reveal request.");
            _=data.Actor(e.Id);
        }
    }
}
