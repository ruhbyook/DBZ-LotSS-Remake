using DbzLotss.RemakeCore.Battle;

namespace DbzLotss.RemakeRuntime;

// Source14432/14436 use one resolved effect41 plan. Actual normal bodies and
// historical slots remain native; result1 is a status-display key, not damage rank.
public static class PcTimeFreezeContext
{
    public const int Scene=21,Action=34,Result=1,Context=0,Frames=173;
    public static bool Recipient(int id)=>id is 66 or 80;
    public static bool Valid(int actor,int? target,bool enemy,bool air,int flags,int action,int result,int context)
        =>actor==37&&target is null&&enemy&&!air&&flags==1&&action==Action&&result==Result&&context==Context;
    public static bool Owner(PcGameData data,PcSave state)
        =>state is{Map:16,RoomDoor:null,Flying:false,Battle.Encounter:77}&&data.BattleArtwork is{} art&&art.MapFlags[16]==1&&art.BackgroundIndex(16,data.Map(16).TerrainAt(state.X,state.Y))==0;
    public static void Validate(PcGameData data)
    {
        if(data.BattleArtwork?.Skills is not{} bank)return;var tracks=bank.Tracks.Where(t=>t.Scene==Scene&&t.Action==Action).ToArray();if(tracks.Length==0)return;
        if(tracks.Length!=1||!Valid(tracks[0].Actor,tracks[0].Target,tracks[0].Enemy,tracks[0].Air,tracks[0].Flags,tracks[0].Action,tracks[0].Result,tracks[0].Context)||data.BattleArtwork.MapFlags[16]!=1)
            throw new InvalidDataException("Invalid bounded Time Freeze component owner.");
        var clip=bank.Clips[tracks[0].Clip];
        if(clip.Motion.Frames.Length!=Frames||!clip.Motion.Cues.SequenceEqual(new[]{new PcMotionCue(8,24)})||
            clip.Effects.Any(f=>f.Front.Length!=0||f.Back.Length!=0)||clip.Visuals.Frames.Where((f,i)=>f.TerrainMask!=(i==0?12:0)||f.Overlays.Length!=1||f.Fills.Length!=1||f.LeftColumns!=255||f.RightColumns!=255||f.LeftGuarded||f.RightGuarded||((f.Fills[0] is not null)!=(i>=9))).Any()||
            !PcOrdinaryBarrageContext.BodyImages(data,clip,66,37)||!PcOrdinaryBarrageContext.BodyImages(data,clip,80,37))
            throw new InvalidDataException("Time Freeze requires its exact shared source components and both normal-body bindings.");
    }
}

public static class PcTimeFreezeAudio
{
    public const string Cue="battle-motion-5309E8C35EDA786085AE214BC5C69872562189D9F0B152AE4FBE593A77CD51C7";
    public const int PcmFrames=98666,NonzeroEnd=53700;
    public static void ValidateBank(PcGameData data,PcAudioBank audio)
    {
        if(data.BattleArtwork?.Skills is not{} bank)return;
        foreach(var index in bank.Tracks.Where(t=>t.Scene==PcTimeFreezeContext.Scene&&t.Action==PcTimeFreezeContext.Action).Select(t=>t.Clip).Distinct())
        {
            var motion=bank.Clips[index].Motion;
            if(PcBattleAudioPlayback.Key(motion)!=Cue||!audio.Contains(Cue))throw new InvalidDataException("Time Freeze requires its matching finite source phrase.");
            var clip=audio.Clip(Cue);var sceneSamples=PcTimeFreezeContext.Frames*PcAudioBank.SampleRate/60;
            if(clip.LoopStart is not null||clip.Frames!=PcmFrames||!clip.Samples.Any(s=>s!=0)||clip.Samples.Skip(NonzeroEnd*2).Any(s=>s!=0)||
                clip.Samples[(NonzeroEnd-1)*2]==0&&clip.Samples[(NonzeroEnd-1)*2+1]==0||NonzeroEnd>sceneSamples||clip.Samples.Skip(sceneSamples*2).Any(s=>s!=0))
                throw new InvalidDataException("Time Freeze finite phrase changed its qualified clock or has an unowned audible tail.");
        }
    }
}

