using System.Text.Json;
namespace DbzLotss.RemakeRuntime;
public sealed class PcVillageAudioState
{
 public PcVillagePhase Phase {get;set;}
 public PcNativeEffectAudioHistory History {get;set;}=new();
}
public static class PcVillageAudio
{
 // Observed original sound enqueues from the original fixed487/243-frame scenes.
 public static IReadOnlyList<PcMotionCue> First {get;}=Array.AsReadOnly(new[]{new PcMotionCue(0,128),new(66,46),new(126,174),new(134,49),new(373,177),new(373,30),new(376,177)});
 public static IReadOnlyList<PcMotionCue> Second {get;}=Array.AsReadOnly(new[]{new PcMotionCue(0,128),new(163,29),new(213,4)});
 public static string? Music(PcSession game)=>game.State.Story!.Village!.Phase switch
 {
  PcVillagePhase.Prelude or PcVillagePhase.EntryFade or PcVillagePhase.FriezaDialogue or PcVillagePhase.PostAttackDialogue=>"music-0-0B",
  PcVillagePhase.FirstBattle=>game.State.Story.Village.Timer>=game.Data.NamekVillage.FirstBattleFrames.Length-1?null:"music-2-01",
  PcVillagePhase.SecondBattle=>game.State.Story.Village.Timer>=game.Data.NamekVillage.SecondBattleFrames.Length-1?null:"music-2-01",
  PcVillagePhase.CatchDialogue or PcVillagePhase.RescueUpload or PcVillagePhase.RescueNarration or PcVillagePhase.ReturnFade or PcVillagePhase.OutcomeDialogue=>"music-0-0C",
  PcVillagePhase.Pursuit=>"music-2-04",_=>null
 };
}
public sealed partial class PcSession
{
 private PcNativeEffectAudioHistory? VillageAudioHistory=>State.Story?.Village?.Audio is{} a&&a.Phase==State.Story.Village.Phase?a.History:null;
 private void EnsureVillageAudio()
 {
  if(State.Story?.Village is not{} n||Data.NativeEffectAudio is null)return;
  if(n.Phase is not(PcVillagePhase.FirstBattle or PcVillagePhase.SecondBattle or PcVillagePhase.Pursuit)){n.Audio=null;return;}
  if(n.Audio is null||n.Audio.Phase!=n.Phase)
  {
   State.FieldFlightAudio=null;State.NativeEffectAudioHistory=null;State.AudioPlayback=null;
   var cues=n.Phase==PcVillagePhase.FirstBattle?PcVillageAudio.First:n.Phase==PcVillagePhase.SecondBattle?PcVillageAudio.Second:new[]{new PcMotionCue(0,128)};
   var length=n.Phase==PcVillagePhase.FirstBattle?Data.NamekVillage.FirstBattleFrames.Length:n.Phase==PcVillagePhase.SecondBattle?Data.NamekVillage.SecondBattleFrames.Length:3544;
   n.Audio=new(){Phase=n.Phase};n.Audio.History.Runs.Add(VillageAudioRun(0,length,cues,n.Phase!=PcVillagePhase.Pursuit));
  }
  n.Audio.History.Frame=n.Phase==PcVillagePhase.Pursuit?n.Pursuit!.Frames:n.Timer;
 }
 private PcNativeEffectAudioRun VillageAudioRun(long start,int frames,IReadOnlyList<PcMotionCue> cues,bool battle)
 {
  var data=battle?Data.BattleEffectAudio??Data.NativeEffectAudio!:Data.NativeEffectAudio!;var commands=cues.Select(c=>c.Command).ToHashSet();var selected=data.Commands.Where(c=>commands.Contains(c.Command)).ToArray();
  if(selected.Length!=commands.Count)throw new InvalidDataException("Village sound components are incomplete.");
  return new(start,frames,cues.ToArray(),JsonSerializer.Deserialize<PcNativeEffectAudioCommand[]>(JsonSerializer.SerializeToUtf8Bytes(selected))!,true);
 }
 private void ObservePursuitAudio(byte previousHits)
 {
  EnsureVillageAudio();var n=State.Story!.Village!;var p=n.Pursuit!;if(n.Audio is null)return;
  if(p.Shot!=0&&p.Age==32)n.Audio.History.Runs.Add(VillageAudioRun(p.Frames,1,[new(0,21)],false));
  if(p.Hits!=previousHits)n.Audio.History.Runs.Add(VillageAudioRun(p.Frames,1,[new(0,8)],false));
 }
 private static void ValidateVillageAudio(PcGameData data,PcNamekVillageState n)
 {
  if(n.Audio is not{} a)return;
  if(a.Phase!=n.Phase||n.Phase is not(PcVillagePhase.FirstBattle or PcVillagePhase.SecondBattle or PcVillagePhase.Pursuit)||a.History.Frame!=(n.Phase==PcVillagePhase.Pursuit?n.Pursuit?.Frames??-1:n.Timer))throw new InvalidDataException("Invalid village sound clock.");
  a.History.Validate(data.NativeEffectAudio,data.BattleEffectAudio,data.BattleEffectAudioByMusic);
  if(n.Phase!=PcVillagePhase.Pursuit){var cues=n.Phase==PcVillagePhase.FirstBattle?PcVillageAudio.First:PcVillageAudio.Second;var frames=n.Phase==PcVillagePhase.FirstBattle?data.NamekVillage.FirstBattleFrames.Length:data.NamekVillage.SecondBattleFrames.Length;if(a.History.Runs.Count!=1||a.History.Runs[0].StartFrame!=0||a.History.Runs[0].MovieFrames!=frames||!a.History.Runs[0].Cues.SequenceEqual(cues))throw new InvalidDataException("Saved village sound requests differ.");}
 }
}
