using System.Text.Json;
using DbzLotss.RemakeRuntime;
internal static class PcFirstEndingChecks
{
    internal static object Run(PcContent c,string rootDirectory,string reportPath)
    {
var root=Path.GetFullPath(rootDirectory);var g=PcSession.LoadSave(c,File.ReadAllText(Path.Combine(root,"ssj-probe/pending.pcsave.json")));
// Declared victory component; original finishing-hit and campaign assistance
// are separately recorded. This exercises the actual native reward/ending owner.
while(g.State.Battle!.EventCursor<g.State.Battle.Events.Count)g.AdvanceEvent();g.State.Battle.Enemies[0].Hp=0;g.State.Phase=PcPhase.Victory;g.State.Party[0].Hp=800;g.CompleteVictory();while(g.State.Battle?.RewardReceipt is not null)g.AdvanceEvent();
if(g.State.Story?.FinalFrieza is not{Phase:PcFinalFriezaPhase.EndingRequest,Ending:null})throw new Exception("Native victory lost its ending request.");
g.TickStory();if(g.ActiveEnding is not{Mask:5,FirstCredits:not null})throw new Exception("Fresh ending did not acquire the new drawing owner.");
var output=Path.GetFullPath(reportPath)+".files";if(Directory.Exists(output))throw new IOException("Preserve prior ending checks.");Directory.CreateDirectory(output);File.WriteAllText(Path.Combine(output,"start.pcsave.json"),g.Save());
var samples=new List<(string Directory,int Frame,int Counter,string PictureSha)>();
foreach(var directory in new[]{"ssj-final-hit-component-source","ssj-first-ending-continue-source","ending-body-cadence-source"})
{
 using var doc=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(root,directory,"report.json")));var data=doc.RootElement;
 if(!data.GetProperty("passed").GetBoolean()||data.GetProperty("nativeCoreSha256").GetString()!="ef64641eff824c8ca772b6e71ad144689d4d146f991da850bfa1eeb465125ab2"||data.GetProperty("romSha256").GetString()!="f5226e5174e8eee85ff4700a99be8e35759f41419c97295c73dd33b3cd16010c")throw new Exception("Original ending authority differs.");
 foreach(var row in data.GetProperty("rows").EnumerateArray())
 {
  var frame=row.GetProperty("frame").GetInt32();var memory=File.ReadAllBytes(Path.Combine(root,directory,$"frame{frame:0000}.wram"));if(memory.Length!=0x20000||!Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(memory)).Equals(row.GetProperty("wramSha256").GetString(),StringComparison.OrdinalIgnoreCase))throw new Exception("Original ending memory changed.");var counter=memory[0x73]|memory[0x74]<<8;
  if(memory[0x24]==17&&memory[0x25]==3&&memory[0x82]==5&&counter<8192)samples.Add((directory,frame,counter,row.GetProperty("argbSha256").GetString()!));
 }
}
var rows=new List<object>();var exact=0;var futures=0;
foreach(var group in samples.GroupBy(x=>x.Counter).OrderBy(x=>x.Key))
{
 while(g.ActiveEnding!.Counter<group.Key)g.TickStory();var before=g.Save();var pixels=PcEarlyStoryRenderer.Render(g);if(g.Save()!=before)throw new Exception("Ending drawing changed its save.");
 foreach(var sample in group)
 {
  var expected=File.ReadAllBytes(Path.Combine(root,sample.Directory,$"frame{sample.Frame:0000}.argb32"));
  if(!Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(expected)).Equals(sample.PictureSha,StringComparison.OrdinalIgnoreCase))throw new Exception("Original ending picture changed.");var count=0;
  for(var at=0;at<expected.Length;at+=4)if((expected[at]>>3)!=(pixels[at+2]>>3)||(expected[at+1]>>3)!=(pixels[at+1]>>3)||(expected[at+2]>>3)!=(pixels[at]>>3))count++;
  if(count==0)exact++;else File.WriteAllBytes(Path.Combine(output,$"{sample.Directory}-{sample.Frame}.rgba"),pixels);
  rows.Add(new{sample.Directory,sample.Frame,sample.Counter,DifferentPixels=count});
 }
 if(group.Key%31==0||group.Key is 128 or 512 or 513 or 689 or 690 or 3840 or 7936)
 {
  var copy=PcSession.Restore(c,before);if(copy.Save()!=before||!pixels.SequenceEqual(PcEarlyStoryRenderer.Render(copy)))throw new Exception("Saved ending drawing differs.");
  copy.TickStory();g.TickStory();if(copy.Save()!=g.Save())throw new Exception("Saved ending future differs from uninterrupted execution.");futures++;
 }
}
while(g.ActiveEnding!.Phase==PcEndingPhase.FirstCredits)g.TickStory();for(var i=0;i<160;i++)g.TickStory();if(g.ActiveEnding is not{Phase:PcEndingPhase.EndCard}||g.StoryNeedsTicks)throw new Exception("Ending failed to stop.");
var terminal=PcEarlyStoryRenderer.Render(g);var end=File.ReadAllBytes(Path.Combine(root,"ssj-first-ending-continue-source/frame5000.argb32"));var endDifferent=0;for(var at=0;at<end.Length;at+=4)if((end[at]>>3)!=(terminal[at+2]>>3)||(end[at+1]>>3)!=(terminal[at+1]>>3)||(end[at+2]>>3)!=(terminal[at]>>3))endDifferent++;
var malformed=0;var seed=File.ReadAllText(Path.Combine(output,"start.pcsave.json"));
foreach(var name in new[]{"version","hero","portrait","near","far","frame"})
{
 var node=System.Text.Json.Nodes.JsonNode.Parse(seed)!;var first=node["Story"]!["FinalFrieza"]!["Ending"]!["FirstCredits"]!;
 switch(name){case "version":first["Version"]=3;break;case "hero":first["HeroX"]=271;break;case "portrait":first["PortraitX"]=271;break;case "near":first["NearX"]=17001;break;case "far":first["FarX"]=9001;break;case "frame":first["FrameX"]=49;break;}
 try{PcSession.Restore(c,node.ToJsonString());throw new Exception("Malformed first-credit owner accepted: "+name);}catch(InvalidDataException){malformed++;}
}
using var parent=new PcContent(Path.Combine(root,"game-v34.pcdata"),validateImagePixels:false,deferAnimations:true);
var legacy=PcSession.LoadSave(parent,File.ReadAllText(Path.Combine(root,"ssj-probe/pending.pcsave.json")));
while(legacy.State.Battle!.EventCursor<legacy.State.Battle.Events.Count)legacy.AdvanceEvent();legacy.State.Battle.Enemies[0].Hp=0;legacy.State.Phase=PcPhase.Victory;legacy.State.Party[0].Hp=800;legacy.CompleteVictory();while(legacy.State.Battle?.RewardReceipt is not null)legacy.AdvanceEvent();legacy.TickStory();for(var i=0;i<615;i++)legacy.TickStory();
var retained=PcSession.LoadSave(c,legacy.Save());if(retained.ActiveEnding!.FirstCredits is not null)throw new Exception("An in-flight legacy ending acquired a fresh owner.");
string WithoutContent(PcSession value){var n=System.Text.Json.Nodes.JsonNode.Parse(value.Save())!;n["Content"]="";return n.ToJsonString();}
for(var i=0;i<96;i++)
{
 if(!PcEarlyStoryRenderer.Render(legacy).SequenceEqual(PcEarlyStoryRenderer.Render(retained)))throw new Exception("Retained legacy ending drawing differs.");
 legacy.TickStory();retained.TickStory();if(WithoutContent(legacy)!=WithoutContent(retained))throw new Exception("Retained legacy ending continuation differs.");
}
var retainedFirstFutures=0;
using(var oldFirst=new PcContent(Path.Combine(root,"game-v38.pcdata"),validateImagePixels:false,deferAnimations:true))
{
 var oldGame=PcSession.LoadSave(oldFirst,File.ReadAllText(Path.Combine(root,"ssj-probe/pending.pcsave.json")));
 while(oldGame.State.Battle!.EventCursor<oldGame.State.Battle.Events.Count)oldGame.AdvanceEvent();
 var oldVegeta=oldGame.State.Party.Single(p=>(p.RosterIdentity??p.Curve)==7);oldVegeta.Hp=oldVegeta.MaxHp;oldVegeta.BodyFlags=192;
 oldGame.State.Battle.Enemies[0].Hp=0;oldGame.State.Phase=PcPhase.Victory;oldGame.CompleteVictory();while(oldGame.State.Battle?.RewardReceipt is not null)oldGame.AdvanceEvent();oldGame.TickStory();
 while(oldGame.ActiveEnding!.Counter<7900)oldGame.TickStory();var kept=PcSession.LoadSave(c,oldGame.Save());
 if(kept.ActiveEnding?.FirstCredits?.Version!=1)throw new InvalidDataException("An existing version-one ending changed owners.");
 foreach(var window in new[]{(Start:7900,Count:384),(Start:10290,Count:128),(Start:11160,Count:64)})
 {
  while(oldGame.ActiveEnding!.Counter<window.Start){oldGame.TickStory();kept.TickStory();}
  for(var i=0;i<window.Count;i++)
  {
   if(!PcEarlyStoryRenderer.Render(oldGame).SequenceEqual(PcEarlyStoryRenderer.Render(kept)))throw new InvalidDataException("Existing version-one credit drawing changed.");
   oldGame.TickStory();kept.TickStory();if(WithoutContent(oldGame)!=WithoutContent(kept))throw new InvalidDataException("Existing version-one credit future changed.");retainedFirstFutures++;
  }
 }
}
File.WriteAllText(Path.Combine(output,"end.pcsave.json"),g.Save());var result=new{Exact=exact,Pictures=rows.Count,SavedFutures=futures,MalformedRefusals=malformed,LegacyPicturesAndFutures=96,RetainedVersionOnePicturesAndFutures=retainedFirstFutures,EndCardDifferentPixels=endDifferent,Rows=rows,AssistedTypedVictoryComponent=true,SourceCounterAligned=true,SourcePhysicalTimingQualified=false,CampaignComplete=false};File.WriteAllText(Path.Combine(output,"report.json"),JsonSerializer.Serialize(result));if(exact!=rows.Count||endDifferent!=0)throw new InvalidDataException($"Native ending pictures differ: {exact}/{rows.Count}, END{endDifferent}.");return result;

    }
}
