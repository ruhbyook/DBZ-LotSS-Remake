using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Damage;
namespace DbzLotss.RemakeRuntime;

public static class PcGravityTrainingContext
{
    public static bool Valid(int actor,int? target,bool enemy,int action,int flags,int result,int context)
        =>action==0&&flags==16&&result is >=0 and <=4&&context is >=0x70 and <=0x7B&&(context&1)==(enemy?1:0)&&
          (enemy?actor is >=86 and <=95&&target==57:actor==57&&target is >=86 and <=95);
}
public sealed partial class PcSession
{
    private static bool GravityTrainingPresentationOwner(PcSave s)
        =>s.Story?.Gravity is{Phase:PcGravityPhase.Training} gravity&&s.Map==61&&s.RoomDoor==158&&!s.Flying&&
          s.Party.Count==1&&s.Party[0] is{Id:57,Curve:0}&&s.Battle is{} battle&&
          gravity.Setting is >=0 and <=9&&battle.Encounter==91+gravity.Setting&&battle.Enemies.Count==1&&battle.Enemies[0].Id==86+gravity.Setting;
    private bool RecordGravityTrainingVisual(BattleRecord actor,BattleRecord target,BattleResultState result,int random,bool enemy,int? enemyHp,int? enemyMaxHp)
    {
        if(!GravityTrainingPresentationOwner(State)||enemyHp is null||enemyMaxHp is null||Data.BattleArtwork?.Skills is not{} bank)return false;
        var battle=State.Battle!;var e=battle.Events[^1];var kind=result.HitCount==0?0:1+Math.Min(3,result.Rank);
        var context=PcJumpTrainingContext.Select(enemyHp.Value,enemyMaxHp.Value,random,enemy);
        if(e.Kind!=PcBattleEventKind.Damage||!PcGravityTrainingContext.Valid(actor.CardId,target.CardId,enemy,actor.ActionId,16,kind,context)||
           bank.Find(actor.CardId,0,enemy,false,16,kind,context,PcJumpTrainingContext.Scene,target.CardId) is null)return false;
        (battle.SkillVisuals??=[]).Add(battle.Events.Count-1,new(0,kind,16,false,57,enemy?actor.CardId:target.CardId){Scene=PcJumpTrainingContext.Scene,Context=context,TrainingRank=checked((byte)result.Rank)});
        return true;
    }
    private static void ValidateGravityTrainingVisual(PcSave s,PcBattleEvent e,PcSkillVisual v)
    {
        if(v.TrainingRank is >4||!GravityTrainingPresentationOwner(s)||e.Actor!=0||e.Target!=0||e.Kind!=PcBattleEventKind.Damage||v.Air||v.PlayerIdentity!=57||
           v.EnemyIdentity!=86+s.Story!.Gravity!.Setting||
           !PcGravityTrainingContext.Valid(e.EnemyActor?v.EnemyIdentity:v.PlayerIdentity,e.EnemyActor?v.PlayerIdentity:v.EnemyIdentity,e.EnemyActor,v.Action,v.Flags,v.Result,v.Context))
            throw new InvalidDataException("Invalid ship gravity presentation owner.");
    }
}
