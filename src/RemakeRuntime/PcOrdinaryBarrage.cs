using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Damage;

namespace DbzLotss.RemakeRuntime;

// Source20 is a shared default-geometry class, not actor0's body. Historical
// fighter identities, pose offsets, colors, shadows and arena remain native.
public static class PcOrdinaryBarrageContext
{
    public const int Scene=20;
    public const int DefaultClass=0;
    public static int Hits(int context)=>context&7;
    public static int RawRank(int context)=>(context>>3)&7;
    public static int Modifier(int context)=>(context>>6)&7;
    public static int Palette(int context)=>context>>9;
    public static int Create(int hits,int rank,int modifier,int palette)=>hits|(rank<<3)|(modifier<<6)|(palette<<9);
    public static int Result(int hits,int rank)=>hits==0?0:1+Math.Min(3,rank);
    public static bool Valid(int actor,int? target,bool enemy,bool air,int flags,int action,int result,int context)
        =>actor==DefaultClass&&target is null&&!enemy&&!air&&flags is 0 or 1&&(action==3||action==7&&flags==1&&Palette(context)==2)&&context>=0&&Hits(context)<=4&&RawRank(context)<=4&&Modifier(context) is >=1 and <=4&&Palette(context)<16&&
          (Hits(context)!=0||Modifier(context)==1)&&result==Result(Hits(context),RawRank(context));
    public static bool Bodies(PcGameData data,int actor,int recipient)=>Bodies(data,actor,recipient,3);
    public static bool Bodies(PcGameData data,int actor,int recipient,int action)
    {
        var art=data.BattleArtwork!;
        // State34 comes from1ECB09 and is the native pose family. 0D8200's
        // low bits are another identity mapping, not this branch predicate.
        if((uint)actor>=106||(uint)recipient>=106||(art.LargeActors[actor]&128)!=0||(art.LargeActors[recipient]&128)!=0||
            art.Poses!.Families[actor] is 3 or 25 or 26||art.Poses.Families[recipient] is 19 or 20)return false;
        var skills=data.Actor(actor).Skills;
        return action switch
        {
            3=>skills.Any(s=>s.Selector==3||s.Selector is 0x38 or 0x39&&skills.Any(next=>next.Slot==s.Slot+1)),
            7=>skills.Any(s=>s.Selector==7||s.Selector==0x3A&&skills.Any(next=>next.Slot==s.Slot+1)),
            _=>false
        };
    }
    public static bool BodyImages(PcGameData data,PcSkillClip clip,int actor,int recipient)
    {
        var poses=new HashSet<string>(StringComparer.Ordinal);
        for(var frame=0;frame<clip.Motion.Frames.Length;frame++)
        {
            var motion=clip.Motion.Frames[frame];var visual=clip.Visuals.Frames[frame];
            if(visual.LeftColumns!=0)poses.Add($"actors/{actor}/{motion.LeftPose}");if(visual.RightColumns!=0)poses.Add($"actors/{recipient}/{motion.RightPose}");
        }
        return poses.All(id=>data.Images.Any(image=>image.Id==id));
    }
    public static void Validate(PcGameData data)
    {
        if(data.BattleArtwork?.Skills is not{} bank)return;
        foreach(var track in bank.Tracks.Where(t=>t.Scene==Scene))
        {
            if(!Valid(track.Actor,track.Target,track.Enemy,track.Air,track.Flags,track.Action,track.Result,track.Context)||Palette(track.Context)>=data.BattleArtwork.Motion!.Visuals!.StyleCount)throw new InvalidDataException("Invalid canonical ordinary-barrage class selector.");
            var clip=bank.Clips[track.Clip];PcMotionAudioReleaseData.ValidateReleaseBound(clip.Motion);
            if(clip.Motion.Frames.Length<159||clip.Visuals.Frames.Any(f=>f.Overlays.Length!=1||f.Fills.Length!=1||f.TerrainMask is not(0 or 4 or 8 or 12))||
                !clip.Visuals.Frames.Any(f=>f.LeftColumns!=0)||!clip.Visuals.Frames.Any(f=>f.RightColumns!=0))throw new InvalidDataException("Ordinary barrage requires source components and native body bindings.");
            // The source begins with the live/hidden field backdrop. The
            // first explicit palette upload claims its later source color.
            if(clip.Visuals.Frames[0].Fills[0] is not null)throw new InvalidDataException("Ordinary barrage baked the initial venue backdrop.");
            if(RawRank(track.Context)==4)
            {
                var paired=Create(Hits(track.Context),3,Modifier(track.Context),Palette(track.Context));
                if(!bank.Tracks.Any(t=>t.Scene==Scene&&t.Actor==DefaultClass&&t.Target is null&&t.Action==track.Action&&t.Flags==track.Flags&&t.Enemy==track.Enemy&&t.Air==track.Air&&t.Context==paired&&t.Result==Result(Hits(track.Context),3)&&t.Clip==track.Clip))
                    throw new InvalidDataException("Raw-rank4 requires its independently equal rank3 component clip.");
            }
        }
    }
}

public static class PcOrdinaryBarrageAudio
{
    public static void ValidateBank(PcGameData data,PcAudioBank audio)
    {
        if(data.BattleArtwork?.Skills is not{} bank)return;
        foreach(var index in bank.Tracks.Where(t=>t.Scene==PcOrdinaryBarrageContext.Scene).Select(t=>t.Clip).Distinct())
        {
            var motion=bank.Clips[index].Motion;var cue=PcBattleAudioPlayback.Key(motion);if(!audio.Contains(cue))throw new InvalidDataException("Ordinary barrage requires its exact qualified finite sound phrase.");
            var clip=audio.Clip(cue);var profile=PcMotionAudioReleaseData.Release(motion);PcMotionAudioReleaseData.ValidateReleaseBound(motion);
            if(clip.LoopStart is not null||clip.Frames!=profile.PcmFrames||!clip.Samples.Any(s=>s!=0)||clip.Samples.Skip(profile.NonzeroEnd*2).Any(s=>s!=0)||
                clip.Samples[(profile.NonzeroEnd-1)*2]==0&&clip.Samples[(profile.NonzeroEnd-1)*2+1]==0)throw new InvalidDataException("Invalid ordinary-barrage finite release clock.");
        }
    }
}

