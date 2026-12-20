using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

internal static class PcGokuArrivalAvatarChecks
{
 internal sealed record Row(int Tick,string Phase,int Timer,int MovieFrame,string Action,string SavedSha,string? PictureSha,string? CorrectSha,string? Music,bool RetainGohan);
 internal sealed record Case(string Name,string ExitSha,int Encounter,Row[] Rows);
 internal static object Run(PcContent c,string mode,string input,string output)
 {
  if(Directory.Exists(output))throw new IOException("Preserve previous avatar evidence.");Directory.CreateDirectory(output);
  var capture=mode=="capture";if(!capture&&mode!="check")throw new ArgumentException("Use capture or check.");
  var checks=0;void Check(bool ok,string why){checks++;if(!ok)throw new InvalidDataException(why);}
  string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes));string StateHash(string value)=>Hash(System.Text.Encoding.UTF8.GetBytes(value));
  var cases=new List<Case>();var details=new List<object>();int pictures=0,changed=0,saves=0,protectedPixels=0;
  var old=capture?null:JsonSerializer.Deserialize<Case[]>(File.ReadAllBytes(Path.Combine(input,"baseline.json")))!;
  byte[] ReadPixels(string path){using var f=File.OpenRead(path);using var z=new GZipStream(f,CompressionMode.Decompress);using var m=new MemoryStream();z.CopyTo(m);return m.ToArray();}
  void WritePixels(string path,byte[] pixels){using var f=File.Create(path);using var z=new GZipStream(f,CompressionLevel.SmallestSize);z.Write(pixels);}
  foreach(var name in new[]{"early47","early48","late50-burter","late50-jeice","arrived50-16","arrived50-17"}){
   var folder=Path.Combine(output,name);Directory.CreateDirectory(folder);
   string saved;
   if(capture){
    var filename=name=="early47"?"ginyu-early-goku-request":name=="early48"?"ginyu-duo-early-goku-request":name=="late50-jeice"?"goku-capsule-jeice-landing":"goku-capsule-burter-landing";
    var entry=PcSession.Restore(c,File.ReadAllText(Path.Combine(input,filename+".pcsave.json")));
    if(name.StartsWith("arrived")){
     var progress=name.EndsWith("16")?16:17;entry.State.StoryFlags.Remove("quest:18");entry.State.StoryFlags.Add("quest:"+progress);entry.State.StoryFlags.Add("quest:33");entry.State.WorldPlayerGroup=0;
     var goku=PcFighter.Create(c.Data,57,0,progress==16?33:35);goku.Hp=5;goku.Ki=1;entry.State.StoredParty[entry.State.StoredParty.FindIndex(p=>p.Curve==0)]=goku;
     entry.State.Party.Add(JsonSerializer.Deserialize<PcFighter>(JsonSerializer.Serialize(goku))!);
    }
    saved=PcSession.Restore(c,entry.Save()).Save();File.WriteAllText(Path.Combine(folder,"entry.pcsave.json"),saved);
   }else saved=File.ReadAllText(Path.Combine(input,name,"entry.pcsave.json"));
   var game=PcSession.Restore(c,saved);var rows=new List<Row>();var baseline=old?.Single(x=>x.Name==name);
   for(int tick=0;game.State.Phase==PcPhase.Field;tick++){
    Check(tick<1600,"Arrival route stalled: "+name);
    var before=game.Save();var n=game.State.Story?.GokuCapsule;
    var phase=n?.Phase.ToString()??game.State.Story!.Stage.ToString();var timer=n?.Timer??0;var frame=n?.Frame??0;
    var retain=game.State.Story?.GinyuField?.Phase==PcGinyuFieldPhase.EarlyGokuRequest||game.State.Story?.GinyuDuo?.Phase==PcGinyuDuoPhase.EarlyGokuRequest||n?.Phase==PcGokuCapsulePhase.MovieFadeOut;
    var action=game.NamekStoryConfirmation?"Confirm":game.State.Dialogue is not null?"Dialogue":"Tick";
    var render=n?.Phase!=PcGokuCapsulePhase.Playback||game.NamekStoryConfirmation||frame is 0 or 1 or 1101;
    byte[]? image=null;string? sha=null;string? correct=null;
    if(render){
     image=game.State.Story!.Scene?.Kind==PcEarlySceneKind.NamekGokuCapsule?PcEarlyStoryRenderer.Render(game):PcFieldRenderer.Render(game,256,239);sha=Hash(image);pictures++;
     if(capture){
      WritePixels(Path.Combine(folder,$"{tick:D4}.rgba.gz"),image);
      if(retain){var group=game.State.WorldPlayerGroup;try{game.State.WorldPlayerGroup=1;var reference=PcFieldRenderer.Render(game,256,239);correct=Hash(reference);WritePixels(Path.Combine(folder,$"{tick:D4}.gohan.rgba.gz"),reference);}finally{game.State.WorldPlayerGroup=group;}}
     }else{
      var row=baseline!.Rows[tick];Check(sha==(row.CorrectSha??row.PictureSha),"Incorrect displayed arrival actor: "+name+"/"+tick+"/"+phase);
      if(sha!=row.PictureSha){
       changed++;var prior=ReadPixels(Path.Combine(input,name,$"{tick:D4}.rgba.gz"));var expected=ReadPixels(Path.Combine(input,name,$"{tick:D4}.gohan.rgba.gz"));
       for(int i=0;i<image.Length;i+=4){if(prior.AsSpan(i,4).SequenceEqual(expected.AsSpan(i,4))){Check(image.AsSpan(i,4).SequenceEqual(prior.AsSpan(i,4)),"Unrelated pixel changed.");protectedPixels++;}}
      }
      if(retain||tick==0||phase=="ArrivalDialogue"||game.NamekStoryConfirmation){
       var path=Path.Combine(folder,$"{tick:D4}.pcsave.json");File.WriteAllText(path,before);var restored=PcSession.Restore(c,before);Check(restored.Save()==before,"Arrival save is not canonical.");
       var again=restored.State.Story!.Scene?.Kind==PcEarlySceneKind.NamekGokuCapsule?PcEarlyStoryRenderer.Render(restored):PcFieldRenderer.Render(restored,256,239);
       Check(again.SequenceEqual(image),"Reload lost the displayed actor.");saves++;details.Add(new{Case=name,Tick=tick,Phase=phase,Save=path,Sha256=sha,Changed=sha!=row.PictureSha});
       if(retain&&timer is 0 or 8)WritePixels(Path.Combine(folder,$"{tick:D4}.rgba.gz"),image);
      }
     }
    }
    Check(game.Save()==before,"Rendering modified arrival state.");
    var current=new Row(tick,phase,timer,frame,action,StateHash(before),sha,correct,PcAudioCues.ForSession(game),retain);rows.Add(current);
    if(!capture){var r=baseline!.Rows[tick];Check(current.SavedSha==r.SavedSha&&current.Action==r.Action&&current.Music==r.Music&&current.RetainGohan==r.RetainGohan,"Arrival timing/flags/party/resources/audio changed.");}
    if(action=="Confirm")game.ContinueNamekStoryPage();else if(action=="Dialogue")game.AdvanceDialogue();else game.TickStory();
   }
   var exit=game.Save();var encounter=game.State.Battle!.Encounter;Check(encounter==(name=="early47"?77:name=="early48"?78:81),"Arrival entered the wrong fight.");
   if(!capture)Check(baseline!.Rows.Length==rows.Count&&baseline.ExitSha==StateHash(exit),"Arrival final save changed.");
   File.WriteAllText(Path.Combine(folder,"exit.pcsave.json"),exit);cases.Add(new(name,StateHash(exit),encounter,rows.ToArray()));
  }
  File.WriteAllBytes(Path.Combine(output,"baseline.json"),JsonSerializer.SerializeToUtf8Bytes(cases));
  var report=new{Passed=true,Mode=mode,Checks=checks,Cases=cases.Count,TimelineStates=cases.Sum(x=>x.Rows.Length),Pictures=pictures,ChangedPictures=changed,ProtectedPixels=protectedPixels,SavedContinuations=saves,InstalledPictures=details,AssistedFixtures=true,ActualPlayerFilesTouched=false,NoGameWindow=true,NoAudioDevice=true,NoOriginalRuntime=true};
  File.WriteAllBytes(Path.Combine(output,"checks.json"),JsonSerializer.SerializeToUtf8Bytes(report,new JsonSerializerOptions{WriteIndented=true}));return new{report.Passed,report.Checks,report.Cases,report.TimelineStates,report.Pictures,report.ChangedPictures,report.ProtectedPixels,report.SavedContinuations};
 }
}
