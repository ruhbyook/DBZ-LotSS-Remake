using System.Text.Json;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakePc;
internal sealed partial class PcGameHost
{
 internal static object VerifyVillageAudio(PcContent content,string audioPath,string output)
 {
  Directory.CreateDirectory(output);var checks=0;var saves=0;var exactPcm=0;var blastSamples=0;var rescueSamples=0;var chaseSamples=0;var shots=0;var hits=0;var legacy=0;var frames=0;var chaseLooped=false;var priorMusicPosition=0;
  void Check(bool ok,string why){checks++;if(!ok)throw new InvalidDataException(why);}
  var bank=LoadAudioBank(content,audioPath);var mixer=new PcAudioMixer(bank){Volume=1};var playback=new PcBattleAudioPlayback(bank,mixer);var effects=new PcAudioMixer(bank){Volume=1};var fx=new PcBattleAudioPlayback(bank,effects);
  var g=PcSession.New(content,skipOpening:true);g.State.Map=9;g.State.WorldPlayerGroup=1;g.State.X=808;g.State.Y=256;g.State.Party=[PcFighter.Create(content.Data,9,1,9),PcFighter.Create(content.Data,10,3,9)];g.State.StoredParty=JsonSerializer.Deserialize<List<PcFighter>>(JsonSerializer.Serialize(g.State.Party))!;g.Move(0,0);
  Check(g.State.Story?.Village is not null,"The actual grounded village request starts.");
  var phases=new HashSet<PcVillagePhase>();var previousPhase=PcVillagePhase.Prelude;
  while(g.State.Story?.Village is{} n&&frames<6000)
  {
   phases.Add(n.Phase);var music=PcAudioCues.ForSession(g);mixer.SetMusic(music);playback.Synchronize(g);fx.Synchronize(g);
   var count=(int)(((long)(frames+1)*PcAudioBank.SampleRate/60)-((long)frames*PcAudioBank.SampleRate/60));var samples=new short[count*2];mixer.Mix(samples);var effectSamples=new short[count*2];effects.Mix(effectSamples);
   if(n.Phase==PcVillagePhase.Pursuit&&previousPhase==PcVillagePhase.Pursuit&&mixer.MusicPosition<priorMusicPosition)chaseLooped=true;priorMusicPosition=mixer.MusicPosition;
   var audible=effectSamples.Count(s=>Math.Abs((int)s)>8);if(n.Phase==PcVillagePhase.FirstBattle)blastSamples+=audible;if(n.Phase==PcVillagePhase.SecondBattle)rescueSamples+=audible;if(n.Phase==PcVillagePhase.Pursuit)chaseSamples+=samples.Count(s=>Math.Abs((int)s)>8);
   if(n.Phase==PcVillagePhase.Pursuit&&n.Audio is{} a){shots=Math.Max(shots,a.History.Runs.Count(r=>r.Cues.Any(c=>c.Command==21)));hits=Math.Max(hits,a.History.Runs.Count(r=>r.Cues.Any(c=>c.Command==8)));}
   if(n.Phase!=previousPhase||frames%127==0)
   {
    g.State.AudioPlayback=playback.CapturePlayback(g);var save=g.Save();var copy=PcSession.Restore(content,save);Check(copy.Save()==save,"Village audio save is canonical.");
    var cloned=new PcAudioMixer(bank){Volume=1};cloned.SetMusic(PcAudioCues.ForSession(copy));var clonedPlayback=new PcBattleAudioPlayback(bank,cloned);clonedPlayback.RestorePlayback(copy,copy.State.AudioPlayback!);
    var expected=new short[342];var actual=new short[342];mixer.Mix(expected);cloned.Mix(actual);Check(expected.SequenceEqual(actual),"Saved village/chase PCM future is exact.");exactPcm++;saves++;
    if(n.Phase is PcVillagePhase.FirstBattle or PcVillagePhase.SecondBattle or PcVillagePhase.Pursuit)
    {
     File.WriteAllText(Path.Combine(output,$"{n.Phase}.pcsave.json"),save);
     var old=JsonSerializer.Deserialize<PcSave>(save)!;old.Story!.Village!.Audio=null;var repaired=PcSession.Restore(content,JsonSerializer.Serialize(old));Check(repaired.State.AudioPlayback is null&&repaired.State.Story!.Village!.Audio?.History.Frame==(n.Phase==PcVillagePhase.Pursuit?n.Pursuit!.Frames:n.Timer),"Older silent village/chase saves reconstruct their current sound clock.");legacy++;
    }
    g.State.AudioPlayback=null;
   }
   previousPhase=n.Phase;
   if(g.State.Dialogue is not null){if(g.State.Dialogue.PendingGift is not null)g.ReplaceForGift(0);else g.AdvanceDialogue();}
   else if(g.NamekPursuitActive)g.TickNamekPursuit(0);else if(g.StoryNeedsTicks)g.TickStory();else throw new InvalidDataException("Village audio route stalled.");
   frames++;
  }
  Check(g.State.Story is null&&g.State.Map==9,"The connected chase returns to the Namek field.");mixer.SetMusic(PcAudioCues.ForSession(g));playback.Synchronize(g);var field=new short[64000];mixer.Mix(field);Check(field.Any(s=>Math.Abs((int)s)>8),"Field sound remains audible after the chase.");
  Check(chaseLooped,"The new chase score crosses its original loop boundary without going silent.");
  Check(blastSamples>0&&rescueSamples>0&&chaseSamples>0,"Both fixed scenes and the chase produce PCM.");Check(shots>0&&hits>0,"Original chase shot21 and hit08 effects both occur.");
  return new{Passed=true,Checks=checks,Frames=frames,CanonicalSaves=saves,ExactPcmFutures=exactPcm,LegacySaveRepairs=legacy,BlastNonzeroSamples=blastSamples,RescueNonzeroSamples=rescueSamples,ChaseNonzeroSamples=chaseSamples,ChaseShots=shots,ChaseHits=hits,ChaseLoopExercised=chaseLooped,Phases=phases,NoGameWindow=true,NoAudioDevice=true,PlayerFilesChanged=false,AssistedStartingPlacement=true};
 }
}
