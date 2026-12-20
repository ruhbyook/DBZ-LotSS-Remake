using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Damage;
namespace DbzLotss.RemakeRuntime;

// The playable Jump request (source1D6=80), distinct from both real duels
// and the scripted human-training sequence10/effect63.
public static class PcJumpTrainingContext
{
    public const int Scene=14;
    public static int Select(int hp,int maxHp,int random,bool enemy)
    {
        if(hp is <0 or >65535||maxHp is <1 or >65535)throw new ArgumentOutOfRangeException(nameof(hp));
        // 85:B00A uses only the low byte of its quotient, including over-max HP.
        var health=(int)((long)hp*10/maxHp)&255;
        return 0x70|(health<4?8:health<7?4:0)|(random&2)|(enemy?1:0);
    }
    public static bool Valid(int actor,int? target,bool enemy,int action,int flags,int result,int context)
        =>PcGravityTrainingContext.Valid(actor,target,enemy,action,flags,result,context)||action==0&&flags==2&&result is >=0 and <=4&&context is >=0x70 and <=0x7B&&
          (context&1)==(enemy?1:0)&&(enemy?actor==85&&target is 0 or 1:actor is 0 or 1&&target==85);
}
public static class PcJumpTrainingAudio
{
    public static void ValidateBank(PcGameData data,PcAudioBank audio)
    {
        if(data.BattleArtwork?.Skills is not{} bank)return;
        foreach(var index in bank.Tracks.Where(t=>t.Scene==PcJumpTrainingContext.Scene).Select(t=>t.Clip).Distinct())
        {
            var motion=bank.Clips[index].Motion;if(motion.Cues.Length==0)continue;var key=PcBattleAudioPlayback.Key(motion);
            if(!audio.Contains(key))throw new InvalidDataException("Jump presentation requires its finite sound timeline.");
            var clip=audio.Clip(key);
            if(clip.LoopStart is not null||clip.Frames<(long)motion.Frames.Length*PcAudioBank.SampleRate/60||!clip.Samples.Any(s=>s!=0))
                throw new InvalidDataException("Invalid or truncated Jump presentation sound.");
        }
    }
}
public sealed partial class PcSession
{
    private static bool JumpTrainingOwner(PcSave s)
        =>s.Battle is{Encounter:26}&&s.Party.Count==1&&
          (s.Story?.Stage==PcStoryStage.KingKaiTraining&&s.Map==7&&s.Party[0].Id==0||
           s.Story?.Piccolo?.Phase==PcNamekPiccoloPhase.Training&&s.Map==1&&s.Party[0].Id==1);
    private bool RecordJumpTrainingVisual(BattleRecord actor,BattleRecord target,BattleResultState result,int random,bool enemy,int? enemyHp,int? enemyMaxHp)
    {
        if(RecordGravityTrainingVisual(actor,target,result,random,enemy,enemyHp,enemyMaxHp))return true;
        if(!JumpTrainingOwner(State)||enemyHp is null||enemyMaxHp is null||Data.BattleArtwork?.Skills is not{} bank)return false;
        var battle=State.Battle!;var e=battle.Events[^1];var kind=result.HitCount==0?0:1+Math.Min(3,result.Rank);
        var context=PcJumpTrainingContext.Select(enemyHp.Value,enemyMaxHp.Value,random,enemy);
        if(e.Kind!=PcBattleEventKind.Damage||!PcJumpTrainingContext.Valid(actor.CardId,target.CardId,enemy,actor.ActionId,2,kind,context)||
           bank.Find(actor.CardId,0,enemy,State.Flying,2,kind,context,PcJumpTrainingContext.Scene,target.CardId) is null)return false;
        (battle.SkillVisuals??=[]).Add(battle.Events.Count-1,new(0,kind,2,State.Flying,enemy?target.CardId:actor.CardId,85){Scene=PcJumpTrainingContext.Scene,Context=context,TrainingRank=checked((byte)result.Rank)});
        return true;
    }
    private static void ValidateJumpTrainingVisual(PcSave s,PcBattleEvent e,PcSkillVisual v)
    {
        if(s.Story?.Gravity?.Phase==PcGravityPhase.Training){ValidateGravityTrainingVisual(s,e,v);return;}
        if(v.TrainingRank is >4||!JumpTrainingOwner(s)||e.Actor!=0||e.Target!=0||e.Kind!=PcBattleEventKind.Damage||
           v.PlayerIdentity!=s.Party[0].Id||v.EnemyIdentity!=85||v.Air!=s.Flying||
           !PcJumpTrainingContext.Valid(e.EnemyActor?v.EnemyIdentity:v.PlayerIdentity,e.EnemyActor?v.PlayerIdentity:v.EnemyIdentity,e.EnemyActor,v.Action,v.Flags,v.Result,v.Context))
            throw new InvalidDataException("Invalid playable Jump presentation owner.");
    }
}
