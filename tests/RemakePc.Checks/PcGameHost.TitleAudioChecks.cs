using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakePc;

internal sealed partial class PcGameHost
{
 internal static object VerifyTitleAudio(PcContent content,string audioPath)
 {
  var checks=0;void Check(bool ok,string why){checks++;if(!ok)throw new InvalidDataException(why);}
  var data=content.TitleSequence();var bank=LoadAudioBank(content,audioPath,deferSamples:true);
  using var host=new PcGameHost(content,string.Empty);
  host.sound=new(bank){Volume=1,Realtime=true};host.battleSound=new(bank,host.sound);
  host.titleSequencePresentation=new(data);var campaignBefore=host.session.Save();
  var control=new PcAudioMixer(bank){Volume=1};var events=new List<object>();var pictures=new List<object>();
  Check(Interlocked.CompareExchange(ref audioCallbackHost,host,null) is null,"Callback target already occupied.");
  try{
   using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);int peak=0,audibleBuffers=0,silentBuffers=0;string? previous=null;
   int frames=(data.Cold.Length+512+data.Attract.Length)*2;
   for(int f=0;f<frames;f++){
    var t=host.titleSequencePresentation!;
    var expected=t.Phase==PcTitleSequencePhase.Cold&&t.Frame<17?null:"battle";
    host.SynchronizeAudioPlayback(false,8);control.SetMusic(expected);
    Check(host.sound.Music==expected&&host.sound.EffectVoices==0,"Title music missing or dormant campaign leaked SFX.");
    Check(host.sound.EffectSpeed==1,"Fast-forward changed the title soundtrack.");
    if(expected!=previous){events.Add(new{Frame=f,Phase=t.Phase.ToString(),LocalFrame=t.Frame,Cue=expected});previous=expected;}
    if(t.Current is{} current&&(t.Frame is 0 or 17 or 100 or 500||t.Frame==(t.Phase==PcTitleSequencePhase.Cold?data.Cold.Length:data.Attract.Length)-1)){
     var picture=t.Render(content.Data.Title!,referenceObjects:true);var sha=Convert.ToHexString(SHA256.HashData(picture));
     Check(sha==current.ExpectedPixelsSha256,"Audio change altered original title picture.");pictures.Add(new{Frame=f,Phase=t.Phase.ToString(),LocalFrame=t.Frame,Sha256=sha});
    }
    var count=(f+1)*32000/60-f*32000/60;var actual=new short[count*2];var wanted=new short[actual.Length];
    InvokeTitleCallback(actual);control.Mix(wanted);
    Check(actual.AsSpan().SequenceEqual(wanted)&&host.sound.MusicPosition==control.MusicPosition,"Title callback lost samples or restarted the score.");
    hash.AppendData(MemoryMarshal.AsBytes(actual.AsSpan()));
    var p=actual.Select(v=>Math.Abs((int)v)).Max();peak=Math.Max(peak,p);if(p>64)audibleBuffers++;if(expected is null){Check(p==0,"Initial/repeat blank interval has stale title audio.");silentBuffers++;}
    var position=host.sound.MusicPosition;host.SynchronizeAudioPlayback(false,3);Check(host.sound.MusicPosition==position,"Repeated audio update restarted title music.");
    host.AdvanceGraphicalTitle(1d/60,false);
   }
   Check(audibleBuffers>6000&&peak>1000&&silentBuffers==34,"Opening did not contain the source soundtrack.");
   Check(host.session.Save()==campaignBefore&&host.title,"Attract playback changed campaign/save state.");
   Check(host.titleSequencePresentation!.Phase==PcTitleSequencePhase.Cold&&host.titleSequencePresentation.Frame==0,"Second title cycle did not return to its initial clock.");
   var pcmSha=Convert.ToHexString(hash.GetHashAndReset());

