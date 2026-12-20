using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Damage;

namespace DbzLotss.RemakeRuntime;

public static class PcNormalMenuSkillContext
{
    public const int Scene=17;
    public static int Create(int hits,int rank,int modifier)=>hits|(rank<<3)|(modifier<<4);
    public static int Hits(int context)=>context&7;
    public static int Rank(int context)=>context>>3&1;
    public static int Modifier(int context)=>context>>4;
    public static int[] Modifiers(int action,int hits)=>hits==0?[1]:action==1?[0]:[1,2,3,4];
    public static bool Pair(int actor,int action)=>actor==0&&action is 1 or 3||actor==1&&action==7;
    public static bool Valid(int actor,int? recipient,bool enemy,bool air,int flags,int action,int result,int context)
        =>Pair(actor,action)&&recipient==2&&!enemy&&!air&&flags==0&&context is >=0 and <=76&&Hits(context)<=4&&Modifiers(action,Hits(context)).Contains(Modifier(context))&&result==(Hits(context)==0?0:1+Rank(context));
    public static bool Owner(PcSave state)=>state is{Map:0,RoomDoor:null,Flying:false,Story.Stage:PcStoryStage.RaditzBattle,Battle:{Encounter:5,RaditzStage:PcRaditzStage.Free}};
    // Exact finite clocks/cue order from corrected source14339. The raw
    // hit/rank/modifier selector stays saved even when source images alias.
    public static (int Frames,PcMotionCue[] Cues) Profile(int action,int hits,int rank,int modifier)
        =>(action is 3 or 7?3:action,hits==0?0:1,hits==0?0:rank,modifier) switch
        {
            (1,0,0,1)=>(296,[new(86,7),new(235,135),new(235,4)]),
            (1,1,0,0)=>(260,[new(86,7),new(235,135),new(239,20)]),
            (1,1,1,0)=>(260,[new(86,7),new(235,135),new(235,8),new(235,29)]),
            (3,0,0,1)=>(553,[new(43,21),new(78,21),new(113,21),new(148,21),new(237,18),new(349,146),new(351,18),new(406,146),new(408,18),new(463,146),new(465,18),new(492,4),new(528,146)]),
            (3,1,0,1)=>(533,[new(43,21),new(78,21),new(113,21),new(148,21),new(237,18),new(349,146),new(351,18),new(406,146),new(408,18),new(463,146),new(465,18),new(492,20),new(493,146)]),
            (3,1,0,2)=>(548,[new(43,21),new(78,21),new(113,21),new(148,21),new(237,18),new(349,146),new(351,18),new(406,146),new(408,18),new(435,20),new(436,146),new(480,18),new(507,20),new(508,146)]),
            (3,1,0,3)=>(563,[new(43,21),new(78,21),new(113,21),new(148,21),new(237,18),new(349,146),new(351,18),new(378,20),new(379,146),new(423,18),new(450,20),new(451,146),new(495,18),new(522,20),new(523,146)]),
            (3,1,0,4)=>(575,[new(43,21),new(78,21),new(113,21),new(148,21),new(237,18),new(318,20),new(322,146),new(363,18),new(390,20),new(391,146),new(435,18),new(462,20),new(463,146),new(507,18),new(534,20),new(535,146)]),
            (3,1,1,1)=>(628,[new(43,21),new(78,21),new(113,21),new(148,21),new(237,18),new(349,146),new(351,18),new(406,146),new(408,18),new(463,146),new(465,18),new(492,146),new(492,30),new(528,146)]),
            (3,1,1,2)=>(637,[new(43,21),new(78,21),new(113,21),new(148,21),new(237,18),new(349,146),new(351,18),new(406,146),new(408,18),new(436,146),new(474,18),new(501,146),new(501,30),new(502,146)]),
            (3,1,1,3)=>(646,[new(43,21),new(78,21),new(113,21),new(148,21),new(237,18),new(349,146),new(351,18),new(379,146),new(417,18),new(445,146),new(483,18),new(510,146),new(510,30),new(511,146)]),
            (3,1,1,4)=>(652,[new(43,21),new(78,21),new(113,21),new(148,21),new(237,18),new(322,146),new(357,18),new(385,146),new(423,18),new(451,146),new(489,18),new(516,146),new(516,30),new(517,146)]),
            _=>throw new ArgumentException("Unqualified normal-menu source modifier profile.")
        };
    public static void Validate(PcGameData data)
    {
        if(data.BattleArtwork?.Skills is not{} bank)return;var tracks=bank.Tracks.Where(t=>t.Scene==Scene).ToArray();if(tracks.Length==0)return;
        if(data.BattleArtwork.MapFlags[0]!=0||tracks.Length!=78||tracks.Any(t=>!Valid(t.Actor,t.Target,t.Enemy,t.Air,t.Flags,t.Action,t.Result,t.Context)))throw new InvalidDataException("Invalid/partial free-Raditz menu animation family.");
        foreach(var (actor,action) in new[]{(0,1),(0,3),(1,7)})foreach(var hits in Enumerable.Range(0,5))foreach(var rank in new[]{0,1})foreach(var modifier in Modifiers(action,hits))
        {
            var matches=tracks.Where(t=>t.Actor==actor&&t.Action==action&&t.Context==Create(hits,rank,modifier)).ToArray();
            if(matches.Length!=1)throw new InvalidDataException("Missing/duplicate actual normal-menu selector.");
            var clip=bank.Clips[matches[0].Clip];var profile=Profile(action,hits,rank,modifier);PcMotionAudioReleaseData.ValidateReleaseBound(clip.Motion);
            if(clip.Motion.Frames.Length!=profile.Frames||!clip.Motion.Cues.SequenceEqual(profile.Cues)||clip.Visuals.Frames.Any(f=>f.LeftColumns!=0||f.RightColumns!=0||f.TerrainMask!=0||f.Overlays.Length!=1||f.Fills is not[{ }]))throw new InvalidDataException("Normal-menu scene must own complete source arena and exact finite source clock/sound.");
        }
    }
}