public sealed partial class PcSession
{
    private bool RecordOrdinaryBarrageVisual(BattleRecord actor,BattleRecord target,BattleResultState result,bool enemy,byte? playerPalettePulse,byte? enemyPalettePulse)
    {
        if(enemy||actor.ActionId is not(3 or 7)||(actor.ActionId==7&&actor.FavoriteCardStyle==6)||target.FavoriteCardStyle==6||State.Flying||State.Battle is not{} battle||battle.RaditzStage==PcRaditzStage.Held||
            InKingKaiTraining||InGravityTraining||InPiccoloTraining||result.HitCount is <0 or >4||result.Rank is <0 or >4||
            Data.BattleArtwork is not{Skills:{} bank} art||!PcOrdinaryBarrageContext.Bodies(Data,actor.CardId,target.CardId,actor.ActionId)||
            battle.Events.Count==0||battle.Events[^1] is not{Kind:PcBattleEventKind.Damage,EnemyActor:false} e||e.Action!=actor.ActionId)return false;
        // SelectionFinish precedes result cleanup for both barrage actions.
        if(playerPalettePulse is null||enemyPalettePulse is null)return false;
        var flags=BattleVisualFlags;var palette=art.Motion!.Visuals!.PaletteStyles[actor.CardId];var modifier=result.HitCount==0?1:battle.RetainedAttackModifier;
        var context=PcOrdinaryBarrageContext.Create(result.HitCount,result.Rank,modifier,palette);
        var kind=PcOrdinaryBarrageContext.Result(result.HitCount,result.Rank);
        if(!PcOrdinaryBarrageContext.Valid(PcOrdinaryBarrageContext.DefaultClass,null,false,false,flags,actor.ActionId,kind,context)||
            bank.Find(actor.CardId,actor.ActionId,false,false,flags,kind,context,PcOrdinaryBarrageContext.Scene,target.CardId) is not{} index||!PcOrdinaryBarrageContext.BodyImages(Data,bank.Clips[index],actor.CardId,target.CardId))return false;
        (battle.SkillVisuals??=[]).Add(battle.Events.Count-1,new(actor.ActionId,kind,flags,false,actor.CardId,target.CardId){Scene=PcOrdinaryBarrageContext.Scene,Context=context,PlayerPalettePulse=playerPalettePulse.GetValueOrDefault(),EnemyPalettePulse=enemyPalettePulse.GetValueOrDefault()});return true;
    }
    private static void ValidateOrdinaryBarrageVisual(PcGameData data,PcSave state,PcBattleState battle,int index,PcBattleEvent e,PcSkillVisual visual)
    {
        var art=data.BattleArtwork!;var bank=art.Skills!;
        if(e.EnemyActor||e.Kind!=PcBattleEventKind.Damage||e.Action is not(3 or 7)||visual.Action!=e.Action||e.Actor<0||e.Actor>=state.Party.Count||e.Target<0||e.Target>=battle.Enemies.Count||
            state.Flying||battle.RaditzStage==PcRaditzStage.Held||!MatchesBattleVisualFlags(data,state,visual.Flags)||!PcOrdinaryBarrageContext.Bodies(data,visual.PlayerIdentity,visual.EnemyIdentity,visual.Action)||
            !PcOrdinaryBarrageContext.Valid(PcOrdinaryBarrageContext.DefaultClass,null,e.EnemyActor,visual.Air,visual.Flags,visual.Action,visual.Result,visual.Context)||
            PcOrdinaryBarrageContext.Palette(visual.Context)!=art.Motion!.Visuals!.PaletteStyles[visual.PlayerIdentity])throw new InvalidDataException("Invalid ordinary-barrage saved class owner.");
        if(battle.Hud is{} hud)
        {
            if((uint)index>=hud.Frames.Count||hud.Frames[index] is not{} frame||(uint)e.Actor>=frame.Party.Length||(uint)e.Target>=frame.Enemies.Length||
                frame.Party[e.Actor].Id!=visual.PlayerIdentity||frame.Enemies[e.Target].Id!=visual.EnemyIdentity)throw new InvalidDataException("Ordinary barrage differs from its historical fighter slots.");
        }
        else if(index>=battle.EventCursor||battle.Presentation?.Event==index)
            throw new InvalidDataException("An active/future barrage requires its historical fighter slots.");
        // Draining the final event retires its HUD but preserves visual records.
        // A retired owner keeps its recorded identities; today's roster may
        // already contain later body swaps, form restoration or other events.
        // Target Favorite6 and raw7 caster Favorite6 remain excluded. A later swap
        // cannot reconstruct that old value from today's roster or HUD IDs.
        if(bank.Find(visual.PlayerIdentity,visual.Action,false,false,visual.Flags,visual.Result,visual.Context,PcOrdinaryBarrageContext.Scene,visual.EnemyIdentity) is not{} clip||
            !PcOrdinaryBarrageContext.BodyImages(data,bank.Clips[clip],visual.PlayerIdentity,visual.EnemyIdentity))throw new InvalidDataException("Saved barrage has no exact bound normal-body poses.");
    }
}
