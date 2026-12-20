using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Damage;
namespace DbzLotss.RemakeRuntime;
public sealed partial class PcSession
{
    private void RecordPhysicalVisual(BattleRecord actor,BattleRecord target,BattleResultState result,int random,long power,long opposingPower,bool enemy,int? jumpEnemyHp=null,int? jumpEnemyMaxHp=null)
    {
        if(RecordJumpTrainingVisual(actor,target,result,random,enemy,jumpEnemyHp,jumpEnemyMaxHp))return;
        if(RecordMoonPhysicalVisual(actor,target,result,enemy))return;
        if(!InKingKaiTraining&&!InGravityTraining&&!InPiccoloTraining&&RecordGiantPhysicalVisual(actor,target,result,enemy))return;
        if(Data.BattleArtwork is not{Motion:{} bank} art||InKingKaiTraining||InGravityTraining||InPiccoloTraining||
            (art.LargeActors[actor.CardId]&128)!=0||(art.LargeActors[target.CardId]&128)!=0)return;
        var flags=BattleVisualFlags;var effect=bank.SelectEffect(actor.Level,actor.CardAttack,random,State.Flying,flags,(int)power,(int)opposingPower);
        var kind=result.HitCount==0?0:1+Math.Min(3,result.Rank);
        var visual=new PcPhysicalVisual(effect,kind,flags,State.Flying,actor.BaseBattlePower>=10000&&target.BaseBattlePower>=10000,
            enemy?target.CardId:actor.CardId,enemy?actor.CardId:target.CardId);
        (State.Battle!.PhysicalVisuals??=[]).Add(State.Battle.Events.Count-1,visual);
    }
    private static void ValidatePhysicalVisuals(PcGameData d,PcSave s)
    {
        if(s.Battle?.PhysicalVisuals is not{} visuals)return;
        var b=s.Battle;
        if(d.BattleArtwork?.Motion is null||visuals.Any(pair=>pair.Key<0||pair.Key>=b.Events.Count||pair.Value is null||
            b.Events[pair.Key].Kind is not(PcBattleEventKind.Damage or PcBattleEventKind.Counterattack)||b.Events[pair.Key].Action!=0||pair.Value.Result is <0 or >4||
            b.Events[pair.Key].Missed!=(pair.Value.Result==0)||pair.Value.Effect is <0 or >20||pair.Value.Flags is <0 or >255||
            !d.Actors.Any(a=>a.Id==pair.Value.PlayerIdentity)||!d.Actors.Any(a=>a.Id==pair.Value.EnemyIdentity)))
            throw new InvalidDataException("Invalid native physical display records.");
    }
}
