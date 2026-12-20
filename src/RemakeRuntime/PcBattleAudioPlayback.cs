using System.Buffers.Binary;
using System.Security.Cryptography;
namespace DbzLotss.RemakeRuntime;

// Ordinary PCM timeline playback. No ROM, DSP driver, sound-service VM or
// hardware state belongs in the independent player.
public sealed partial class PcBattleAudioPlayback(PcAudioBank bank,PcAudioMixer mixer)
{
    private object? owner;
    private int humanConfirmation;
    private int humanSoundCursor;
    private string? humanTrackCue;
    private int humanTrackPhase=-1;
    private bool guardTransformation;
    private int guardConfirmations;
    private string? cutawayCue;
    public string? ActiveCue { get; private set; }
    public string? NativeAudioStatus {get;private set;}
    public int? SamplePosition => nativeEffectActiveStart is { } start && mixer.NativeEffectPosition is { } position
        ? checked((int)Math.Max(0, position - start)) : ActiveCue is { } id ? mixer.EffectPosition(id) : null;
    public static string Key(PcMotionClip clip)
        => Key(clip.Frames.Length, clip.Cues);

    public static string Key(int frames, IReadOnlyList<PcMotionCue> cues)
    {
        using var bytes=new MemoryStream();bytes.Write("lotss-motion-audio-1\n"u8);
        void Number(int value){Span<byte> part=stackalloc byte[4];BinaryPrimitives.WriteInt32LittleEndian(part,value);bytes.Write(part);}
        Number(frames);Number(cues.Count);
        foreach(var cue in cues){Number(cue.Frame);Number(cue.Command);}
        return "battle-motion-"+Convert.ToHexString(SHA256.HashData(bytes.ToArray()));
    }
    public void Synchronize(PcSession game)
    {
        SynchronizeFusion(game);
        SynchronizeVictoryMusic(game);SynchronizeFriezaMusic(game);SynchronizeMotionAudioRelease(game);SynchronizeNativeFiniteAudioReleases(game);SynchronizeNativeEffectAudio(game);
        if (PlayModContact(game)) return;
        if(game.State.Battle?.Presentation?.TrainingCaption is not null)
        {owner=null;ActiveCue=null;return;}
        if (game.NativeKiTrainingActive || game.NativeSuperSaiyanSceneActive)
        { owner=null;ActiveCue=null;SynchronizeNativeSelectionAudio(game);return; }
        var battle=game.State.Battle?.Presentation;var transformation=game.ActiveTransformation;var arrival=game.LateGokuMovieActive?game.State.Story!.ThirdFrieza:null;
        if(game.NativeFinalApproachActive&&game.FinalApproachAudioFrame is null){owner=null;ActiveCue=null;SynchronizeNativeSelectionAudio(game);return;}
        var intro=game.FinalFriezaIntroActive||game.FinalApproachAudioFrame is not null?game.State.Story!.FinalFrieza:null;
        var tank=game.HealingTankAudioFrame is not null?game.State.Story!.HealingTank:null;
        var human=game.HumanTrainingActive?game.State.Story!.Scene!.HumanTraining:null;
        var guard=game.GuardCinematicAudio;
        var reinforcement=game.FriezaReinforcementAudioFrame is not null?game.State.Story!.Frieza!.Combat:null;
        var ending=game.EndingAudio;
        var cutaway=game.CutawayAudio;
        object? cutawayOwner=cutaway is not null?(object?)game.State.Story!.Cutaway??game.State.Story!.FieldReturn:null;
        object? next=cutawayOwner??(ending is not null?game.ActiveEnding:guard is not null?game.State.Story!.Guards:reinforcement??(object?)human??(object?)transformation??(object?)arrival??intro??(object?)tank??battle);
        if(ReferenceEquals(next,owner))
        {
            if(ReferenceEquals(next,battle)&&battle?.NativeHeader is not null){SynchronizeNativeSelectionAudio(game);return;}
            if(cutaway is not null){CutawaySounds(cutaway);return;}
            if(guard is not null){GuardSounds(guard);return;}
            if(human is not null){if(human.Audio is not null)HumanSounds(game,human);else if(human.Confirmations!=humanConfirmation)HumanConfirmation(human);return;}
            if(ActiveCue is{} active&&game.ActiveSuperSaiyan is not null)mixer.HoldEffectAt(active,game.SuperSaiyanAudioHold);
            return;
        }
        if(cutaway is{Cue:PcNamekCutawayAudio.Final}&&owner is PcNamekCutawayState&&next is PcNamekFieldReturnState)
        {
            // The same click continues across the source's ordinary scene
            // return. Keep its current voice rather than resetting at frame0.
            owner=next;CutawaySounds(cutaway);return;
        }
        if(cutawayCue is{} oldCutaway){mixer.StopEffect(oldCutaway);cutawayCue=null;}
        if(owner is PcNamekGuardState)mixer.StopEffect(PcNamekGuardAudio.TransformationCue);
        if(owner is PcEndingState&&ActiveCue is{} oldEnding)mixer.StopEffect(oldEnding);
        owner=next;ActiveCue=null;NativeAudioStatus=null;nativeEffectActiveStart=null;
        if(cutaway is not null){mixer.StopEffects();CutawaySounds(cutaway);return;}
        if(ending is not null)
        {
            // Both ending initializers upload a sound program. Retire all
            // earlier battle voices once, while retaining mixer preferences.
            mixer.Stop();
            if(!bank.Contains(ending.Cue))return;
            if(mixer.PlayEffect(ending.Cue,checked((int)((long)ending.Frame*PcAudioBank.SampleRate/60))))ActiveCue=ending.Cue;return;
        }
        if(reinforcement is not null)
        {
            const string cue=PcFriezaReinforcementAudio.Cue;if(!bank.Contains(cue))return;
            if(mixer.PlayEffect(cue,checked((int)((long)game.FriezaReinforcementAudioFrame!.Value*PcAudioBank.SampleRate/60))))ActiveCue=cue;return;
        }
        if(guard is not null){guardTransformation=false;guardConfirmations=0;GuardSounds(guard);return;}
        if(human is not null){humanSoundCursor=0;humanTrackCue=null;humanTrackPhase=-1;if(human.Audio is not null)HumanSounds(game,human);else HumanConfirmation(human);return;}
        if(tank is not null)
        {
            var cue=PcSession.HealingTankAudioCue;if(!bank.Contains(cue))return;
            if(mixer.PlayEffect(cue,checked((int)((long)game.HealingTankAudioFrame!.Value*PcAudioBank.SampleRate/60))))ActiveCue=cue;return;
        }
        if(next is null||game.Data.BattleArtwork is not{} art)return;
        if(intro is not null)
        {
            var cue=PcFinalFriezaIntro.AudioCue;if(!bank.Contains(cue))return;
            if(mixer.PlayEffect(cue,checked((int)((long)(game.FinalApproachAudioFrame??intro.IntroFrame!.Value)*PcAudioBank.SampleRate/60))))ActiveCue=cue;return;
        }
        if(arrival is not null)
        {
            if(game.NativeGokuReturnActive){SynchronizeNativeSelectionAudio(game);return;}
            var cue=game.Data.LateGoku!.AudioCue;if(!bank.Contains(cue))return;
            if(mixer.PlayEffect(cue,checked((int)((long)arrival.ArrivalFrame!.Value*PcAudioBank.SampleRate/60))))ActiveCue=cue;return;
        }
        if(ReferenceEquals(next,battle)&&battle?.NativeHeader is not null){SynchronizeNativeSelectionAudio(game);return;}
        if(battle?.NativeSkill is{} nativePlayback)
        {
            var native=game.ActiveNativeSelectedSkill()??throw new InvalidDataException("Missing native selected-skill audio timeline.");
            if (nativePlayback.ComponentAudioRun is { } run && game.State.NativeEffectAudioHistory is { } history)
            {
                nativeEffectActiveStart = PcNativeEffectAudioPlan.SampleAt(history.Runs[run].StartFrame);
                NativeAudioStatus = mixer.NativeEffectPosition is not null ? "AvailableComponents" : "UnavailableComponentSamples";
                if (NativeAudioStatus == "AvailableComponents") ActiveCue = native.CueKey;
                return;
            }
            NativeAudioStatus = nativePlayback.Audio is { } audio
                ? PcNativeFiniteAudioData.Availability(bank, audio)
                : native.AudioAvailability(bank, nativePlayback.ReleaseClip.HasValue);
            if (NativeAudioStatus != "Available") return;
            var nativePosition = checked((int)((long)battle.Frame * PcAudioBank.SampleRate / 60));
            if (nativePlayback.Audio is { } selected)
            {
                if (mixer.PlayOwnedEffect(selected.Cue, nativePosition, battle)) ActiveCue = selected.Cue;
            }
            else if (mixer.PlayEffect(native.CueKey!, nativePosition)) ActiveCue = native.CueKey;
            return;
        }
        // Timed finite result text keeps only the separately saved sound tail.
        // SynchronizeMotionAudioRelease already resumed its exact audio clock.
        if(battle?.SyougekihaResultCaption is not null)return;
        // Zarbon uses the source cue schedule over retained native PCM parts.
        if(transformation is{From:30})return;
        var clip=game.ActiveSuperSaiyan is{} super?art.Skills!.Clips[super.Clip].Motion:transformation is{} scene?art.Skills?.Clips[scene.Clip].Motion:battle!.SkillClip is{} skill?art.Skills?.Clips[skill].Motion:battle.MotionClip is{} index?art.Motion?.Clips[index]:null;
        if(clip is null||clip.Cues.Length==0)return;
        var id=Key(clip);if(!bank.Contains(id))return; // Older music-only banks remain playable.
        var position=checked((int)((long)(transformation?.FullFrame??transformation?.Frame??battle!.Frame)*PcAudioBank.SampleRate/60));
        if(game.ActiveSuperSaiyan is{} activeScene&&activeScene.Gates.Any(g=>g.Frame==battle!.Frame))position=checked((int)((long)(battle!.Frame+1)*PcAudioBank.SampleRate/60));
        if(mixer.PlayEffect(id,position)){ActiveCue=id;if(game.ActiveSuperSaiyan is not null)mixer.HoldEffectAt(id,game.SuperSaiyanAudioHold);}
    }
    private void CutawaySounds(PcNamekCutawayAudioCursor cursor)
    {
        if(!bank.Contains(cursor.Cue))return;
        var position=checked((int)((long)cursor.Frame*PcAudioBank.SampleRate/60));
        if(cutawayCue==cursor.Cue)
        {
            if(position>=bank.Clip(cursor.Cue).Frames)ActiveCue=null;
            return;
        }
        if(cutawayCue is{} previous)mixer.StopEffect(previous);
        cutawayCue=cursor.Cue;ActiveCue=null;
        if(position<bank.Clip(cursor.Cue).Frames&&mixer.PlayEffect(cursor.Cue,position))ActiveCue=cursor.Cue;
    }
    private void GuardSounds(PcNamekGuardAudioPlayback guard)
    {
        if(!guardTransformation&&guard.TransformationFrame is{} frame)
        {
            guardTransformation=true;
            Play(PcNamekGuardAudio.TransformationCue,frame);
        }
        if(guard.Confirmations!=guardConfirmations)
        {
            guardConfirmations=guard.Confirmations;
            // The first acknowledgement belongs to the converted motion phrase.
            // Later inputs follow its qualified natural release, on program0.
            if(guard.Confirmations>1&&guard.LastConfirmationAge is{} age)Play(PcNamekGuardAudio.ConfirmationCue,age);
        }
        void Play(string cue,int frame)
        {
            if(bank.Contains(cue)&&mixer.PlayEffect(cue,checked((int)((long)frame*PcAudioBank.SampleRate/60))))ActiveCue=cue;
        }
    }
    private void HumanSounds(PcSession game,PcHumanTrainingPlayback human)
    {
        var data=game.Data.HumanTraining!;var phase=human.Phase;var frame=human.Age;
        var prelude=human.Transition is not null&&phase<3&&data.Phases[phase].TransitionImpacts.Length!=0;
        if(prelude){phase++;frame=human.Transition!.Value;}else frame+=PcHumanTrainingAudio.Prefix(data,phase);
        var start=human.Clock-frame;var parity=(int)((start+human.Audio!.ClockParity)&1);
        var baseline=PcHumanTrainingAudio.PhraseCue(phase,parity);
        if(!bank.Contains(baseline)){if(human.Confirmations!=humanConfirmation)HumanConfirmation(human);return;}
        var cue=baseline;long? confirmation=human.LastConfirmationClock is{} at&&at>=start?at-start:null;
        if(confirmation is{} c&&c<=int.MaxValue&&bank.Contains(PcHumanTrainingAudio.PhraseCue(phase,parity,(int)c)))cue=PcHumanTrainingAudio.PhraseCue(phase,parity,(int)c);
        var clip=bank.Clip(cue);var position=frame*PcAudioBank.SampleRate/60;
        if(humanTrackCue!=cue||humanTrackPhase!=phase)
        {
            if(humanTrackCue is{} old)
            {
                if(humanTrackPhase==phase)mixer.StopEffect(old);
                else
                {
                    var next=position;while(next<clip.Frames&&clip.Samples[(int)next*2]==0&&clip.Samples[(int)next*2+1]==0)next++;
                    mixer.StopEffectAfter(old,checked((int)(next-position)));
                    mixer.StopEffectAfter("menu-open-2",checked((int)(next-position)));
                }
            }
            humanTrackCue=cue;humanTrackPhase=phase;ActiveCue=null;
            if(position<clip.Frames&&mixer.PlayEffect(cue,checked((int)position)))ActiveCue=cue;
        }
        var events=human.Audio.Events;
        while(humanSoundCursor<events.Count)
        {
            var sound=events[humanSoundCursor++];if(sound.Command!=2)continue;
            // Mid-motion acknowledgements are already in the selected phrase.
            // After its finite release, a late input uses the original click.
            if(sound.Clock>=start&&cue!=baseline)continue;
            if(sound.Clock<start&&position>=FirstSound(bank.Clip(baseline)))continue;
            const string click="menu-open-2";var offset=human.Clock*PcAudioBank.SampleRate/60-sound.Clock*PcAudioBank.SampleRate/60;
            if(bank.Contains(click)&&offset>=0&&offset<bank.Clip(click).Frames&&mixer.PlayEffect(click,checked((int)offset)))
            {ActiveCue=click;if(sound.Clock<start)mixer.StopEffectAfter(click,checked((int)Math.Max(0,FirstSound(bank.Clip(baseline))-position)));}
        }
        static int FirstSound(PcAudioClip c){for(var i=0;i<c.Frames;i++)if(c.Samples[i*2]!=0||c.Samples[i*2+1]!=0)return i;return c.Frames;}
    }
    private void HumanConfirmation(PcHumanTrainingPlayback human)
    {
        humanConfirmation=human.Confirmations;
        const string cue="menu-open-2";
        if(human.LastConfirmationClock is not{} at||!bank.Contains(cue))return;
        var offset=(human.Clock-at)*PcAudioBank.SampleRate/60;
        if(offset<0||offset>=bank.Clip(cue).Frames)return;
        if(mixer.PlayEffect(cue,checked((int)offset)))ActiveCue=cue;
    }
    public void Reset(){ResetNativeEffectAudio();owner=null;motionReleaseOwner=null;nativeFiniteReleases.Clear();ActiveCue=null;humanConfirmation=0;humanSoundCursor=0;humanTrackCue=null;humanTrackPhase=-1;guardTransformation=false;guardConfirmations=0;cutawayCue=null;friezaMusicOwner=null;}
}