   var skipResults=new List<object>();
   foreach(var target in new[]{data.Cold.Select((x,i)=>(x,i)).First(v=>v.x.InputBoundary&&v.x.PrimaryEnabled).i,500,data.Cold.Length+512+100}){
    using var h=new PcGameHost(content,string.Empty);h.sound=new(bank){Volume=.37f,Muted=true};h.battleSound=new(bank,h.sound);
    h.AdvanceGraphicalTitle(0,false);for(int i=0;i<target;i++)h.AdvanceGraphicalTitle(1d/60,false);
    while(h.titleSequencePresentation!.Current is not{InputBoundary:true,PrimaryEnabled:true})h.AdvanceGraphicalTitle(1d/60,false);
    h.SynchronizeAudioPlayback(false,8);var before=new short[2048];h.FillAudioOutput(before);var pos=h.sound.MusicPosition;var cue=h.sound.Music;
    Check(cue=="battle"&&before.All(v=>v==0)&&pos>0,"Muted intro failed to progress at the original rate.");
    h.AdvanceGraphicalTitle(1d/60,true);Check(h.titleSequencePresentation.Phase==PcTitleSequencePhase.StartRebuild,"Accepted primary did not skip intro.");
    while(h.titleSequencePresentation.Phase==PcTitleSequencePhase.StartRebuild){h.AdvanceGraphicalTitle(1d/60,true);h.SynchronizeAudioPlayback(false,1);Check(h.sound.Music==cue&&h.sound.MusicPosition==pos,"Skipping restarted/lost the original title score.");}
    h.AdvanceGraphicalTitle(1d/60,true);Check(h.title&&h.titleSequencePresentation.Phase==PcTitleSequencePhase.Flat,"Held Skip started the game.");
    h.AdvanceGraphicalTitle(1d/60,false);h.AdvanceGraphicalTitle(1d/60,true);
    Check(!h.title&&h.session.OpeningActive&&h.sound.Music is null,"New Game failed to reset title audio.");
    h.SynchronizeAudioPlayback(false,1);Check(h.sound.Music==PcAudioCues.ForSession(h.session)&&h.sound.Music!="battle","New-game narration retained title audio.");
    Check(h.sound.Muted&&h.sound.Volume==.37f,"New Game changed audio preferences.");
    skipResults.Add(new{Target=target,HeldStartIgnored=true,ScoreContinuousThroughSkip=true,NewGameAudio=h.sound.Music,PreferencesPreserved=true});
   }

   // Pause/focus use the same headless synchronization function as UpdateAudio.
   host.SynchronizeAudioPlayback(false,1);for(int i=0;i<17;i++)host.AdvanceGraphicalTitle(1d/60,false);host.SynchronizeAudioPlayback(false,1);
   var mutedBuffer=new short[8192];host.sound.Muted=true;var mutePos=host.sound.MusicPosition;InvokeTitleCallback(mutedBuffer);
   Check(mutedBuffer.All(v=>v==0)&&host.sound.MusicPosition==mutePos+4096,"Mute stopped progression.");
   host.sound.Muted=false;host.SynchronizeAudioPlayback(true,1);var pausedPosition=host.sound.MusicPosition;Array.Fill(mutedBuffer,(short)123);InvokeTitleCallback(mutedBuffer);
   Check(mutedBuffer.All(v=>v==0)&&host.sound.MusicPosition==pausedPosition,"Paused/unfocused title advanced audio.");
   host.SynchronizeAudioPlayback(false,1);InvokeTitleCallback(mutedBuffer);Check(mutedBuffer.Any(v=>v!=0)&&host.sound.MusicPosition==pausedPosition+4096,"Title failed to resume after pause/focus.");
   var load=PcSession.New(content,skipOpening:true);var save=load.Save();host.InstallLoadedSession(PcSession.Restore(content,save));host.SynchronizeAudioPlayback(false,1);
   Check(!host.title&&host.sound.Music==PcAudioCues.ForSession(host.session)&&host.sound.Music!="battle","Continue retained title audio.");
   Check(host.session.Save()==save,"Audio handoff modified loaded save.");
   Check(!host.opened&&!host.soundDevice&&!host.soundLoaded,"Headless check opened a game/audio device.");
   Check(Volatile.Read(ref host.audioCallbackError) is null,"Title callback failed.");
   return new{Passed=true,Checks=checks,Cycles=2,Frames=frames,AudibleBuffers=audibleBuffers,SilentBuffers=silentBuffers,Peak=peak,PcmSha256=pcmSha,Events=events,Pictures=pictures,SkipChecks=skipResults,PauseFocusMuteResumeChecked=true,NewGameContinueChecked=true,ContentAudioUnchanged=true,NoGameWindow=true,NoAudioDevice=true,NoOriginalRuntime=true};
  }finally{Interlocked.CompareExchange(ref audioCallbackHost,null,host);}
 }
 private static unsafe void InvokeTitleCallback(Span<short> samples)
 {
  fixed(short* pointer=samples){delegate* unmanaged[Cdecl]<void*,uint,void> callback=&AudioStreamCallback;callback(pointer,(uint)(samples.Length/2));}
 }
}
