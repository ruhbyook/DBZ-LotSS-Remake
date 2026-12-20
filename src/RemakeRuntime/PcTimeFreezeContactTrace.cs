using System.Text.Json;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Damage;

namespace DbzLotss.RemakeRuntime;

// Immutable nonsaved observations; selected records are JSON snapshots rather
// than mutable references into the combat transaction.
public sealed record PcTimeFreezeContactTrace(int EventIndex,int PlayerIndex,int EnemyIndex,int EnemyFormation,bool EnemyCast,bool Grouped,
    int Map,int Flags,bool Air,int Action,int RawHits,int RawRank,int RawDamage,int Modifier,int Latch,int Staged,
    string ActorBeforeJson,string TargetBeforeJson,string PartyBeforeJson,string EnemiesBeforeJson)
{
    public string TargetAfterJson {get;init;}="";
    public PcBattleEvent? Event {get;init;}
}

public sealed partial class PcSession
{
    private List<PcTimeFreezeContactTrace>? timeFreezeContactTrace;
    public IReadOnlyList<PcTimeFreezeContactTrace> CommitRoundWithTimeFreezeTrace(IReadOnlyList<PcOrder> orders)
    {
        if(InBountyCourse&&!State.Story!.OptionalTraining!.ChoosingCards)throw new InvalidOperationException("Choose Atk before selecting course cards.");
        var contacts=new List<PcTimeFreezeContactTrace>();var candidate=new PcSession(Content,JsonSerializer.Deserialize<PcSave>(Save())!){timeFreezeContactTrace=contacts};
        candidate.ResolveRound(orders);State=candidate.State;return Array.AsReadOnly(contacts.ToArray());
    }
    private PcTimeFreezeContactTrace? CaptureTimeFreezeContact(BattleRecord[] players,BattleRecord[] enemies,int actor,bool enemy,int target,BattleResultState result,int modifier,byte latch,byte staged,bool grouped)
    {
        if(timeFreezeContactTrace is null)return null;var battle=State.Battle!;
        return new(battle.Events.Count,enemy?target:actor,enemy?actor:target,battle.Enemies[enemy?actor:target].FormationSlot,enemy,grouped,
            State.Map,Data.BattleArtwork is{} art?art.MapFlags[State.Map]:-1,State.Flying,34,result.HitCount,result.Rank,result.Damage24,modifier,latch,staged,
            JsonSerializer.Serialize((enemy?enemies:players)[actor]),JsonSerializer.Serialize((enemy?players:enemies)[target]),JsonSerializer.Serialize(players),JsonSerializer.Serialize(enemies));
    }
    private void CompleteTimeFreezeContact(PcTimeFreezeContactTrace? before,BattleRecord target)
    {
        if(before is null)return;var battle=State.Battle!;var e=battle.Events[^1];
        if(battle.Events.Count-1!=before.EventIndex||e is not{Action:34,Kind:PcBattleEventKind.TimeFreeze})throw new InvalidDataException("Time Freeze observation lost its contact boundary.");
        timeFreezeContactTrace!.Add(before with{TargetAfterJson=JsonSerializer.Serialize(target),Event=e});
    }
}
