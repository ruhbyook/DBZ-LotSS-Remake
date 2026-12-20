using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Damage;
namespace DbzLotss.RemakeRuntime;
public sealed partial class PcSession
{
    private void RecordSkillVisual(BattleRecord actor,BattleRecord target,BattleResultState result,bool enemy,int? displayIdentity=null,byte? playerPalettePulse=null,byte? enemyPalettePulse=null)
    {
        if(RecordNormalMenuSkillVisual(actor,target,result,enemy))return;
        if(RecordSyougekihaVisual(actor,target,result,enemy,playerPalettePulse,enemyPalettePulse))return;
        if(RecordOrdinaryBarrageVisual(actor,target,result,enemy,playerPalettePulse,enemyPalettePulse))return;
        if(!enemy&&actor.CardId==58&&actor.ActionId is 53 or 54){RecordSpiritBombVisual(actor,target,result,false);return;}
        if(State.Battle!.RaditzStage==PcRaditzStage.Held&&!enemy&&actor.CardId==1&&target.CardId==2&&actor.ActionId==9)
        {RecordRaditzSkillVisual(actor,target,grab:false);return;}
        if(actor.CardId==56&&actor.ActionId==50&&PcGiantForms.IsGiant(target.CardId))
        {RecordGiantDiscEntry(actor,target.CardId,result,enemy);return;}
        if(Data.BattleArtwork is not{Skills:{} bank} art||InKingKaiTraining||InGravityTraining||InPiccoloTraining||State.Battle!.RaditzStage==PcRaditzStage.Held||
            (art.LargeActors[actor.CardId]&128)!=0||(art.LargeActors[target.CardId]&128)!=0)return;
        var caster=displayIdentity??actor.CardId;
        if(actor.ActionId is 23 or 24 or 50){RecordProjectileEntry(actor,target,result,enemy);return;}
        var flags=BattleVisualFlags;var kind=result.HitCount==0?0:1+Math.Min(3,result.Rank);
        var context=bank.SelectContext(art,caster,actor.ActionId,target.CardId,actor.FavoriteCardStyle);
        if(bank.Find(caster,actor.ActionId,enemy,State.Flying,flags,kind,context) is null)return;
        (State.Battle.SkillVisuals??=[]).Add(State.Battle.Events.Count-1,new(actor.ActionId,kind,flags,State.Flying,enemy?target.CardId:caster,enemy?caster:target.CardId){Context=context});
    }
    private void RecordProjectileEntry(BattleRecord actor,BattleRecord target,BattleResultState result,bool enemy)
    {
        var art=Data.BattleArtwork!;var bank=art.Skills!;var flags=BattleVisualFlags;var kind=result.HitCount==0?0:1+Math.Min(3,result.Rank);
        var context=PcProjectileEntryContext.Create(art,target.CardId,actor.FavoriteCardStyle,result.HitCount,Math.Min(3,result.Rank));
        if(!PcProjectileEntryContext.Valid(actor.ActionId,kind,context)||bank.Find(actor.CardId,actor.ActionId,enemy,State.Flying,flags,kind,context,9) is null)return;
        (State.Battle!.SkillVisuals??=[]).Add(State.Battle.Events.Count-1,new(actor.ActionId,kind,flags,State.Flying,enemy?target.CardId:actor.CardId,enemy?actor.CardId:target.CardId){Scene=9,Context=context});
    }
    private void RecordContinuationVisual(BattleRecord actor,BattleRecord target,BattleResultState result,bool enemy,int continuation)
    {
        if(continuation is not(1 or 240)||continuation==240&&enemy||Data.BattleArtwork is not{Skills:{} bank} art||
            InKingKaiTraining||InGravityTraining||InPiccoloTraining||(art.LargeActors[actor.CardId]&128)!=0||(art.LargeActors[target.CardId]&128)!=0)return;
        var flags=BattleVisualFlags;var kind=1+Math.Min(3,result.Rank);var context=PcContinuationVisualContext.Create(art,target.CardId,continuation);
        if(bank.Find(actor.CardId,0,enemy,State.Flying,flags,kind,context,7) is null)return;
        (State.Battle!.SkillVisuals??=[]).Add(State.Battle.Events.Count-1,new(0,kind,flags,State.Flying,enemy?target.CardId:actor.CardId,enemy?actor.CardId:target.CardId){Scene=7,Context=context});
    }
    private void RecordProjectileVisual(BattleRecord actor,BattleRecord target,BattleResultState result,BattleResultState origin,bool enemy)
    {
        if(Data.BattleArtwork is not{Skills:{} bank} art||InKingKaiTraining||InGravityTraining||InPiccoloTraining||State.Battle!.RaditzStage==PcRaditzStage.Held||
            (art.LargeActors[actor.CardId]&128)!=0||(art.LargeActors[target.CardId]&128)!=0)return;
        // A tail cut restores the target before its retained return. Its
        // original prefix still contains the giant, not this ordinary pair.
        var events=State.Battle!.Events;var index=events.Count-1;
        if(index>0&&events[index-1].Kind==PcBattleEventKind.TailCut){RecordGiantDiscReturn(actor,target,result,origin,enemy);return;}
        if(index==0||events[index-1].Kind!=PcBattleEventKind.Damage)return;
        var flags=BattleVisualFlags;var kind=1+Math.Min(3,result.Rank);var first=origin.HitCount==0?0:1+Math.Min(3,origin.Rank);
        var context=PcProjectileVisualContext.Create(art,target.CardId,actor.FavoriteCardStyle,first,result.HitCount);
        if(!PcProjectileVisualContext.Valid(actor.ActionId,kind,context)||bank.Find(actor.CardId,actor.ActionId,enemy,State.Flying,flags,kind,context,8) is null)return;
        (State.Battle.SkillVisuals??=[]).Add(State.Battle.Events.Count-1,new(actor.ActionId,kind,flags,State.Flying,enemy?target.CardId:actor.CardId,enemy?actor.CardId:target.CardId){Scene=8,Context=context});
    }
    private void RecordSpiritBombVisual(BattleRecord actor,BattleRecord target,BattleResultState result,bool gathering)
    {
        if(actor.CardId!=58||Data.BattleArtwork is not{Skills:{} bank} art)return;
        var effect=gathering?0x59:actor.ActionId==54?0x55:0x54;
        var context=PcSpiritBombVisualContext.Create(effect,actor.FavoriteCardStyle);var flags=BattleVisualFlags;var kind=result.HitCount==0?0:1+Math.Min(3,result.Rank);
        if(bank.Find(58,actor.ActionId,false,State.Flying,flags,kind,context,6,target.CardId) is null)return;
        (State.Battle!.SkillVisuals??=[]).Add(State.Battle.Events.Count-1,new(actor.ActionId,kind,flags,State.Flying,58,target.CardId){Scene=6,Context=context});
    }
    private void RecordRaditzSkillVisual(BattleRecord actor,BattleRecord target,bool grab)
    {
        if(State.Battle!.Encounter!=5||Data.BattleArtwork is not{Skills:{} bank} art||target.CardId!=2||actor.CardId!=(grab?0:1))return;
        if(!grab&&(State.Battle.Holder is not{} holder||State.Party[holder].Id!=0))return;
        var action=grab?60:9;var scene=grab?1:2;var context=grab?0:PcSkillAnimationData.ContextFor(art,2,actor.FavoriteCardStyle);var flags=BattleVisualFlags;
        if(bank.Find(actor.CardId,action,false,State.Flying,flags,4,context,scene) is null)return;
        (State.Battle.SkillVisuals??=[]).Add(State.Battle.Events.Count-1,new(action,4,flags,State.Flying,actor.CardId,2){Context=context,Scene=scene});
    }
    private void RecordGohanSupportVisual()
    {
        var battle=State.Battle!;
        if(battle.Encounter!=5||Data.BattleArtwork is not{Skills:{} bank} art)return;
        var flags=BattleVisualFlags;
        if(bank.Find(9,61,false,State.Flying,flags,4,scene:3) is null)return;
        (battle.SkillVisuals??=[]).Add(battle.Events.Count-1,new(61,4,flags,State.Flying,9,2){Scene=3});
    }
    private void RecordYajirobeSupportVisual(int target,BattleResultState result)
    {
        var battle=State.Battle!;
        if(Data.BattleArtwork is not{Skills:{} bank} art)return;
        var flags=BattleVisualFlags;var kind=result.HitCount==0?0:1+Math.Min(3,result.Rank);
        var context=battle.RaditzStage==PcRaditzStage.Held?2:0;
        if(bank.Find(83,0,false,State.Flying,flags,kind,context,4,target) is null)return;
        (battle.SkillVisuals??=[]).Add(battle.Events.Count-1,new(0,kind,flags,State.Flying,83,target){Context=context,Scene=4});
    }
    private void RecordBodySwitchVisual(int player,int opponent,bool enemy,int state,BattleResultState result,int playerFavorite,int enemyFavorite)
    {
        if(Data.BattleArtwork is not{Skills:{} bank} art)return;
        var flags=BattleVisualFlags;var kind=result.HitCount==0?0:1+Math.Min(3,result.Rank);
        var context=PcBodySwitchVisualContext.Create(state,playerFavorite,enemyFavorite);
        if(bank.Find(enemy?opponent:player,46,enemy,State.Flying,flags,kind,context,5,enemy?player:opponent) is null)return;
        (State.Battle!.SkillVisuals??=[]).Add(State.Battle.Events.Count-1,new(46,kind,flags,State.Flying,player,opponent){Scene=5,Context=context});
    }
    private static void ValidateSkillVisuals(PcGameData d,PcSave s)
    {
        if(s.Battle?.SkillVisuals is not{} visuals)return;var b=s.Battle;
        if(d.BattleArtwork?.Skills is not{} bank)throw new InvalidDataException("Missing native skill display data.");
        foreach(var (index,v) in visuals)
        {
            if(index<0||index>=b.Events.Count||v is null)throw new InvalidDataException("Invalid native skill display record.");
            var e=b.Events[index];
            var kind=v.Scene switch{21=>v.Action==49?PcBattleEventKind.PsychoBeam:PcBattleEventKind.TimeFreeze,19=>PcBattleEventKind.Copy,15=>PcBattleEventKind.Transformation,11=>PcGiantDiscContext.Hits(v.Context)==0?PcBattleEventKind.TailCut:PcBattleEventKind.FollowUp,10=>v.Result==0?PcBattleEventKind.Damage:PcBattleEventKind.TailCut,9=>PcBattleEventKind.Damage,8=>PcBattleEventKind.FollowUp,7=>PcContinuationVisualContext.Kind(v.Context)==240?PcBattleEventKind.Pursuit:PcBattleEventKind.FollowUp,1=>PcBattleEventKind.Grab,3=>PcBattleEventKind.GohanSupport,4=>PcBattleEventKind.YajirobeSupport,5=>PcBodySwitchVisualContext.State(v.Context)==128?PcBattleEventKind.Frog:PcBattleEventKind.BodySwitch,6=>PcSpiritBombVisualContext.Gathering(v.Context)?PcBattleEventKind.SpiritCharge:PcBattleEventKind.SpiritThrow,_=>e.Action==4?PcBattleEventKind.SolarFlare:e.Action is 44 or 51?PcBattleEventKind.PowerBoost:PcBattleEventKind.Damage};
            if(e.Kind!=kind||e.Action!=v.Action||v.Result is <0 or >4||e.Missed!=(v.Scene==15?false:v.Scene==6&&PcSpiritBombVisualContext.Gathering(v.Context)?false:v.Scene==5?PcBodySwitchVisualContext.State(v.Context)==0:v.Result==0)||
                !d.Actors.Any(a=>a.Id==v.PlayerIdentity)||!d.Actors.Any(a=>a.Id==v.EnemyIdentity)||(v.Scene is <0 or >23))
                throw new InvalidDataException("Invalid native skill display records.");
            ValidateSkillPalettePulse(v);
            if(v.Scene==PcGroupedExplosionContext.Scene)ValidateGroupedExplosionVisual(d,s,b,index,e,v);
            else if(v.Scene==PcSyougekihaContext.Scene)ValidateSyougekihaVisual(d,s,b,index,e,v);
            else if(v.Scene==PcPsychoBeamContext.Scene&&v.Action==PcPsychoBeamContext.Action)ValidatePsychoBeamVisual(d,s,b,index,e,v);
            else if(v.Scene==PcTimeFreezeContext.Scene)ValidateTimeFreezeVisual(d,s,b,index,e,v);
            else if(v.Scene==PcOrdinaryBarrageContext.Scene)ValidateOrdinaryBarrageVisual(d,s,b,index,e,v);
            else if(v.Scene==PcCopyPresentationContext.Scene)ValidateCopyVisual(s,b,index,e,v);
            else if(v.Scene==PcGroupedKiContext.Scene)ValidateGroupedKiVisual(d,s,b,index,e,v);
            else if(v.Scene==PcNormalMenuSkillContext.Scene)ValidateNormalMenuSkillVisual(s,b,index,e,v);
            else if(v.Scene==PcMoonPhysicalContext.Scene)ValidateMoonPhysicalVisual(s,b,index,e,v);
            else if(v.Scene==PcMoonPresentationContext.Scene)ValidateMoonVisual(s,b,index,e,v);
            else if(v.Scene==PcJumpTrainingContext.Scene)ValidateJumpTrainingVisual(s,e,v);
            else if(v.Scene==PcSolarFlareContext.Scene)
            {
                if(!PcSolarFlareContext.Valid(e.EnemyActor?v.EnemyIdentity:v.PlayerIdentity,e.EnemyActor?v.PlayerIdentity:v.EnemyIdentity,e.EnemyActor,v.Action,v.Result,v.Context))throw new InvalidDataException("Invalid native giant-recipient Solar Flare owner.");
            }
            else if(v.Scene==PcGiantPhysicalContext.Scene)
            {
                ValidateGiantPhysicalOwner(s,b,index,e,v);
            }
            else if(v.Scene is 10 or 11)ValidateGiantDiscVisual(b,index,e,v,visuals);
            else if(v.Scene==9)
            {
                if(!PcProjectileEntryContext.Valid(v.Action,v.Result,v.Context)||(v.Context&519)!=PcProjectileEntryContext.Profile(d.BattleArtwork,e.EnemyActor?v.PlayerIdentity:v.EnemyIdentity))
                    throw new InvalidDataException("Invalid native initial-projectile owner.");
            }
            else if(v.Scene==8)
            {
                if(!PcProjectileVisualContext.Valid(v.Action,v.Result,v.Context)||PcProjectileVisualContext.Marker(v.Context)!=PcContinuationVisualContext.Family(d.BattleArtwork,e.EnemyActor?v.PlayerIdentity:v.EnemyIdentity)||index==0)
                    throw new InvalidDataException("Invalid native returning projectile owner.");
                var first=b.Events[index-1];
                if(first.Kind!=PcBattleEventKind.Damage||first.Actor!=e.Actor||first.EnemyActor!=e.EnemyActor||first.Target!=e.Target||first.Action!=e.Action||first.Ko||first.Missed!=(PcProjectileVisualContext.Origin(v.Context)==0))
                    throw new InvalidDataException("Returning projectile is missing its first attack.");
                if(visuals.TryGetValue(index-1,out var origin)&&(origin.Result!=PcProjectileVisualContext.Origin(v.Context)||origin.Flags!=v.Flags||origin.Air!=v.Air||origin.PlayerIdentity!=v.PlayerIdentity||origin.EnemyIdentity!=v.EnemyIdentity))throw new InvalidDataException("Returning projectile origin result differs.");
                if(v.Action==50&&origin?.Scene==9&&PcProjectileEntryContext.Rank(origin.Context)!=v.Result-1)throw new InvalidDataException("Returning disc did not retain its initial rank.");
            }
            else if(v.Scene==7)
            {
                if(v.Action!=0||v.Result<2||!PcContinuationVisualContext.Valid(v.Context)||PcContinuationVisualContext.Kind(v.Context)==240&&e.EnemyActor||v.Context!=PcContinuationVisualContext.Create(d.BattleArtwork,e.EnemyActor?v.PlayerIdentity:v.EnemyIdentity,PcContinuationVisualContext.Kind(v.Context)))
                    throw new InvalidDataException("Invalid native physical continuation display owner.");
            }
            else if(v.Scene==6)
            {
                if(e.EnemyActor||v.PlayerIdentity!=58||!PcSpiritBombVisualContext.Valid(v.Context,v.Action)||PcSpiritBombVisualContext.Gathering(v.Context)&&(e.Damage!=0||e.Ko))
                    throw new InvalidDataException("Invalid native Spirit Bomb display owner.");
            }
            else if(v.Scene==5)
            {
                if(v.Action!=46||!PcBodySwitchVisualContext.Valid(v.Context,v.Result)||b.BodyChange is null&&b.Encounter is not(79 or 80 or 81 or 104 or 105)||
                    b.Encounter==81&&(PcBodySwitchVisualContext.State(v.Context)!=1||v.Result!=4)||
                    (PcBodySwitchVisualContext.State(v.Context)==128?e.Kind!=PcBattleEventKind.Frog||!e.Ko:e.Ko||e.Damage!=0))
                    throw new InvalidDataException("Invalid native Body Switch display owner.");
            }
            else if(v.Scene==4)
            {
                if(e.Actor!=-1||e.EnemyActor||v.PlayerIdentity!=83||v.Action!=0||v.Context is not(0 or 2)||v.Context==2&&(b.Encounter!=5||v.EnemyIdentity!=2))
                    throw new InvalidDataException("Invalid native Yajirobe display owner.");
            }
            else
            {
                if(v.Scene!=0&&(b.Encounter!=5||e.EnemyActor||v.EnemyIdentity!=2||v.Result!=4||
                    v.Scene==1&&(v.PlayerIdentity!=0||v.Action!=60||v.Context!=0)||v.Scene==2&&(v.PlayerIdentity!=1||v.Action!=9||v.Context==0)||
                    v.Scene==3&&(v.PlayerIdentity!=9||v.Action!=61||v.Context!=0||e.Actor!=-1))||
                    v.Context!=0&&v.Context!=PcSkillAnimationData.ContextFor(d.BattleArtwork,e.EnemyActor?v.PlayerIdentity:v.EnemyIdentity,(v.Context&4)!=0?6:0))
                    throw new InvalidDataException("Invalid native staged skill display owner.");
            }
            if(bank.Find(e.EnemyActor?v.EnemyIdentity:v.PlayerIdentity,v.Action,e.EnemyActor,v.Air,v.Flags,v.Result,v.Context,v.Scene,v.Scene is 5 or 12 or 13 or 14 or 15 or 16 or 17 or 18 or 19 or 23&&e.EnemyActor?v.PlayerIdentity:v.EnemyIdentity) is null)
                throw new InvalidDataException("Missing native skill display owner.");
        }
    }
}
