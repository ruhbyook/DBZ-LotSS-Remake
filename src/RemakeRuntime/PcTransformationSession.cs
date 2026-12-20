namespace DbzLotss.RemakeRuntime;

// Saved, finite PC scene ownership. The offline artwork has no source program.
public sealed class PcTransformationState
{
    public int From { get; set; }
    public int Player { get; set; }
    public int Clip { get; set; }
    public int Frame { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? FullFrame { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool Healer {get;set;}
}

public sealed partial class PcSession
{
    public bool TransformationActive=>ActiveTransformation is not null||DendeDeathActive;
    public PcTransformationState? ActiveTransformation=>State.Story?.Zarbon is{Phase:PcZarbonPhase.TransformPlayback} zarbon?zarbon.Transformation:State.Story?.ThirdFrieza is{Phase:PcThirdFriezaPhase.TransformPlayback} third?third.Transformation:
        State.Story?.Frieza is{} first&&(first.Phase==PcFirstFriezaPhase.EarlyTransformPlayback||first.Combat?.Phase==PcFriezaCombatPhase.TransformPlayback)?first.Transformation:null;
    private PcTransformationState? PrepareTransformation(PcBattleState battle,int from)
    {
        if(Data.Transformations is null||from==30&&!Data.Transformations.Tracks.Any(t=>t.From==30))return null; // Retain older installed content support.
        PcTransformationState Prepared(int player)
        {
            var value=TransformationFor(from,player);
            if(from==53&&InFriezaCombat&&Data.FirstFrieza.TransformationFilm is not null)value.FullFrame=0;
            return value;
        }
        // The source keeps the last selected working player, including temporary
        // display forms and Yajirobe, after its reward/cleanup path.
        for(var i=battle.Events.Count-1;i>=0;i--)
        {
            var e=battle.Events[i];
            if(e.Kind is not(PcBattleEventKind.Damage or PcBattleEventKind.FollowUp or PcBattleEventKind.Counterattack or PcBattleEventKind.Pursuit or PcBattleEventKind.YajirobeSupport or PcBattleEventKind.GohanSupport))continue;
            var player=battle.SkillVisuals?.TryGetValue(i,out var skill)==true?skill.PlayerIdentity:
                battle.PhysicalVisuals?.TryGetValue(i,out var physical)==true?physical.PlayerIdentity:
                e.Kind==PcBattleEventKind.YajirobeSupport?83:e.Kind==PcBattleEventKind.GohanSupport?9:State.Party[e.EnemyActor?e.Target:e.Actor].Id;
            return Prepared(player);
        }
        return Prepared(State.Party[0].Id);
    }
    private PcTransformationState TransformationFor(int from,int player)
    {
        var track=Data.Transformations!.Tracks.SingleOrDefault(t=>t.From==from&&t.Player==player)
            ??throw new InvalidDataException($"Missing transformation display context {from}/{player}.");
        return new(){From=from,Player=player,Clip=track.Clip};
    }
    private bool BeginTransformation(int from)
    {
        if(Data.Transformations is null||from==30&&!Data.Transformations.Tracks.Any(t=>t.From==30))return false;
        // Older pre-scene saves did not retain the working display actor. Their
        // current leader supplies the migrated context; resources stay exact.
        if(State.Story!.Zarbon is{} zarbon)
        {
            zarbon.Transformation??=TransformationFor(from,State.Party[0].Id);
            if(from==30&&Data.NativeEffectAudio is not null)
            {
                var motion=Data.BattleArtwork!.Skills!.Clips[zarbon.Transformation.Clip].Motion;
                RegisterNativeEffectAudio(motion.Frames.Length,motion.Cues,emitParts:true);
            }
        }
        else if(State.Story.ThirdFrieza is{} third)
        {
            third.Transformation??=TransformationFor(from,State.Party[0].Id);
            if(from==55&&Data.Transformations.FinalFormFilm is{} final&&(!third.DendeThreat||final.Healer is not null))
            {
                third.Transformation.Healer=final.Healer is not null&&State.Party.Any(p=>p.Id==97&&p.Level>=3&&p.Hp>0&&(p.ToRecord(Data).SlotFlags&64)!=0);
                third.Transformation.FullFrame=0;
                AdvanceGuardFilmClock(1,1); // The last threat acknowledgement, before the next video update.
                State.ChaseField!.Counter=FrameCounter;
            }
        }
        else State.Story.Frieza!.Transformation??=TransformationFor(from,State.Party[0].Id);
        return true;
    }
    private bool TickTransformation()
    {
        var scene=ActiveTransformation??throw new InvalidOperationException("No transformation is playing.");
        if(scene.FullFrame is not null)return scene.From==55?TickFullFinalFormTransformation(scene):TickFullFirstFriezaTransformation(scene);
        var finished=scene.Frame+1==Data.BattleArtwork!.Skills!.Clips[scene.Clip].Motion.Frames.Length;
        if(finished)ResetFrameCounterLow((byte)((FrameCounter&0xF9)|2)); // 05:CA7D, before the next frame increment.
        else scene.Frame++;
        State.Ticks=checked(State.Ticks+1);
        if(State.Map==24&&State.ChaseField is{} field)field.Counter=FrameCounter;
        return finished;
    }
    private static void ValidateTransformations(PcGameData data,PcSave save)
    {
        var zarbon=save.Story?.Zarbon;
        var first=save.Story?.Frieza;var third=save.Story?.ThirdFrieza;
        var activeFirst=first?.Phase==PcFirstFriezaPhase.EarlyTransformPlayback||first?.Combat?.Phase==PcFriezaCombatPhase.TransformPlayback;
        var activeThird=third?.Phase==PcThirdFriezaPhase.TransformPlayback;
        void Validate(PcTransformationState? scene,int from,bool allowed,bool active)
        {
            if(scene is null){if(active)throw new InvalidDataException("Missing transformation playback owner.");return;}
            if(scene.Healer&&(from!=55||scene.FullFrame is null||third?.DendeThreat!=true||!save.Party.Any(p=>p.Id==97&&p.Level>=3&&p.Hp>0&&(p.ToRecord(data).SlotFlags&64)!=0)))
                throw new InvalidDataException("Invalid healer transformation owner.");
            if(scene.FullFrame is{} full)
            {
                var length=from==53&&first?.Combat is not null?data.FirstFrieza.TransformationFilm?.Frames.Length:
                    from==55?scene.Healer?data.Transformations?.FinalFormFilm?.Healer?.Frames.Length:data.Transformations?.FinalFormFilm?.Frames.Length:null;
                if(length is null||full<0||full>=length||scene.Clip<0||scene.Clip>=data.BattleArtwork!.Skills!.Clips.Length||
                    scene.Frame!=Math.Min(full,data.BattleArtwork!.Skills!.Clips[scene.Clip].FrameCount-1)||!active&&(from!=53||full!=0))
                    throw new InvalidDataException("Invalid complete Frieza transformation cursor.");
            }
            if(!allowed||data.Transformations is null||scene.From!=from||!data.Transformations.Tracks.Any(t=>t.From==from&&t.Player==scene.Player&&t.Clip==scene.Clip)||
                scene.Frame<0||scene.Frame>=data.BattleArtwork!.Skills!.Clips[scene.Clip].Motion.Frames.Length||!active&&scene.Frame!=0||active&&(save.Phase!=PcPhase.Field||save.Battle is not null||save.Dialogue is not null))
                throw new InvalidDataException("Invalid transformation playback context/frame.");
        }
        var allowedFirst=first?.Phase is PcFirstFriezaPhase.EarlyVictoryRequest or PcFirstFriezaPhase.EarlyTransformDialogue or PcFirstFriezaPhase.EarlyTransformAnnouncement or PcFirstFriezaPhase.EarlyTransformPlayback||
            first?.Combat is{} combat&&(combat.Phase is PcFriezaCombatPhase.TransformDialogue or PcFriezaCombatPhase.TransformAnnouncement or PcFriezaCombatPhase.TransformPlayback||combat.Phase==PcFriezaCombatPhase.DropReceipt&&combat.RewardForm==83);
        Validate(zarbon?.Transformation,30,zarbon?.Phase is PcZarbonPhase.FirstBattle or PcZarbonPhase.TransformDialogue or PcZarbonPhase.TransformAnnouncement or PcZarbonPhase.TransformPlayback,zarbon?.Phase==PcZarbonPhase.TransformPlayback);
        Validate(first?.Transformation,53,allowedFirst,activeFirst);
        Validate(third?.Transformation,55,third?.Ending is null&&third?.Phase is PcThirdFriezaPhase.DropReceipt or PcThirdFriezaPhase.TransformThreat or PcThirdFriezaPhase.TransformAnnouncement or PcThirdFriezaPhase.TransformPlayback,activeThird);
    }
}
