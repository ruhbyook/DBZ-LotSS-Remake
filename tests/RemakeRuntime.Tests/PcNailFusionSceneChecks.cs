using System.Text.Json;
using DbzLotss.RemakeRuntime;

internal static class PcNailFusionSceneChecks
{
    internal static object Run(PcContent content,string configPath)
    {
using var input=JsonDocument.Parse(File.ReadAllBytes(configPath));var config=input.RootElement;
var root=config.GetProperty("Root").GetString()!;
string Hash(byte[] bytes)=>Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes));
var reports=new Dictionary<string,JsonElement>();
foreach(var item in config.GetProperty("OriginalReports").EnumerateArray())
{
 var directory=item.GetProperty("Directory").GetString()!;var bytes=File.ReadAllBytes(Path.Combine(directory,"report.json"));
 if(!Hash(bytes).Equals(item.GetProperty("ReportSha256").GetString(),StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Changed original fusion report.");
 using var report=JsonDocument.Parse(bytes);var doc=report.RootElement;
 if(!doc.GetProperty("passed").GetBoolean()||doc.GetProperty("romSha256").GetString()!="f5226e5174e8eee85ff4700a99be8e35759f41419c97295c73dd33b3cd16010c"||doc.GetProperty("nativeCoreSha256").GetString()!="ef64641eff824c8ca772b6e71ad144689d4d146f991da850bfa1eeb465125ab2")throw new InvalidDataException("Unqualified original fusion capture.");
 reports.Add(Path.GetFileName(directory),doc.Clone());
}
byte[] Original(string folder,int frame,string extension)
{
 var bytes=File.ReadAllBytes(Path.Combine(root,folder,$"frame{frame:0000}."+extension));var row=reports[folder].GetProperty("rows").EnumerateArray().Single(r=>r.GetProperty("frame").GetInt32()==frame);
 var key=extension=="wram"?"wramSha256":"argbSha256";
 if(!Hash(bytes).Equals(row.GetProperty(key).GetString(),StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Changed original fusion picture/records.");return bytes;
}
var seed=File.ReadAllBytes(config.GetProperty("Seed").GetString()!);
if(!Hash(seed).Equals(config.GetProperty("SeedSha256").GetString(),StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Changed initial native fusion seed.");
var g=PcSession.LoadSave(content,System.Text.Encoding.UTF8.GetString(seed));
var ram=Original("nail-land-talk-source",542,"wram");
int W(byte[] b,int at)=>b[at]|b[at+1]<<8;int L(byte[] b,int at)=>W(b,at)|b[at+2]<<16;
PcFighter Record(byte[] b,int a)
{
 var p=PcFighter.Create(content.Data,b[a+1],b[a+28],b[a+2]);p.Hp=W(b,a+3);p.Ki=b[a+5];p.Bp=L(b,a+7);p.MaxHp=W(b,a+10);p.MaxKi=b[a+12];p.Experience=L(b,a+15);p.BodyFlags=b[a];p.Unavailable=(b[a]&64)==0;p.RosterIdentity=b[a+28];p.Status=b[a+25];p.Attack=b[a+20];p.Defense=b[a+21];p.Style=b[a+22];p.BattleFavorite=b[a+27];p.BattleRage=b[a+14];return p;
}
var active=Enumerable.Range(0,9).Select(i=>0xB00+i*32).Where(a=>ram[a]>=128).Select(a=>Record(ram,a)).ToArray();
var retained=new[]{1,7,11}.Select(c=>Record(ram,0x2800+c*32)).ToArray();g.State.Party=active.ToList();
g.State.StoredParty=new[]{1,2,3,4,5,6,7,11}.Select(c=>Record(ram,0x2800+c*32)).ToList();
g.State.FirstFriezaField!.WaitingOrder=retained.Select(p=>p.Curve!.Value).ToArray();g.State.FirstFriezaField.ReviveOrder=active.Skip(1).Select(p=>p.Curve!.Value).ToArray();
var enemy=PcFighter.Create(content.Data,ram[0xE01]);enemy.Level=ram[0xE02];enemy.Hp=W(ram,0xE03);enemy.Ki=W(ram,0xE05);enemy.Bp=L(ram,0xE07);enemy.MaxHp=W(ram,0xE0A);enemy.MaxKi=W(ram,0xE0C);enemy.FormationSlot=0;g.State.FirstFriezaField.Opponent=enemy;
g.State.X=W(ram,0x1A2);g.State.Y=W(ram,0x1A4);g.State.Facing=ram[0xD59];g.State.LastMovedTick=0;g.State.Flying=false;g.State.FlightMotion=null;g.State.FastFlightTick=null;g.State.Region=ram[0x1B2];g.State.FieldEncounterInitialized=true;g.State.TestAssisted=true;
g.State.StoryFlags.RemoveWhere(s=>s.StartsWith("quest:",StringComparison.Ordinal));for(int f=0;f<256;f++)if((ram[0x170+(f>>3)]&(1<<(f&7)))!=0)g.State.StoryFlags.Add("quest:"+f);
g=PcSession.Restore(content,g.Save());File.WriteAllText(Path.Combine(root,"native-source-aligned-field.pcsave.json"),g.Save());g.Talk();if(g.State.Dialogue?.Script!=254)throw new InvalidDataException("Expected public Nail dialogue254.");
var rows=new List<object>();var futures=0;var guards=0;
void Reject(Action<PcFirstFriezaState> edit)
{
 var save=JsonSerializer.Deserialize<PcSave>(g.Save())!;edit(save.Story!.Frieza!);
 try{PcSession.Restore(content,JsonSerializer.Serialize(save));}catch(InvalidDataException){guards++;return;}
 throw new InvalidDataException("Malformed fusion continuation accepted.");
}
void Step(Action<PcSession> action){var save=g.Save();var copy=PcSession.Restore(content,save);action(g);action(copy);if(g.Save()!=copy.Save()||PcSession.Restore(content,g.Save()).Save()!=g.Save())throw new InvalidDataException("Saved public future diverged.");futures++;}
void Compare(string name,string folder,int frame)
{
 var file=Path.Combine(root,folder,$"frame{frame:0000}");var reference=Original(folder,frame,"argb32");var wram=Original(folder,frame,"wram");
 for(var i=0;g.DialogueTextRevealing;i++){if(i>3000)throw new InvalidDataException("Text not finite.");g.TickDialogueText(false);}
 g.State.Ticks=W(wram,0x4F)-2-g.State.Story!.Frieza!.FusionClockOffset;var before=g.Save();var actual=PcDialogueRenderer.Compose(g,PcEarlyStoryRenderer.Render(g));if(g.Save()!=before)throw new InvalidDataException("Drawing changes state.");File.WriteAllBytes(Path.Combine(root,"native-"+name+".rgba"),actual);
 var wrong=0;var upper=0;var footer=0;var minX=256;var minY=239;var maxX=-1;var maxY=-1;
 for(var y=0;y<239;y++)for(var x=0;x<256;x++){var at=(y*256+x)*4;var equal=at+3<actual.Length&&(actual[at]>>3)==(reference[at+2]>>3)&&(actual[at+1]>>3)==(reference[at+1]>>3)&&(actual[at+2]>>3)==(reference[at]>>3);if(equal)continue;wrong++;if(y<224)upper++;else footer++;minX=Math.Min(minX,x);maxX=Math.Max(maxX,x);minY=Math.Min(minY,y);maxY=Math.Max(maxY,y);}
 rows.Add(new{Name=name,Original=folder,Frame=frame,Different=wrong,Upper=upper,Footer=footer,Box=new[]{minX,minY,maxX,maxY},NativeHeight=actual.Length/1024,Script=g.State.Dialogue?.Script,Page=g.State.Dialogue?.Page});
}
Compare("nail-page-0","nail-land-talk-source",542);
for(var i=1;i<=6;i++){Step(x=>x.AdvanceDialogue());Compare("nail-page-"+i,"nail-fusion-pages-source",i*704);}
Step(x=>x.AdvanceDialogue());var phases=new List<object>();var filmRows=new List<object>();
Reject(n=>n.FusionCadence=2);Reject(n=>n.FusionClockOffset=1);Reject(n=>n.FusionClockOffset=-1025);
Reject(n=>{n.FusionCadence=0;n.FusionClockOffset=-1;});Reject(n=>n.Timer=48);
Reject(n=>{n.Phase=PcFirstFriezaPhase.Fusion;n.Frame=328;});
Reject(n=>{n.Phase=PcFirstFriezaPhase.FusionReturn;n.Frame=328;n.Timer=189;});
for(var i=0;g.StoryNeedsTicks;i++)
{
 if(i>1000)throw new InvalidDataException("Fusion not finite.");var n=g.State.Story!.Frieza!;
 if(n.Timer==0&&n.Frame==0)phases.Add(new{Tick=i,n.Phase,g.State.Ticks});
 var sourceFrame=i+1;var sourceFolder=sourceFrame<500?"nail-fusion-film-source":"nail-fusion-return-film-source";
 var sourceFile=Path.Combine(root,sourceFolder,$"frame{sourceFrame:0000}.argb32");
 if(File.Exists(sourceFile))
 {
  var expected=Original(sourceFolder,sourceFrame,"argb32");var actual=PcEarlyStoryRenderer.Render(g);var wrong=0;var minX=256;var minY=239;var maxX=-1;var maxY=-1;
  for(var y=0;y<239;y++)for(var x=0;x<256;x++){var at=(y*256+x)*4;if(at+3<actual.Length&&(actual[at]>>3)==(expected[at+2]>>3)&&(actual[at+1]>>3)==(expected[at+1]>>3)&&(actual[at+2]>>3)==(expected[at]>>3))continue;wrong++;minX=Math.Min(minX,x);maxX=Math.Max(maxX,x);minY=Math.Min(minY,y);maxY=Math.Max(maxY,y);}
  filmRows.Add(new{SourceFrame=sourceFrame,n.Phase,n.Timer,n.Frame,g.State.Ticks,n.FusionClockOffset,Different=wrong,Box=new[]{minX,minY,maxX,maxY}});
  if(sourceFrame%16==0||sourceFrame is 1 or 2 or 11 or 12)File.WriteAllBytes(Path.Combine(root,$"native-timeline{sourceFrame:0000}.rgba"),actual);
 }
 if(n.Phase==PcFirstFriezaPhase.Fusion)File.WriteAllBytes(Path.Combine(root,$"native-fusion{n.Frame:000}.rgba"),PcEarlyStoryRenderer.Render(g));
 Step(x=>x.TickStory());
}
Compare("power-page-0","nail-fusion-film-source",700);
File.WriteAllText(Path.Combine(root,"native-power-dialogue.pcsave.json"),g.Save());
Step(x=>x.AdvanceDialogue());
for(var i=0;g.DialogueTextRevealing;i++){if(i>3000)throw new InvalidDataException("Power text not finite.");g.TickDialogueText(false);}
var page=g.CurrentDialoguePage!;var filled=PcDialogueRenderer.Compose(g,PcEarlyStoryRenderer.Render(g));var blank=PcDialogueRenderer.ComposePage(g,PcEarlyStoryRenderer.Render(g),page with{Text=""},continuation:false);var textPixels=0;
File.WriteAllBytes(Path.Combine(root,"native-power-page-1-wrapped.rgba"),filled);
for(var y=0;y<239;y++)for(var x=0;x<256;x++){var at=(y*256+x)*4;if(filled.AsSpan(at,4).SequenceEqual(blank.AsSpan(at,4)))continue;if(x<72||x>=240||y<151||y>=232)throw new InvalidDataException("Power text escapes its original game window at"+x+","+y);textPixels++;}
if(textPixels==0)throw new InvalidDataException("Missing wrapped power dialogue.");
Step(x=>x.AdvanceDialogue());
for(var i=0;g.State.Dialogue is null;i++){if(i>200||!g.StoryNeedsTicks)throw new InvalidDataException("Fusion return caption not reachable.");Step(x=>x.TickStory());}
Compare("resume-caption","fusion-power-and-resume-source",1408);
var expectedResume=Original("fusion-power-and-resume-source",1408,"wram");
var p2=g.State.StoredParty.Single(p=>p.Curve==2);var at2=0x2840;
if(p2.Level!=expectedResume[at2+2]||p2.Hp!=W(expectedResume,at2+3)||p2.Ki!=expectedResume[at2+5]||p2.Bp!=L(expectedResume,at2+7)||p2.MaxHp!=W(expectedResume,at2+10)||p2.Experience!=L(expectedResume,at2+15))throw new InvalidDataException("Fusion award differs from actual source stored Piccolo.");
foreach(var p in g.State.Party){var a=Enumerable.Range(0,9).Select(i=>0xB00+i*32).Single(a=>expectedResume[a]>=192&&expectedResume[a+28]==p.Curve);if(p.Hp!=W(expectedResume,a+3)||p.Ki!=expectedResume[a+5]||p.Bp!=L(expectedResume,a+7)||p.Experience!=L(expectedResume,a+15))throw new InvalidDataException("Waiting party resources differ from actual source.");}
Step(x=>x.AdvanceDialogue());for(var i=0;g.State.Story!.Frieza!.Phase!=PcFirstFriezaPhase.NextBattleRequest;i++){if(i>200||!g.StoryNeedsTicks)throw new InvalidDataException("Next Frieza request not reachable.");Step(x=>x.TickStory());}
if(!g.State.FirstFriezaField!.Fused||!g.QuestFlag(154)||!g.State.Party.Select(p=>p.Curve).SequenceEqual(new int?[]{1,7,11})||g.State.X!=576||g.State.Y!=648)throw new InvalidDataException("Wrong native fusion/party/map return.");
File.WriteAllText(Path.Combine(root,"native-fusion-next-battle.pcsave.json"),g.Save());Step(x=>x.TickStory());if(g.State.Battle?.Encounter!=83)throw new InvalidDataException("Wrong resumed Freeza encounter.");
// A real older mid-movie save retains its established165-frame path. The
// explicit cursor component uses the same validated native film boundary.
var legacy=PcSession.LoadSave(content,File.ReadAllText(Path.Combine(root,"native-power-dialogue.pcsave.json")));
legacy.State.Story!.Frieza!.FusionCadence=0;legacy.State.Story.Frieza.FusionClockOffset=0;legacy.State.Story.Frieza.Phase=PcFirstFriezaPhase.Fusion;legacy.State.Story.Frieza.Frame=77;legacy.State.Story.Frieza.Timer=0;legacy.State.Dialogue=null;
legacy=PcSession.Restore(content,legacy.Save());var oldFrames=0;
while(legacy.State.Story!.Frieza!.Phase==PcFirstFriezaPhase.Fusion){var n=legacy.State.Story.Frieza;if(!PcEarlyStoryRenderer.Render(legacy).SequenceEqual(content.Pixels(content.Data.FirstFrieza.FusionFrames[n.Frame])))throw new InvalidDataException("Legacy fusion frame changed.");var copy=PcSession.Restore(content,legacy.Save());legacy.TickStory();copy.TickStory();if(legacy.Save()!=copy.Save())throw new InvalidDataException("Legacy saved future diverges.");oldFrames++;}
if(oldFrames!=88||legacy.State.Story.Frieza.Frame!=165)throw new InvalidDataException("Legacy fusion was restarted or extended.");
var result=new{Passed=rows.All(r=>(int)r.GetType().GetProperty("Different")!.GetValue(r)! == 0)&&filmRows.All(r=>(int)r.GetType().GetProperty("Different")!.GetValue(r)! == 0),Rows=rows,FilmRows=filmRows,Phases=phases,SavedFutures=futures,MalformedContinuationsRejected=guards,CompletePictures=rows.Count,ConsecutiveFusionPictures=filmRows.Count,ComparedRgb555Pixels=(long)(rows.Count+filmRows.Count)*256*239,LegacyMovieFrames=oldFrames,PowerTextWrapped=true,ActualSourceAwardAndWaitingResources=true,NextFreezaEncounter=83,SourceRosterAndDrawingClockComponents=true,EarnedCampaign=false,PlayerFilesTouched=false};
return result;
    }
}
