using DbzLotss.RemakeCore.Battle;
namespace DbzLotss.RemakeRuntime;

public enum PcGinyuDuoPhase { Battle, EarlyGokuRequest, ReturnRequest, ChaseLanding, ChaseArrival, ChaseDialogue }
public sealed class PcGinyuDuoState
{
    public PcGinyuDuoPhase Phase { get; set; }
    public int OriginX { get; set; }
    public int OriginY { get; set; }
    public int[] RetainedEnemyHp { get; set; }=[];
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public bool? GokuRestoreSkipped { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcGinyuChaseState? Chase { get; set; }
}
public sealed partial class PcSession
{
    private bool GinyuDuoNeedsTicks=>State.Story?.GinyuDuo?.Phase is PcGinyuDuoPhase.ReturnRequest or PcGinyuDuoPhase.EarlyGokuRequest or PcGinyuDuoPhase.ChaseLanding or PcGinyuDuoPhase.ChaseArrival;
    private void BeginGinyuDuo()
    {
        if(State.PendingFieldScript!=48||State.Map!=16||State.RoomDoor is not null||State.Flying||QuestFlag(27)||QuestFlag(31)||!QuestFlag(10)||!QuestFlag(14))throw new InvalidOperationException("No post-Recoome Ginyu contact is ready.");
        State.PendingFieldScript=null;var n=new PcGinyuDuoState{OriginX=State.X,OriginY=State.Y};State.Story=new(){Stage=PcStoryStage.NamekGinyuDuo,GinyuDuo=n};
        BeginGinyuDuoEncounter();
    }
    private void BeginGinyuDuoEncounter()
    {
        var n=State.Story!.GinyuDuo!;
        // Script30 is automatic contact. Message00EF belongs to script31's
        // chase/retry prefix and must not be inserted into the first contact.
        if(QuestFlag(17)){State.WorldPlayerGroup=0;QuestFlag(33,true);n.Phase=PcGinyuDuoPhase.EarlyGokuRequest;return;}
        State.Facing=1;QuestFlag(31,true);QuestFlag(27,true);n.Phase=PcGinyuDuoPhase.Battle;BeginBattleCore(78);
    }
    private bool TryGinyuDuoDeparture(BattleRecord[] players,BattleRecord[] enemies)
    {
        var battle=State.Battle!;
        if(battle.Encounter!=78||ZarbonDefeated(players)||!players.Any(p=>(p.SlotFlags&64)!=0&&p.CurrentHp>0))return false;
        var living=Enumerable.Range(0,enemies.Length).Where(i=>(enemies[i].SlotFlags&64)!=0&&enemies[i].CurrentHp>0).ToArray();
        if(living.Length!=1)return false;
        // 05:87B8/8CCC: the one remaining opponent withdraws. His HP is
        // retained for native55 and he grants no knockout experience.
        var slot=living[0];enemies[slot].SlotFlags&=0xBF;enemies[slot].Control|=0x70;battle.EscapedSlots.Add(slot);
        battle.AppendEvent(new(slot,true,slot,0,0,false,false,PcBattleEventKind.StoryDeparture));return true;
    }
    private void RetainGinyuDuoOutcome(PcBattleState battle)
    {
        if(State.Story?.GinyuDuo is not{} n)return;
        n.RetainedEnemyHp=battle.Enemies.OrderBy(e=>e.FormationSlot).Select(e=>e.Hp).ToArray();
    }
    private void ReturnFromGinyuDuoVictory()=>State.Story!.GinyuDuo!.Phase=PcGinyuDuoPhase.ReturnRequest;
    private void TickGinyuDuo()
    {
        var n=State.Story!.GinyuDuo!;if(GinyuChasePrelude(n.Phase)){TickGinyuChase();return;}if(n.Phase==PcGinyuDuoPhase.EarlyGokuRequest){BeginGokuCapsule(48);return;}if(n.Phase!=PcGinyuDuoPhase.ReturnRequest)throw new InvalidOperationException("No Ginyu pair return.");
        State.Ticks++;CleanupNamekFieldRecords();
        // Native55 scans physical enemy slots1,2 and reveals the survivor's
        // distant field object. It never revives or kills the retained actor.
        if(n.RetainedEnemyHp[0]!=0)QuestFlag(29,false);else if(n.RetainedEnemyHp[1]!=0)QuestFlag(28,false);
        State.EncounterDelay=59;State.Story=null;
    }
    private static void ValidateGinyuDuo(PcSave s,PcGameData data)
    {
        var story=s.Story!;var n=story.GinyuDuo;
        if(n is null||n.RetainedEnemyHp is null||!Enum.IsDefined(n.Phase)||s.Map!=16||s.RoomDoor is not null||s.Flying&&n.Phase!=PcGinyuDuoPhase.ChaseLanding||s.WorldPlayerGroup!=(s.StoryFlags.Contains("quest:33")?0:1)||s.X!=n.OriginX||s.Y!=n.OriginY||s.PendingFieldScript is not null||s.Dialogue is not null&&n.Phase!=PcGinyuDuoPhase.ChaseDialogue||s.StoredGravityWins is null||s.NamekField is not null||s.GokuShipField is not null||s.PiccoloField is not null||story.RemainingTicks!=0||story.Scene is not null||story.GinyuField is not null||story.GinyuArrival is not null||story.TrainingReturn is not null||story.Zarbon is not null||story.Guru is not null||story.Bobo is not null||story.Fairy is not null||story.CaveQuest is not null||story.FieldReturn is not null||story.Cutaway is not null||story.Piccolo is not null||story.Gravity is not null||story.GokuShip is not null||story.Dodoria is not null||story.Cui is not null||story.Child is not null||story.Village is not null||story.Survivors is not null||story.Namek is not null||story.Saiyan is not null||story.Recruitment is not null)throw new InvalidDataException("Invalid Jeice/Burter story owner.");
        ValidateGinyuChase(s,n);
        var prelude=GinyuChasePrelude(n.Phase);
        if(prelude)
        {
            if(s.Phase!=PcPhase.Field||s.Battle is not null||s.WorldPlayerGroup!=1||s.StoryFlags.Contains("quest:27")||s.StoryFlags.Contains("quest:31")||s.StoryFlags.Contains("quest:33")||n.RetainedEnemyHp.Length!=0)throw new InvalidDataException("Invalid Ginyu chase prelude.");
            if(n.Phase==PcGinyuDuoPhase.ChaseDialogue?(s.Dialogue is not{Script:239} d||d.SourceValue!=n.Chase!.Speaker||d.SourceKind!="actor"||d.TargetValue is not null||d.Npc is not null||d.WaitTicks!=0||d.Choice is not null||d.PendingGift is not null||d.UnportedEvent is not null):s.Dialogue is not null)throw new InvalidDataException("Invalid Ginyu chase dialogue.");
            return;
        }
        if(n.GokuRestoreSkipped==true&&(n.Phase is not(PcGinyuDuoPhase.Battle or PcGinyuDuoPhase.ReturnRequest)||!s.StoryFlags.Contains("quest:17")||!SkippedGokuRestoreValid(s,data)))throw new InvalidDataException("Invalid skipped duo Goku copy.");
        var early=n.Phase==PcGinyuDuoPhase.EarlyGokuRequest;
        if(early&&!s.StoryFlags.Contains("quest:17")||s.StoryFlags.Contains("quest:33")!=(early||s.Party.Any(p=>p.Curve==0)||n.GokuRestoreSkipped==true)||s.StoryFlags.Contains("quest:27")==early||s.StoryFlags.Contains("quest:31")==early||new[]{10,14,28,29}.Any(f=>!s.StoryFlags.Contains("quest:"+f)))throw new InvalidDataException("Invalid Jeice/Burter arrival flags.");
        if(n.Phase==PcGinyuDuoPhase.Battle)
        {
            if(s.Phase is not(PcPhase.Battle or PcPhase.Victory or PcPhase.Defeat)||s.Battle is not{} b||b.Encounter!=78||!b.Enemies.Select(e=>(e.Id,e.FormationSlot)).SequenceEqual(new[]{(46,1),(43,2)})||n.RetainedEnemyHp.Length!=0)throw new InvalidDataException("Invalid Jeice/Burter encounter.");
            if(b.EscapedSlots.Count>1||b.EscapedSlots.Any(i=>(uint)i>=b.Enemies.Count||b.Enemies[1-i].Hp!=0)||b.Events.Any(e=>e.Kind==PcBattleEventKind.StoryDeparture&&(!e.EnemyActor||e.Damage!=0||e.Ko||e.Missed||e.Actor!=e.Target||!b.EscapedSlots.Contains(e.Actor))))throw new InvalidDataException("Invalid Ginyu survivor departure.");
        }
        else if(s.Phase!=PcPhase.Field||s.Battle is not null||(n.Phase==PcGinyuDuoPhase.ReturnRequest?(n.RetainedEnemyHp.Length!=2||n.RetainedEnemyHp.Any(h=>h is <0 or >65535)||n.RetainedEnemyHp.All(h=>h>0)):n.RetainedEnemyHp.Length!=0))throw new InvalidDataException("Invalid Ginyu pair field return.");
    }
}
