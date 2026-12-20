using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeCore.Battle.Actions;
namespace DbzLotss.RemakeRuntime;

public enum PcGinyuSoloPhase { Battle, DefeatCleanup, PartyBattleRequest, VictorySceneRequest }
public sealed class PcGinyuSoloState
{
    public PcGinyuSoloPhase Phase { get; set; }
    public PcGokuCapsuleState Arrival { get; set; }=new();
    public byte BodyState { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool ForcedBodySwitchHandoff { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int BodyPlayer { get; set; }
    public byte SavedPlayerId { get; set; }
    public byte SavedEnemyId { get; set; }
    public byte SavedEnemyFavorite { get; set; }
    public int NextEncounter { get; set; }
    public PcFighter? SoloOutcome { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool Victory { get; set; }
}
// Body prefix0..13 and style1B move;XP,roster identity,Rage,status and
// command history stay with their physical records. No source VM is executed.
public static class PcGinyuBodyRules
{
    public static void CopyBody(BattleRecord source,BattleRecord target)
    {
        target.SlotFlags=source.SlotFlags;target.CardId=source.CardId;target.Level=source.Level;
        target.CurrentHp=source.CurrentHp;target.CurrentKi=source.CurrentKi;target.MaxHp=source.MaxHp;target.MaxKi=source.MaxKi;
        target.BaseBattlePower=source.BaseBattlePower;target.EffectiveBattlePower=source.EffectiveBattlePower;target.FavoriteCardStyle=source.FavoriteCardStyle;
    }
    public static void Exchange(BattleRecord p,BattleRecord e)
    {
        (p.SlotFlags,e.SlotFlags)=(e.SlotFlags,p.SlotFlags);(p.CardId,e.CardId)=(e.CardId,p.CardId);(p.Level,e.Level)=(e.Level,p.Level);
        (p.CurrentHp,e.CurrentHp)=(e.CurrentHp,p.CurrentHp);(p.CurrentKi,e.CurrentKi)=(e.CurrentKi,p.CurrentKi);(p.MaxHp,e.MaxHp)=(e.MaxHp,p.MaxHp);(p.MaxKi,e.MaxKi)=(e.MaxKi,p.MaxKi);
        (p.BaseBattlePower,e.BaseBattlePower)=(e.BaseBattlePower,p.BaseBattlePower);(p.EffectiveBattlePower,e.EffectiveBattlePower)=(e.EffectiveBattlePower,p.EffectiveBattlePower);(p.FavoriteCardStyle,e.FavoriteCardStyle)=(e.FavoriteCardStyle,p.FavoriteCardStyle);
    }
    public static void Stage(BattleRecord p,BattleRecord e)
    {Exchange(p,e);p.CardId=49;p.FavoriteCardStyle=4;p.SlotFlags|=128;e.SlotFlags&=127;p.Control|=0x70;p.CurrentHp=10;}
    public static BattleRecord PrepareExchange(BattleRecord[] players,BattleRecord enemy,PcGinyuSoloState state,int selectedPlayer)
    {
        var working=DbzLotss.RemakeCore.Battle.BattleRecordSnapshot.FromRecord(players[selectedPlayer]).ToRecord();
        if(state.BodyState!=0)Exchange(players[state.BodyPlayer],enemy);
        return working;
    }
    public static void RestoreKnockouts(BattleRecord p,BattleRecord e,PcGinyuSoloState state,bool playerSelected=true,bool enemySelected=true)
    {
        if(state.BodyState!=2)return;
        if(playerSelected&&p.CurrentHp==0)
        {
            p.CardId=e.CardId;p.Level=e.Level;p.CurrentKi=e.CurrentKi;p.BaseBattlePower=p.EffectiveBattlePower=e.BaseBattlePower;p.MaxHp=e.MaxHp;p.MaxKi=e.MaxKi;p.FavoriteCardStyle=e.FavoriteCardStyle;
            e.CardId=state.SavedEnemyId;e.FavoriteCardStyle=state.SavedEnemyFavorite;
        }
        if(!enemySelected||e.CurrentHp!=0)return;
        Exchange(p,e);state.BodyState=0;e.SlotFlags=0;p.SlotFlags|=0xC0;p.CurrentHp=6;
    }
}
public sealed partial class PcSession
{
    private bool InGinyuSolo=>State.Story?.GinyuSolo?.Phase==PcGinyuSoloPhase.Battle;
    private bool GinyuSoloNeedsTicks=>State.Story?.GinyuSolo?.Phase is PcGinyuSoloPhase.DefeatCleanup or PcGinyuSoloPhase.PartyBattleRequest or PcGinyuSoloPhase.VictorySceneRequest;
    private void BeginGinyuSolo()
    {
        var arrival=State.Story?.GokuCapsule;
        if(arrival?.Phase!=PcGokuCapsulePhase.GinyuBattleRequest||State.Party.Count!=1||State.Party[0].Curve!=0)throw new InvalidOperationException("Ginyu requires the earned solo Goku handoff.");
        State.Story=new(){Stage=PcStoryStage.NamekGinyuSolo,GinyuSolo=new(){Arrival=arrival}};BeginBattleCore(81);
        foreach(var p in State.Party.Concat(State.Battle!.Enemies))p.BattleRage=p.ToRecord(Data).PriorityValue;
    }
    private void ApplyGinyuBodySwitch(BattleRecord[] players,BattleRecord[] enemies,int index,bool enemy,int targetIndex,
        Action<PcNativeBodySwitchTransition,BattleResultState>? graphics = null)
    {
        var pi=enemy?targetIndex:index;
        if(!InGinyuSolo||players.Length is <1 or >2||players.Length==2&&!State.Party[1].IsVegetaSupport||enemies.Length!=1||(uint)pi>=players.Length)throw new NotSupportedException("This Body Switch needs its physical-roster owner.");
        var n=State.Story!.GinyuSolo!;var p=players[pi];var e=enemies[0];
        // Source15F2 retains the previous physical player, independently of
        // the newly selected working player at14C3.
        var repeated=n.BodyState!=0;
        var working=PcGinyuBodyRules.PrepareExchange(players,e,n,pi);
        var prepared=graphics is null?null:PcNativeBodySwitchBefore.Capture(players,working,e,repeated);
        PcGinyuBodyRules.CopyBody(working,p);
        n.SavedPlayerId=p.CardId;n.SavedEnemyId=e.CardId;n.SavedEnemyFavorite=e.FavoriteCardStyle;n.BodyPlayer=pi;
        var visualPlayer=p.CardId;var visualEnemy=e.CardId;var visualPlayerFavorite=p.FavoriteCardStyle;var visualEnemyFavorite=e.FavoriteCardStyle;
        if(State.Party[pi].Id==74){State.Party[pi].BodyChangeOrigin??=74;State.Party[pi].BattleRage??=working.PriorityValue;}
        PcGinyuBodyRules.Stage(p,e);n.BodyState=2;State.Party[pi].Kaioken=null;ClearBodyChangeCharges();
        if(prepared is not null)graphics!(prepared.Complete(1,p,e),new(3,3,0));
        State.Battle!.AppendEvent(new(index,enemy,targetIndex,46,0,false,false,PcBattleEventKind.BodySwitch));
        RecordBodySwitchVisual(visualPlayer,visualEnemy,enemy,1,new(3,3,0),visualPlayerFavorite,visualEnemyFavorite);
    }
    private bool TryForceGinyuBodySwitch(BattleRecord[] players,BattleRecord[] enemies,bool enemy,ActionListEntry[] enemyActions)
    {
        if(!InGinyuSolo||enemy||enemies[0].CurrentHp!=1||State.Story!.GinyuSolo!.BodyState==2)return false;
        // 05:9EE3 latches the encounter81 loss before queuing card9.
        State.Story!.GinyuSolo!.ForcedBodySwitchHandoff=true;
        var e=enemies[0];e.CardAttack=9;e.Mode=5;e.ActionId=46;e.Control&=0x8F;players[0].Control|=0x70;enemyActions[0]=Data.ResolveAction(49,4,9);return true;
    }
    private static bool RepairGinyuForcedExit(PcSave state)
    {
        if(state.Story?.GinyuSolo is not{Phase:PcGinyuSoloPhase.Battle,BodyState:2,ForcedBodySwitchHandoff:false} solo||
            state.Phase!=PcPhase.Battle||state.Battle is not{Encounter:81,NativeSkills:not null} battle)return false;
        // Older typed queues retain the physical one-HP enemy prepass and the
        // preceding successful Goku contact. Recover only this proven forced
        // branch; an ordinary voluntary exchange has no such predecessor.
        for(var i=1;i<battle.Events.Count;i++)
        {
            var value=battle.Events[i];
            if(value.Kind!=PcBattleEventKind.BodySwitch||!value.EnemyActor||
                battle.NativeSkills.GetValueOrDefault(i)?.BodySwitch is not{Outcome:1,WorkingEnemy.CurrentHp:1}||
                !battle.Events.Take(i).Any(e=>!e.EnemyActor&&e.Kind==PcBattleEventKind.Damage&&!e.Missed))continue;
            solo.ForcedBodySwitchHandoff=true;state.Phase=PcPhase.Defeat;return true;
        }
        return false;
    }

    private void TryFinishGinyuSoloRound()
    {
        if(!InGinyuSolo||State.Phase!=PcPhase.Defeat||State.Battle is not{} b||b.EventCursor!=b.Events.Count)return;
        var n=State.Story!.GinyuSolo!;var p=State.Party[0];p.Hp=1;p.Unavailable=false;
        // Original rewards81 revives to1HP without XP. Do not store this live
        // record:03:FD64 restores the waiting records from the earlier storage.
        n.SoloOutcome=CloneFighter(p);RemoveVegetaSupport(b);n.Phase=PcGinyuSoloPhase.DefeatCleanup;State.Battle=null;State.Phase=PcPhase.Field;
    }
    private void TickGinyuSolo()
    {
        var n=State.Story!.GinyuSolo!;if(n.Phase==PcGinyuSoloPhase.PartyBattleRequest){BeginGinyuParty();return;}
        if(n.Phase is not(PcGinyuSoloPhase.DefeatCleanup or PcGinyuSoloPhase.VictorySceneRequest))throw new InvalidOperationException("No solo Ginyu cleanup.");
        // 00:8FB2 calls03:FD64 before the field script resumes. Its BMI
        // accepts both completed result80(victory) and81(defeat), resets the
        // result and restores the waiting roster. A solo win cannot skip
        // directly to script32's later receipt/cinematic or stay stranded.
        if(n.Phase==PcGinyuSoloPhase.VictorySceneRequest){n.Victory=true;n.SoloOutcome=CloneFighter(State.Party[0]);}
        State.Ticks++;
        n.NextEncounter=(n.BodyState!=0?79:104)+(n.Arrival.Survivor==43?1:0);
        QuestFlag(11,true);QuestFlag(28,true);QuestFlag(29,true);
        State.Party=n.Arrival.WaitingOrder.Select(c=>CloneFighter(State.StoredParty.Single(p=>p.Curve==c))).ToList();
        if(State.Party.Count==0)throw new NotSupportedException("Ginyu's party return needs a waiting physical roster.");
        n.Phase=PcGinyuSoloPhase.PartyBattleRequest;
    }
    private void ReturnFromGinyuSoloVictory()
    {State.Story!.GinyuSolo!.Phase=PcGinyuSoloPhase.VictorySceneRequest;}
    private static void ValidateGinyuSolo(PcSave s,PcGameData data)
    {
        var story=s.Story!;var n=story.GinyuSolo;var a=n?.Arrival;
        if(story.GokuCapsule is not null||story.GinyuDuo is not null||story.GinyuField is not null||story.GinyuArrival is not null||story.TrainingReturn is not null||story.Zarbon is not null||story.Guru is not null||story.Bobo is not null||story.Fairy is not null||story.CaveQuest is not null||story.FieldReturn is not null||story.Cutaway is not null||story.Piccolo is not null||story.Gravity is not null||story.GokuShip is not null||story.Dodoria is not null||story.Cui is not null||story.Child is not null||story.Village is not null||story.Namek is not null||story.Survivors is not null||story.Saiyan is not null||story.Recruitment is not null)throw new InvalidDataException("Conflicting solo Ginyu owner.");
        if(n is null||a is null||!Enum.IsDefined(n.Phase)||a.Script!=50||a.Phase!=PcGokuCapsulePhase.GinyuBattleRequest||a.WaitingOrder is null||a.WaitingOrder.Distinct().Count()!=a.WaitingOrder.Length||a.WaitingOrder.Any(c=>c is <1 or >12||!s.StoredParty.Any(p=>p.Curve==c))||a.Survivor is not(43 or 46)||s.Map!=16||s.RoomDoor is not null||s.Flying||s.X!=a.OriginX||s.Y!=a.OriginY||s.WorldPlayerGroup!=1||s.PendingFieldScript is not null||s.Dialogue is not null||s.NamekField is not null||s.GokuShipField is not null||s.PiccoloField is not null||s.StoredGravityWins is null||story.Scene is not null||story.RemainingTicks!=0||n.BodyState is not(0 or 2)||n.BodyPlayer is <0 or >1||!s.StoryFlags.Contains("quest:34")||!s.StoryFlags.Contains("quest:30"))throw new InvalidDataException("Invalid solo Ginyu owner.");
        if(a.Timer!=0||a.Frame!=(s.StoryFlags.Contains("quest:18")?data.GokuCapsule.Frames.Length:0)||!a.ActorsRelocated||a.Landing is not null||a.FieldParent is not null||a.DuoParent is not null||a.RelocatedNpcIds is not{Length:2} ids||ids[0]!=81||ids[1]!=(a.Survivor==43?83:82))throw new InvalidDataException("Invalid retained Goku arrival.");
        if(n.BodyState==2&&(n.SavedEnemyId is not(0 or 49 or 57 or 58 or 74)||n.SavedPlayerId is not(0 or 49 or 57 or 58 or 74)||n.SavedEnemyFavorite>7))throw new InvalidDataException("Invalid solo switched body state.");
        if(n.ForcedBodySwitchHandoff&&(n.BodyState!=2||n.Victory||n.Phase==PcGinyuSoloPhase.Battle&&s.Phase!=PcPhase.Defeat))
            throw new InvalidDataException("Invalid forced Ginyu exchange result.");
        if(n.Victory&&(n.Phase!=PcGinyuSoloPhase.PartyBattleRequest||n.BodyState!=0))throw new InvalidDataException("Invalid retained solo victory outcome.");
        if(n.Phase==PcGinyuSoloPhase.VictorySceneRequest&&(n.SoloOutcome is not null||n.NextEncounter!=0||s.Party.Count!=1||s.Party[0].Curve!=0))throw new InvalidDataException("Invalid solo victory request.");
        if(n.Phase==PcGinyuSoloPhase.Battle)
        {
            if(s.Phase is not(PcPhase.Battle or PcPhase.Victory or PcPhase.Defeat)||s.Battle is not{Encounter:81} b||b.Enemies.Count!=1||b.Enemies[0].FormationSlot!=0||s.Party.Count!=(b.VegetaSupportUsed?2:1)||b.VegetaSupportUsed&&!s.Party[1].IsVegetaSupport||s.Party[0].Curve!=0||n.SoloOutcome is not null||n.NextEncounter!=0||s.Party[0].BattleRage is null||b.Enemies[0].BattleRage is null||b.EscapedSlots.Count!=0)throw new InvalidDataException("Invalid Goku/Ginyu physical encounter.");
            if(n.BodyPlayer>=s.Party.Count||n.BodyState==0&&b.Enemies[0].Id!=49||n.BodyState==2&&(s.Party[0].Id is not(0 or 49 or 57 or 58)||s.Party.Count==2&&s.Party[1].Id is not(49 or 74)||b.Enemies[0].Id is not(0 or 49 or 57 or 58 or 74)))throw new InvalidDataException("Invalid Ginyu body identities.");
        }
        else if(s.Phase!=PcPhase.Field||s.Battle is not null)throw new InvalidDataException("Invalid solo Ginyu story continuation.");
        if(n.Phase is PcGinyuSoloPhase.DefeatCleanup or PcGinyuSoloPhase.PartyBattleRequest)
        {
            if(n.SoloOutcome is not{Curve:0,Hp:>0,Unavailable:false} p||!n.Victory&&p.Hp!=1||p.Hp>p.MaxHp||p.MaxHp<=0||p.Ki<0||p.Ki>p.MaxKi||p.Bp is <0 or >0xFFFFFF)throw new InvalidDataException("Invalid source solo Goku outcome.");
            if(n.Phase==PcGinyuSoloPhase.PartyBattleRequest?(n.NextEncounter!=(n.BodyState!=0?79:104)+(a.Survivor==43?1:0)||!s.Party.Select(p=>p.Curve!.Value).SequenceEqual(a.WaitingOrder)||new[]{11,28,29}.Any(f=>!s.StoryFlags.Contains("quest:"+f))):n.NextEncounter!=0||s.Party.Count!=1||s.Party[0].Hp!=1)throw new InvalidDataException("Invalid Ginyu waiting party request.");
        }
    }
}
