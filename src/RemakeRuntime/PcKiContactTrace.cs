using System.Text.Json;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Damage;

namespace DbzLotss.RemakeRuntime;

// Immutable, nonsaved observations of an already chosen primary contact.
// This describes resolution; it cannot select an action or change its result.
public sealed record PcKiContactTrace(int EventIndex,int Actor,int Target,int CasterIdentity,int TargetIdentity,int EnemyFormation,
    int Map,int Flags,bool Air,int Action,int RawHits,int Rank,int Modifier,int FlowFlags,int CardAttack,int CardDefense,
    int CasterFavorite,int TargetFavorite,int Metadata,int Scale,int Damage,bool Missed,bool Ko)
{
    public int RawDamage {get;init;}
    public byte Latch {get;init;}
    public byte Staged {get;init;}
    // Immutable observations of the physical rows immediately before contact.
    // These strings belong only to the returned trace, never to PcSave.
    public string? PlayerRecordsJson {get;init;}
    public string? EnemyRecordsJson {get;init;}
}

public sealed partial class PcSession
{
    private List<PcKiContactTrace>? kiContactTrace;

    // Same detached transaction as CommitRound. The private trace sink belongs
    // to the detached candidate, is never saved, and is not exposed to callers.
    // Ordinary CommitRound keeps its existing ABI and no trace sink.
    public IReadOnlyList<PcKiContactTrace> CommitRoundWithKiTrace(IReadOnlyList<PcOrder> orders)
    {
        if(InBountyCourse&&!State.Story!.OptionalTraining!.ChoosingCards)throw new InvalidOperationException("Choose Atk before selecting course cards.");
        var contacts=new List<PcKiContactTrace>();
        var candidate=new PcSession(Content,JsonSerializer.Deserialize<PcSave>(Save())!){kiContactTrace=contacts};
        candidate.ResolveRound(orders);State=candidate.State;
        return Array.AsReadOnly(contacts.ToArray());
    }

    private void RecordKiContactTrace(BattleRecord actor,BattleRecord target,BattleResultState result,int effectiveModifier,byte latch,byte staged,string? playerRecordsJson,string? enemyRecordsJson)
    {
        if(kiContactTrace is null)return;
        var battle=State.Battle!;var index=battle.Events.Count-1;var e=battle.Events[index];
        if(e.Kind!=PcBattleEventKind.Damage||e.EnemyActor||e.Action is not(1 or 3 or 7))throw new InvalidDataException("Invalid ordinary Ki trace boundary.");
        // Evaluate is the same pure latch reader already used by this contact;
        // it does not advance either random state. This is chosen-only flow.
        var flow=AttackScaleSetup.Evaluate(e.Action,(CardBattlePowerAttribute(target.CardId)&128)!=0,staged,latch,0).FlowFlags;
        kiContactTrace.Add(new(index,e.Actor,e.Target,actor.CardId,target.CardId,battle.Enemies[e.Target].FormationSlot,
            State.Map,Data.BattleArtwork is{} art?art.MapFlags[State.Map]:-1,State.Flying,e.Action,result.HitCount,result.Rank,effectiveModifier,flow,
            actor.CardAttack,actor.CardDefense,actor.FavoriteCardStyle,target.FavoriteCardStyle,actor.ActionMetadata,actor.ActionScale,e.Damage,e.Missed,e.Ko)
            {RawDamage=result.Damage24,Latch=latch,Staged=staged,PlayerRecordsJson=playerRecordsJson,EnemyRecordsJson=enemyRecordsJson});
    }
}