public sealed partial class PcSession
{
    private void RecordTimeFreezeVisual(BattleRecord actor,BattleRecord target,bool enemy,bool grouped)
    {
        if(grouped||!enemy||actor.ActionId!=34||actor.CardId!=37||!PcTimeFreezeContext.Recipient(target.CardId)||
            !PcTimeFreezeContext.Owner(Data,State)||ScriptedBattleBackground is not(null or 0)||Data.BattleArtwork?.Skills is not{} bank||State.Battle is not{} battle||
            battle.Events.Count==0||battle.Events[^1] is not{Kind:PcBattleEventKind.TimeFreeze,Action:34,EnemyActor:true} e||battle.Hud is not{} hud||
            !HistoricalTimeFreezeSlots(hud,battle.Events.Count-1,e,target.CardId,37)||
            bank.Find(37,34,true,false,1,PcTimeFreezeContext.Result,PcTimeFreezeContext.Context,PcTimeFreezeContext.Scene) is not{} clip||!PcOrdinaryBarrageContext.BodyImages(Data,bank.Clips[clip],target.CardId,37))return;
        // Source41 never reads a card-attack operand. Actual card2/card5 and
        // the five result/latch profiles qualify this one successful display.
        (battle.SkillVisuals??=[]).Add(battle.Events.Count-1,new(34,PcTimeFreezeContext.Result,1,false,target.CardId,37){Scene=PcTimeFreezeContext.Scene,Context=PcTimeFreezeContext.Context});
    }
    private static void ValidateTimeFreezeVisual(PcGameData data,PcSave state,PcBattleState battle,int index,PcBattleEvent e,PcSkillVisual visual)
    {
        if(!PcTimeFreezeContext.Owner(data,state)||e.Kind!=PcBattleEventKind.TimeFreeze||e.Action!=34||!e.EnemyActor||e.Missed||e.Ko||e.Damage!=0||
            e.Actor<0||e.Actor>=battle.Enemies.Count||e.Target<0||e.Target>=state.Party.Count||visual.EnemyIdentity!=37||!PcTimeFreezeContext.Recipient(visual.PlayerIdentity)||
            !PcTimeFreezeContext.Valid(visual.EnemyIdentity,null,e.EnemyActor,visual.Air,visual.Flags,visual.Action,visual.Result,visual.Context))
            throw new InvalidDataException("Invalid saved Time Freeze source owner.");
        if(battle.Hud is{} hud)
        {
            if(!HistoricalTimeFreezeSlots(hud,index,e,visual.PlayerIdentity,visual.EnemyIdentity))
                throw new InvalidDataException("Time Freeze differs from its historical actor/recipient slots.");
        }
        else if(index>=battle.EventCursor||battle.Presentation?.Event==index)
            throw new InvalidDataException("An active/future Time Freeze requires its historical fighter slots.");
        // A drained round retains the display record after its HUD retires.
        // Later body changes cannot rebind those historical identities.
        var bank=data.BattleArtwork!.Skills!;
        if(bank.Find(37,34,true,false,1,visual.Result,visual.Context,PcTimeFreezeContext.Scene) is not{} clip||!PcOrdinaryBarrageContext.BodyImages(data,bank.Clips[clip],visual.PlayerIdentity,37))
            throw new InvalidDataException("Saved Time Freeze has no exact native body binding.");
    }
    private static bool HistoricalTimeFreezeSlots(PcBattleHud hud,int index,PcBattleEvent e,int playerId,int enemyId)
        =>hud.Frames is{} frames&&(uint)index<frames.Count&&frames[index] is{Party:{} party,Enemies:{} enemies}&&
            (uint)e.Actor<enemies.Length&&(uint)e.Target<party.Length&&enemies[e.Actor] is{Hp:>0} caster&&party[e.Target] is{Hp:>0} recipient&&
            caster.Id==enemyId&&recipient.Id==playerId;
}
