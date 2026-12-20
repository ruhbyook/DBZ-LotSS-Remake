using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Damage;
namespace DbzLotss.RemakeRuntime;

public static class PcGiantPhysicalContext
{
    public const int Scene=12;
    public static bool Normal(int identity)=>identity is 0 or 1 or 9 or 10 or 11 or 12 or 13 or 57 or 58;
    public static int Hits(int context)=>context&7;
    public static int Rank(int context)=>(context>>3)&3;
    public static bool Strong(int context)=>(context&32)!=0;
    public static int Create(int hits,int rank,bool strong)=>hits|(rank<<3)|(strong?32:0);
    public static bool Valid(int actor,int? target,bool enemy,int action,int result,int context)=>(enemy?actor==17&&Normal(target??-1):Normal(actor)&&target==17)&&action==0&&context is >=0 and <64&&Hits(context)<=4&&result==(Hits(context)==0?0:1+Rank(context));
}
public static class PcGiantPhysicalAudio
{
    public static void ValidateBank(PcGameData data,PcAudioBank audio)
    {
        if(data.BattleArtwork?.Skills is not{} bank)return;
        foreach(var index in bank.Tracks.Where(t=>t.Scene==PcGiantPhysicalContext.Scene).Select(t=>t.Clip).Distinct())
        {
            var motion=bank.Clips[index].Motion;if(motion.Cues.Length==0)continue;var id=PcBattleAudioPlayback.Key(motion);
            if(!audio.Contains(id))throw new InvalidDataException("Oozaru physical content requires its matching finite sound cues.");
            var clip=audio.Clip(id);
            if(clip.LoopStart is not null||clip.Frames<(long)motion.Frames.Length*PcAudioBank.SampleRate/60||!clip.Samples.Any(s=>s!=0))throw new InvalidDataException("Invalid finite Oozaru physical audio or truncated animation interval.");
        }
    }
}
public sealed partial class PcSession
{
    private static void ValidateGiantPhysicalOwner(PcSave state,PcBattleState battle,int index,PcBattleEvent e,PcSkillVisual visual)
    {
        if(!PcGiantPhysicalContext.Normal(visual.PlayerIdentity)||visual.EnemyIdentity!=17||!PcGiantPhysicalContext.Valid(e.EnemyActor?visual.EnemyIdentity:visual.PlayerIdentity,e.EnemyActor?visual.PlayerIdentity:visual.EnemyIdentity,e.EnemyActor,visual.Action,visual.Result,visual.Context))throw new InvalidDataException("Invalid native Oozaru physical display owner.");
        var player=e.EnemyActor?e.Target:e.Actor;var enemy=e.EnemyActor?e.Actor:e.Target;
        if(battle.Hud is{} hud)
        {
            // Use the body at this contact, including earlier round forms.
            if(hud.Frames is null||(uint)index>=hud.Frames.Count||hud.Frames[index] is not{} frame||frame.Party is null||frame.Enemies is null||(uint)player>=frame.Party.Length||(uint)enemy>=frame.Enemies.Length||frame.Party[player] is not{} p||frame.Enemies[enemy] is not{} foe||p.Id!=visual.PlayerIdentity||foe.Id!=visual.EnemyIdentity)throw new InvalidDataException("Oozaru display differs from its recorded event fighter.");
        }
        else
        {
            if((uint)player>=state.Party.Count||(uint)enemy>=battle.Enemies.Count)throw new InvalidDataException("Oozaru display has no event fighter.");
            // Completed rounds retire HUD snapshots. Retain only explicitly
            // recorded later transitions; never substitute another party slot.
            var later=battle.Events.Skip(index+1);var actor=state.Party[player];
            var samePlayer=actor.Id==visual.PlayerIdentity||actor.Curve==0&&
                (actor.Id==58&&visual.PlayerIdentity==57&&later.Any(v=>!v.EnemyActor&&v.Actor==player&&v.Kind==PcBattleEventKind.PowerBoost&&v.Action==51)||
                 actor.Id==57&&visual.PlayerIdentity==58&&later.Any(v=>!v.EnemyActor&&v.Actor==player&&v.Kind==PcBattleEventKind.PowerRestored));
            var sameEnemy=battle.Enemies[enemy].Id==visual.EnemyIdentity||battle.Enemies[enemy].Id==15&&
                later.Any(v=>!v.EnemyActor&&v.Target==enemy&&v.Kind==PcBattleEventKind.TailCut);
            if(!samePlayer||!sameEnemy)throw new InvalidDataException("Oozaru display differs from its event fighter.");
        }
    }
    private bool RecordGiantPhysicalVisual(BattleRecord actor,BattleRecord target,BattleResultState result,bool enemy)
    {
        // 05:AED7 selects6D for a special active body,6E for its target.
        // Preserve other large layouts until their actual source is qualified.
        if((enemy?actor.CardId!=17||!PcGiantPhysicalContext.Normal(target.CardId):!PcGiantPhysicalContext.Normal(actor.CardId)||target.CardId!=17)||result.HitCount is <0 or >4||Data.BattleArtwork?.Skills is not{} skills||State.Battle!.Events[^1].Kind!=PcBattleEventKind.Damage)return false;
        var flags=BattleVisualFlags;var rank=Math.Min(3,result.Rank);var kind=result.HitCount==0?0:1+rank;
        var context=PcGiantPhysicalContext.Create(result.HitCount,rank,actor.BaseBattlePower>=10000&&target.BaseBattlePower>=10000);
        if(skills.Find(actor.CardId,0,enemy,State.Flying,flags,kind,context,PcGiantPhysicalContext.Scene,target.CardId) is null)return false;
        (State.Battle.SkillVisuals??=[]).Add(State.Battle.Events.Count-1,new(0,kind,flags,State.Flying,enemy?target.CardId:actor.CardId,17){Scene=PcGiantPhysicalContext.Scene,Context=context});return true;
    }
}