public static class PcNormalMenuSkillAudio
{
    public static void ValidateBank(PcGameData data,PcAudioBank audio)
    {
        if(data.BattleArtwork?.Skills is not{} bank)return;
        foreach(var index in bank.Tracks.Where(t=>t.Scene==PcNormalMenuSkillContext.Scene).Select(t=>t.Clip).Distinct())
        {
            var motion=bank.Clips[index].Motion;var key=PcBattleAudioPlayback.Key(motion);if(!audio.Contains(key))throw new InvalidDataException("Normal-menu animation requires its matching finite sound phrase.");
            var clip=audio.Clip(key);var release=PcMotionAudioReleaseData.Release(motion);PcMotionAudioReleaseData.ValidateReleaseBound(motion);
            // Exact qualified finite PCM, including its natural audible tail
            // and stationary quiet padding. The optional native sound owner
            // carries that tail after the picture/event boundary.
            if(clip.LoopStart is not null||clip.Frames!=release.PcmFrames||!clip.Samples.Any(s=>s!=0)||clip.Samples.Skip(release.NonzeroEnd*2).Any(s=>s!=0)||
                clip.Samples[(release.NonzeroEnd-1)*2]==0&&clip.Samples[(release.NonzeroEnd-1)*2+1]==0)throw new InvalidDataException("Invalid qualified normal-menu finite PCM release.");
        }
    }
}

public sealed partial class PcSession
{
    private bool RecordNormalMenuSkillVisual(BattleRecord actor,BattleRecord target,BattleResultState result,bool enemy)
    {
        if(enemy||!PcNormalMenuSkillContext.Owner(State)||target.CardId!=2||!PcNormalMenuSkillContext.Pair(actor.CardId,actor.ActionId)||result.HitCount is <0 or >4||result.Rank is <0 or >1||
            State.Battle!.Events[^1].Kind!=PcBattleEventKind.Damage||Data.BattleArtwork is not{Skills:{} bank} art||art.MapFlags[0]!=0)return false;
        var kind=result.HitCount==0?0:1+result.Rank;var modifier=result.HitCount==0?1:State.Battle.RetainedAttackModifier;var context=PcNormalMenuSkillContext.Create(result.HitCount,result.Rank,modifier);
        if(!PcNormalMenuSkillContext.Valid(actor.CardId,2,false,false,0,actor.ActionId,kind,context))return false;
        if(bank.Find(actor.CardId,actor.ActionId,false,false,0,kind,context,PcNormalMenuSkillContext.Scene,2) is null)return false;
        (State.Battle.SkillVisuals??=[]).Add(State.Battle.Events.Count-1,new(actor.ActionId,kind,0,false,actor.CardId,2){Scene=PcNormalMenuSkillContext.Scene,Context=context});return true;
    }
    private static void ValidateNormalMenuSkillVisual(PcSave state,PcBattleState battle,int index,PcBattleEvent e,PcSkillVisual visual)
    {
        if(!PcNormalMenuSkillContext.Owner(state)||e.EnemyActor||e.Target!=0||e.Kind!=PcBattleEventKind.Damage||e.Action!=visual.Action||
            !PcNormalMenuSkillContext.Valid(visual.PlayerIdentity,visual.EnemyIdentity,e.EnemyActor,visual.Air,visual.Flags,visual.Action,visual.Result,visual.Context)||
            (uint)e.Actor>=state.Party.Count||battle.Enemies.Count!=1)throw new InvalidDataException("Invalid free-Raditz normal-menu saved owner.");
        if(battle.Hud is{} hud)
        {
            if(hud.Frames is null||(uint)index>=hud.Frames.Count||hud.Frames[index] is not{} frame||frame.Party is null||(uint)e.Actor>=frame.Party.Length||
                frame.Party[e.Actor].Id!=visual.PlayerIdentity||frame.Enemies is not[{Id:2}])throw new InvalidDataException("Normal-menu display differs from its recorded fighter slots.");
        }
        else if(state.Party[e.Actor].Id!=visual.PlayerIdentity||state.Party[e.Actor].Curve!=(visual.PlayerIdentity==0?0:2)||battle.Enemies[0].Id!=2)
            throw new InvalidDataException("Normal-menu display has no actual historical Goku/Piccolo and Raditz pair.");
    }
}
