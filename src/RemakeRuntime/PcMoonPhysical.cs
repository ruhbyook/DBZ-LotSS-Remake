using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Damage;

namespace DbzLotss.RemakeRuntime;

public static class PcMoonPhysicalContext
{
    public const int Scene=16;
    public static int Hits(int context)=>context&7;
    public static int Rank(int context)=>context>>3&3;
    public static bool Strong(int context)=>(context&32)!=0;
    public static int Create(int hits,int rank,bool strong)=>hits|(rank<<3)|(strong?32:0);
    public static bool Valid(int actor,int? target,bool enemy,bool air,int flags,int action,int result,int context)
        =>(enemy?actor==53&&target==77:actor==77&&target==53)&&!air&&flags==1&&action==0&&context is >=0 and <64&&Hits(context)<=4&&result==(Hits(context)==0?0:1+Rank(context));
    public static bool Owner(PcSave state)=>state.Map==22&&state.RoomDoor is null&&!state.Flying&&state.Battle is{Encounter:83}&&
        state.Story is{Stage:PcStoryStage.NamekFirstFrieza,Frieza:{Phase:PcFirstFriezaPhase.PostFusionBattle,Combat.Phase:PcFriezaCombatPhase.FirstBattle}};
    public static (int Frames,PcMotionCue[] Cues) Profile(bool enemy,int hits,int rank)
    {
        if(!enemy)return hits==0?(195,[new(134,4)]):(rank<2?159:rank==2?180:198,[new(137,29)]);
        if(hits==0)return(234,[new(6,14),new(87,142),new(122,142)]);
        return rank switch
        {
            0=>(234,[new(6,14),new(87,142),new(129,142)]),
            1=>(140,[new(6,14),new(87,142),new(100,28),new(129,142)]),
            _=>(rank==2?183:206,[new(6,14),new(87,142),new(99,142),new(100,28)])
        };
    }
    public static void Validate(PcGameData data)
    {
        if(data.BattleArtwork?.Skills is not{} bank)return;
        var tracks=bank.Tracks.Where(t=>t.Scene==Scene).ToArray();if(tracks.Length==0)return;
        if(tracks.Length!=80||data.BattleArtwork.MapFlags[22]!=1||tracks.Any(t=>!Valid(t.Actor,t.Target,t.Enemy,t.Air,t.Flags,t.Action,t.Result,t.Context)))throw new InvalidDataException("Invalid/partial Moon physical selector family.");
        foreach(var enemy in new[]{false,true})foreach(var strong in new[]{false,true})foreach(var hits in Enumerable.Range(0,5))foreach(var rank in Enumerable.Range(0,4))
        {
            var context=Create(hits,rank,strong);var matches=tracks.Where(t=>t.Enemy==enemy&&t.Context==context).ToArray();
            if(matches.Length!=1)throw new InvalidDataException("Missing/duplicate actual Moon physical selector.");
            var clip=bank.Clips[matches[0].Clip];var profile=Profile(enemy,hits,rank);
            if(clip.Motion.Frames.Length!=profile.Frames||!clip.Motion.Cues.SequenceEqual(profile.Cues)||clip.Visuals.Frames.Any(f=>f.LeftColumns!=0||f.RightColumns!=0||f.TerrainMask!=0||f.Overlays.Length!=1||f.Fills is not[{ }]))throw new InvalidDataException("Changed Moon physical source clock, sound or complete-arena ownership.");
        }
    }
}

public static class PcMoonPhysicalAudio
{
    public static void ValidateBank(PcGameData data,PcAudioBank audio)
    {
        if(data.BattleArtwork?.Skills is not{} bank)return;
        foreach(var index in bank.Tracks.Where(t=>t.Scene==PcMoonPhysicalContext.Scene).Select(t=>t.Clip).Distinct())
        {
            var motion=bank.Clips[index].Motion;if(motion.Cues.Length==0)continue;var id=PcBattleAudioPlayback.Key(motion);
            if(!audio.Contains(id))throw new InvalidDataException("Moon physical content requires its matching finite sound phrase.");
            var clip=audio.Clip(id);var sceneSamples=checked(motion.Frames.Length*PcAudioBank.SampleRate/60);
            if(clip.LoopStart is not null||clip.Frames<sceneSamples||!clip.Samples.Any(s=>s!=0)||clip.Samples.Skip(sceneSamples*2).Any(s=>s!=0))throw new InvalidDataException("Invalid Moon physical sound phrase or audible release outside its owner.");
        }
    }
}

public sealed partial class PcSession
{
    private bool RecordMoonPhysicalVisual(BattleRecord actor,BattleRecord target,BattleResultState result,bool enemy)
    {
        if(!PcMoonPhysicalContext.Owner(State)||(enemy?actor.CardId!=53||target.CardId!=77:actor.CardId!=77||target.CardId!=53)||result.HitCount is <0 or >4||
            State.Battle!.Events[^1].Kind!=PcBattleEventKind.Damage||Data.BattleArtwork?.Skills is not{} bank)return false;
        var rank=Math.Min(3,result.Rank);var kind=result.HitCount==0?0:1+rank;
        var context=PcMoonPhysicalContext.Create(result.HitCount,rank,actor.BaseBattlePower>=10000&&target.BaseBattlePower>=10000);
        if(bank.Find(actor.CardId,0,enemy,false,1,kind,context,PcMoonPhysicalContext.Scene,target.CardId) is null)return false;
        (State.Battle.SkillVisuals??=[]).Add(State.Battle.Events.Count-1,new(0,kind,1,false,77,53){Scene=PcMoonPhysicalContext.Scene,Context=context});return true;
    }

    private static void ValidateMoonPhysicalVisual(PcSave state,PcBattleState battle,int index,PcBattleEvent e,PcSkillVisual visual)
    {
        if(!PcMoonPhysicalContext.Owner(state)||e.Kind!=PcBattleEventKind.Damage||
            !PcMoonPhysicalContext.Valid(e.EnemyActor?visual.EnemyIdentity:visual.PlayerIdentity,e.EnemyActor?visual.PlayerIdentity:visual.EnemyIdentity,e.EnemyActor,visual.Air,visual.Flags,visual.Action,visual.Result,visual.Context)||
            visual.PlayerIdentity!=77||visual.EnemyIdentity!=53)throw new InvalidDataException("Invalid actual postfusion Moon physical owner.");
        var player=e.EnemyActor?e.Target:e.Actor;var enemy=e.EnemyActor?e.Actor:e.Target;
        if((uint)player>=state.Party.Count||enemy!=0||battle.Enemies.Count!=1)throw new InvalidDataException("Moon physical event has no actual pair of fighters.");
        if(battle.Hud is{} hud)
        {
            if(hud.Frames is null||(uint)index>=hud.Frames.Count||hud.Frames[index] is not{} frame||frame.Party is null||(uint)player>=frame.Party.Length||
                frame.Party[player] is not{Id:77}||frame.Enemies is not[{Id:53}])throw new InvalidDataException("Moon physical display differs from its recorded fighter indices.");
        }
        else
        {
            var fighter=state.Party[player];var later=battle.Events.Skip(index+1);
            var restored=fighter.Id==66&&later.Any(v=>v.EnemyActor&&v.Target==player&&v.Kind==PcBattleEventKind.TailCut);
            if(fighter.Curve!=1||fighter.Id!=77&&!restored||battle.Enemies[0].Id!=53)throw new InvalidDataException("Moon physical display has no historical Gohan/Frieza fighter.");
        }
    }
}
