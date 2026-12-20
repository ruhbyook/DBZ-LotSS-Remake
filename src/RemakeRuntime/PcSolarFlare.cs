using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Damage;
namespace DbzLotss.RemakeRuntime;

public static class PcSolarFlareContext
{
    public const int Scene=13;
    // Source skill-table resolution, including later ordinary forms.
    public static IReadOnlyList<int> Casters {get;}=Array.AsReadOnly(new[]{0,10,11,57,58,59,65,67,68,71,98});
    public static bool Valid(int actor,int? recipient,bool enemy,int action,int result,int context)
        =>Casters.Contains(actor)&&recipient is 16 or 17 or 77&&action==4&&result is 0 or 3&&context is 1 or 5;
    internal static bool ReceiptOnly(PcBattleState battle,int index)
    {
        if((uint)index>=battle.Events.Count||battle.SkillVisuals is null||battle.Events[index] is not{Kind:PcBattleEventKind.SolarFlare,Action:4} current)return false;
        // 05:8887 suppresses the cast stream for subsequent grouped contacts.
        // The first source-qualified display entry proves this cast already ran;
        // old banks/saves without that entry retain their existing fallback.
        var priorDisplay=false;
        for(var at=index-1;at>=0;at--)
        {
            var prior=battle.Events[at];
            if(prior.Kind==PcBattleEventKind.GroupAttack)return priorDisplay&&prior.Action==4&&prior.Actor==current.Actor&&prior.EnemyActor==current.EnemyActor;
            if(prior.Actor==current.Actor&&prior.EnemyActor==current.EnemyActor&&prior.Kind==PcBattleEventKind.SolarFlare&&
                battle.SkillVisuals.TryGetValue(at,out var visual)&&visual.Action==4)priorDisplay=true;
        }
        return false;
    }
}
public sealed partial class PcSession
{
    private void RecordSolarFlareVisual(BattleRecord actor,BattleRecord target,BattleResultState result,bool enemy,bool grouped)
    {
        if(grouped&&(actor.Control&0x70)==0x70)return;
        if(Data.BattleArtwork is not{Skills:{} bank} art||InKingKaiTraining||InGravityTraining||InPiccoloTraining||
            State.Battle!.RaditzStage==PcRaditzStage.Held||(art.LargeActors[actor.CardId]&128)!=0)return;
        if((art.LargeActors[target.CardId]&128)==0){RecordSkillVisual(actor,target,result,enemy);return;}
        var kind=result.HitCount==0?0:3;var context=1|(actor.FavoriteCardStyle==6?4:0);var flags=BattleVisualFlags;
        if(!PcSolarFlareContext.Valid(actor.CardId,target.CardId,enemy,4,kind,context)||bank.Find(actor.CardId,4,enemy,State.Flying,flags,kind,context,PcSolarFlareContext.Scene,target.CardId) is null)return;
        (State.Battle.SkillVisuals??=[]).Add(State.Battle.Events.Count-1,new(4,kind,flags,State.Flying,enemy?target.CardId:actor.CardId,enemy?actor.CardId:target.CardId){Context=context,Scene=PcSolarFlareContext.Scene});
    }
}
