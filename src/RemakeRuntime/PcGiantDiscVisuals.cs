using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Damage;
namespace DbzLotss.RemakeRuntime;
public sealed partial class PcSession
{
    private bool CanRecordGiantDisc(BattleRecord actor,int giant)
        =>actor.CardId==56&&actor.ActionId==50&&PcGiantForms.IsGiant(giant)&&Data.BattleArtwork?.Skills is not null&&
            !InKingKaiTraining&&!InGravityTraining&&!InPiccoloTraining&&State.Battle!.RaditzStage!=PcRaditzStage.Held;
    private void RecordGiantDiscEntry(BattleRecord actor,int giant,BattleResultState result,bool enemy)
    {
        if(!CanRecordGiantDisc(actor,giant))return;
        var art=Data.BattleArtwork!;var kind=result.HitCount==0?0:1+Math.Min(3,result.Rank);
        var context=PcGiantDiscContext.Create(giant,result.HitCount,Math.Min(3,result.Rank),actor.FavoriteCardStyle);var flags=BattleVisualFlags;
        if(!PcGiantDiscContext.Valid(10,50,kind,context)||art.Skills!.Find(56,50,enemy,State.Flying,flags,kind,context,10) is null)return;
        (State.Battle!.SkillVisuals??=[]).Add(State.Battle.Events.Count-1,new(50,kind,flags,State.Flying,enemy?giant:56,enemy?56:giant){Scene=10,Context=context});
    }
    private void RecordGiantDiscReturn(BattleRecord actor,BattleRecord target,BattleResultState result,BattleResultState origin,bool enemy)
    {
        var b=State.Battle!;var at=b.Events.Count-1;
        if(at==0||b.SkillVisuals?.TryGetValue(at-1,out var first)!=true||first!.Scene!=10)return;
        var giant=PcGiantDiscContext.Giant(first.Context);
        if(!CanRecordGiantDisc(actor,giant)||target.CardId!=PcGiantForms.NormalIdentity(giant)||result.HitCount!=1||
            first.Context!=PcGiantDiscContext.Create(giant,origin.HitCount,Math.Min(3,origin.Rank),actor.FavoriteCardStyle))return;
        var kind=1+Math.Min(3,result.Rank);var flags=BattleVisualFlags;
        if(!PcGiantDiscContext.Valid(11,50,kind,first.Context)||Data.BattleArtwork.Skills!.Find(56,50,enemy,State.Flying,flags,kind,first.Context,11) is null)return;
        (b.SkillVisuals??=[]).Add(at,new(50,kind,flags,State.Flying,first.PlayerIdentity,first.EnemyIdentity){Scene=11,Context=first.Context});
    }
    private static void ValidateGiantDiscVisual(PcBattleState b,int index,PcBattleEvent e,PcSkillVisual v,Dictionary<int,PcSkillVisual> visuals)
    {
        var giant=PcGiantDiscContext.Giant(v.Context);var hits=PcGiantDiscContext.Hits(v.Context);
        if(!PcGiantDiscContext.Valid(v.Scene,v.Action,v.Result,v.Context)||(e.EnemyActor?v.EnemyIdentity:v.PlayerIdentity)!=56||
            (e.EnemyActor?v.PlayerIdentity:v.EnemyIdentity)!=giant)
            throw new InvalidDataException("Invalid native giant-disc owner.");
        if(v.Scene==10)
        {
            if(hits>0&&(e.Kind!=PcBattleEventKind.TailCut||e.Damage!=0||e.Ko)||hits==0&&e.Kind!=PcBattleEventKind.Damage)
                throw new InvalidDataException("Invalid giant-disc first result.");
            return;
        }
        if(index==0||!visuals.TryGetValue(index-1,out var first)||first.Scene!=10||first.Context!=v.Context||first.Flags!=v.Flags||first.Air!=v.Air||
            first.PlayerIdentity!=v.PlayerIdentity||first.EnemyIdentity!=v.EnemyIdentity||first.Result!=(hits==0?0:v.Result))
            throw new InvalidDataException("Giant-disc return is missing its actual origin.");
        var previous=b.Events[index-1];
        if(previous.Kind!=(hits==0?PcBattleEventKind.Damage:PcBattleEventKind.TailCut)||previous.Actor!=e.Actor||previous.Target!=e.Target||
            previous.EnemyActor!=e.EnemyActor||previous.Action!=50||previous.Missed!=(hits==0)||previous.Ko||
            hits==0&&(e.Kind!=PcBattleEventKind.TailCut||e.Damage!=0||e.Ko)||hits!=0&&e.Kind!=PcBattleEventKind.FollowUp)
            throw new InvalidDataException("Giant-disc return differs from its first result.");
    }
}
