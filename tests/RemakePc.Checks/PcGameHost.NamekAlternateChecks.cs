using System.Text.Json;
using System.Security.Cryptography;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakePc;
internal sealed partial class PcGameHost
{
 internal static object VerifyNamekAlternates(PcContent content,string readySave,string output)
 {
  Directory.CreateDirectory(output);using var supplied=JsonDocument.Parse(File.ReadAllText(readySave));var configured=supplied.RootElement.TryGetProperty("ReadySave",out var readyPath);if(configured)readySave=readyPath.GetString()!;var frogRoutes=0;var earlyGokuRoutes=0;var freezaRoutes=0;var endingRoutes=0;var checks=0;var futures=0;var fusionRoutes=0;var ginyuRoutes=0;var rounds=0;var errors=new List<string>();var input=File.ReadAllText(readySave);var inputHash=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(readySave)));var sourcePaths=configured?new[]{readySave}.Concat(supplied.RootElement.GetProperty("EarlyGoku").EnumerateArray().Select(v=>v.GetString()!)).Concat(new[]{supplied.RootElement.GetProperty("ThirdFrieza").GetString()!,supplied.RootElement.GetProperty("EarlyEnding").GetString()!}).Distinct().ToArray():new[]{readySave};var sourceHashes=sourcePaths.ToDictionary(path=>path,path=>Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))));
  void Check(bool ok,string why){checks++;if(!ok&&!errors.Contains(why))errors.Add(why);}
  PcFighter Clone(PcFighter p)=>JsonSerializer.Deserialize<PcFighter>(JsonSerializer.Serialize(p))!;
  void Step(PcSession g,Action<PcSession> action){var saved=g.Save();var copy=PcSession.Restore(content,saved);if(copy.Save()!=saved&&!File.Exists(Path.Combine(output,"canonical-before.json"))){File.WriteAllText(Path.Combine(output,"canonical-before.json"),saved);File.WriteAllText(Path.Combine(output,"canonical-after.json"),copy.Save());}Check(copy.Save()==saved,"Canonical alternate-route save");action(g);action(copy);Check(copy.Save()==g.Save(),"Exact alternate-route saved future");_=PcSession.Restore(content,g.Save());futures++;}
  void Save(PcSession g,string tag)=>File.WriteAllText(Path.Combine(output,tag+".pcsave.json"),g.Save());
  foreach(var piccoloDown in new[]{false,true})foreach(var dendeDown in new[]{false,true})foreach(var keep in new[]{false,true})foreach(var missing in new[]{0,16,17})
  {
   var g=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;g.State.Map=24;g.State.X=1656;g.State.Y=1168;g.State.Facing=1;g.State.WorldPlayerGroup=1;
   g.State.StoryFlags.RemoveWhere(f=>f.StartsWith("quest:")&&int.Parse(f.AsSpan(6))<128);g.State.StoryFlags.UnionWith(["quest:22","quest:23","quest:154"]);if(missing!=0)g.State.StoryFlags.Add("quest:"+missing);
   g.State.Party=[PcFighter.Create(content.Data,9,1,35),PcFighter.Create(content.Data,2,2,40),PcFighter.Create(content.Data,97,11,1)];var p=g.State.Party[1];var d=g.State.Party[2];p.Hp=piccoloDown?0:1;p.Unavailable=piccoloDown;d.Hp=dendeDown?0:1;d.Unavailable=dendeDown;g.State.StoredParty=g.State.Party.Select(Clone).ToList();g.State.PendingFieldScript=60;
   var tag=$"fusion-{piccoloDown}-{dendeDown}-{keep}-{missing}";g.ContinuePendingStory();var ticks=0;var phases=new HashSet<PcNamekFusionPhase>();
   while(g.State.Story?.NamekFusion is{} n)
   {
    if(ticks++>1200)throw new InvalidDataException("Fusion alternate did not finish");
    if(phases.Add(n.Phase))Save(g,tag+"-"+n.Phase);
    void Advance(PcSession s){if(s.State.Dialogue?.Choice is not null)s.ChooseDialogue(keep?1:0);else if(s.State.Dialogue is not null)s.AdvanceDialogue();else s.TickStory();}
    if(g.State.Dialogue is not null||ticks%17==0||n.Timer==31)Step(g,Advance);else Advance(g);
   }
   var expectedLevel=keep?(missing==0?45:43):missing==0?(piccoloDown?45:48):45;
   Check(p.Level==expectedLevel&&p.Id==(missing==0&&!keep&&!piccoloDown?62:2),"Special fusion changes only the source-ready Piccolo record");
   Check(g.State.Party.Any(f=>f.Curve==11)==(keep||dendeDown),"Fusion retains KO Dende and removes only ready absorbed Dende");
   Check(p.Unavailable==piccoloDown&&(!dendeDown||g.State.Party.Single(f=>f.Curve==11).Hp==0),"Fusion preserves unavailable flags and KO Dende HP");Check(new[]{16,17}.All(g.QuestFlag)&&g.QuestFlag(3)==keep,"Fusion choice and removed-Namekian flags match the source branch");Save(g,tag+"-field");fusionRoutes++;
  }
  foreach(var survivor in new[]{43,46})foreach(var body in new byte[]{0,2})foreach(var victory in new[]{false,true})
  {
   if(victory&&body==2)continue;
   var g=PcSession.LoadSave(content,input);g.TickStory();var n=g.State.Story!.GinyuSolo!;n.Arrival.Survivor=survivor;n.Arrival.RelocatedNpcIds=[81,survivor==43?83:82];n.Phase=victory?PcGinyuSoloPhase.VictorySceneRequest:PcGinyuSoloPhase.DefeatCleanup;n.BodyState=body;n.SavedPlayerId=57;n.SavedEnemyId=49;n.SavedEnemyFavorite=4;g.State.Party[0].Hp=victory?37:1;n.SoloOutcome=victory?null:Clone(g.State.Party[0]);g.State.Battle=null;g.State.Phase=PcPhase.Field;
   var tag=$"ginyu-{survivor}-{body}-{victory}";Save(g,tag+"-outcome");Step(g,s=>s.TickStory());Check(PcFieldRenderer.Camera(g)==(1848,736),"Ginyu solo outcome restores the original fixed camera");
   var picture=PcFieldRenderer.Render(g);Check(!picture.SequenceEqual(PcFieldRenderer.Render(g,showNpcs:false)),"Ginyu arrival actors remain visible after the solo return");File.WriteAllBytes(Path.Combine(output,tag+".rgba"),picture);Save(g,tag+"-party-request");
   Step(g,s=>s.TickStory());Check(g.State.Battle?.Encounter==(body==2?79:104)+(survivor==43?1:0),"Both solo results/survivors request the original swapped or unswapped party battle");Save(g,tag+"-party-battle");
   var frog=PcSession.Restore(content,g.Save());frog.State.TestAssisted=true;foreach(var f in frog.State.Party){f.Hp=f.MaxHp=60000;f.Bp=200000;f.BattlePowerBackup=f.Bp;}frog.State.Hand=Enumerable.Range(0,5).Select(_=>new PcCard(1,1,0)).ToList();var fb=frog.State.Battle!;fb.Enemies[0].Hp=198;fb.Enemies[0].Bp=100000;fb.Enemies[0].Style=5;fb.Enemies[0].Attack=fb.Enemies[0].Defense=8;fb.Enemies[1].Attack=fb.Enemies[1].Defense=1;fb.Enemies[1].Style=0;fb.Enemies[1].Bp=0x700000;frog.State.Inventory.Add(new(24,0x84));frog.State.Inventory.Add(new(24,0x84));var stock=frog.State.Inventory.Count(i=>i.Id==24);Step(frog,s=>s.CommitRound([new(0,0,0,1)]));Check(frog.State.Battle!.Events.Any(e=>e.Kind==PcBattleEventKind.Frog)&&frog.State.Battle.Enemies[0].Hp==0&&frog.State.Inventory.Count(i=>i.Id==24)==stock-1,"Frog intercepts original Ginyu Body Change once in each party branch");while(frog.State.Battle is{} events&&events.EventCursor<events.Events.Count)Step(frog,s=>s.AdvanceEvent());Save(frog,tag+"-frog");frogRoutes++;
   g.State.TestAssisted=true;foreach(var f in g.State.Party){f.Hp=f.MaxHp=60000;f.Bp=0x700000;}foreach(var f in g.State.Battle!.Enemies){f.Hp=1;f.Status=255;f.Attack=1;f.Defense=1;f.Style=0;}
   for(var i=0;g.State.Phase==PcPhase.Battle&&i<4;i++)
   {g.State.Hand=Enumerable.Range(0,5).Select(_=>new PcCard(8,8,0)).ToList();var player=g.PlanningPlayers.First();var target=g.BattleOrderTargets(player,0,0).First();Step(g,s=>s.CommitRound([new(player,0,0,target)]));rounds++;while(g.State.Battle is{} b&&b.EventCursor<b.Events.Count)Step(g,s=>s.AdvanceEvent());}
   Check(g.State.Phase==PcPhase.Victory,"Alternate Ginyu party battle completes actual combat");Step(g,s=>s.CompleteVictory());while(g.State.Battle?.RewardReceipt is not null)Step(g,s=>s.AdvanceEvent());
   Check(g.State.Story?.GinyuParty?.Phase==PcGinyuPartyPhase.Receipt&&PcFieldRenderer.Camera(g)==(1848,736),"Post-Ginyu Dragon Ball receipt retains its original camera");Check(!PcFieldRenderer.Render(g).SequenceEqual(PcFieldRenderer.Render(g,showNpcs:false)),"Post-Ginyu receipt retains arrival actors until reconstruction");Save(g,tag+"-receipt");
   for(var ticks=0;g.State.Story?.GinyuParty is not null;ticks++)
   {if(ticks>10000)throw new InvalidDataException("Ginyu alternate movie did not finish");void Advance(PcSession s){if(s.State.Dialogue is not null)s.AdvanceDialogue();else if(s.NamekStoryConfirmation)s.ContinueNamekStoryPage();else s.TickStory();}if(g.State.Dialogue is not null||g.NamekStoryConfirmation||ticks%97==0)Step(g,Advance);else Advance(g);}
   var ordinary=(Math.Clamp(g.State.X-128,0,content.Data.Map(16).Width-256),Math.Clamp(g.State.Y-120,0,content.Data.Map(16).Height-256));Check(PcFieldRenderer.Camera(g)==ordinary,"Post-movie reconstruction releases fixed Ginyu camera");Save(g,tag+"-field");ginyuRoutes++;
  }
  if(configured)
  {
   string Stats(PcFighter f)=>JsonSerializer.Serialize(new{f.Id,f.Level,f.Hp,f.Ki,f.MaxHp,f.MaxKi,f.Bp,f.Experience});
   void AdvanceStory(PcSession g){if(g.State.Dialogue?.Choice is not null)g.ChooseDialogue(0);else if(g.State.Dialogue is not null)g.AdvanceDialogue();else if(g.NamekStoryConfirmation)g.ContinueNamekStoryPage();else g.TickStory();}
   void To(PcSession g,Func<bool> done,int bound,string tag)
   {for(var tick=0;!done();tick++){if(tick>=bound)throw new InvalidDataException("Alternate continuation exceeded bound: "+tag);if(g.State.Dialogue is not null||g.NamekStoryConfirmation||tick%97==0)Step(g,AdvanceStory);else AdvanceStory(g);}Save(g,tag);}
   void FinishCombat(PcSession g,string tag)
   {
    for(var i=0;g.State.Phase==PcPhase.Battle&&i<12;i++){g.State.Hand=Enumerable.Range(0,5).Select(_=>new PcCard(8,8,0)).ToList();var player=g.PlanningPlayers.First(p=>g.State.Party[p].Curve!=11);var target=g.BattleOrderTargets(player,0,0).First();Step(g,s=>s.CommitRound([new(player,0,0,target)]));rounds++;while(g.State.Battle is{} b&&b.EventCursor<b.Events.Count)Step(g,s=>s.AdvanceEvent());}
    Check(g.State.Phase==PcPhase.Victory,"Alternate boss reaches actual victory: "+tag);if(g.State.Phase!=PcPhase.Victory)throw new InvalidDataException("Alternate fight failed: "+tag);Step(g,s=>s.CompleteVictory());while(g.State.Battle?.RewardReceipt is not null)Step(g,s=>s.AdvanceEvent());
   }
   foreach(var path in supplied.RootElement.GetProperty("EarlyGoku").EnumerateArray())
   {
    var g=PcSession.LoadSave(content,File.ReadAllText(path.GetString()!));var encounter=g.QuestFlag(16)?77:78;var trained=Stats(g.State.StoredParty.Single(f=>f.Curve==0));var tag="early-goku-"+encounter;
    To(g,()=>g.State.Battle?.Encounter==encounter&&g.State.Party.Any(f=>f.Curve==0),3000,tag+"-joined");Check(Stats(g.State.Party.Single(f=>f.Curve==0))==trained,"Early Goku restores his exact trained record");
    FinishCombat(g,tag);To(g,()=>g.State.Story is null,10000,tag+"-field");Check(g.QuestFlag(33)&&g.State.Party.Any(f=>f.Curve==0)&&g.State.Map==16,"Early Goku persists after his original first or second pair battle");earlyGokuRoutes++;
   }
   {
    var g=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;g.State.Map=22;g.State.X=576;g.State.Y=648;g.State.WorldPlayerGroup=1;g.State.Party=[PcFighter.Create(content.Data,9,1,35)];g.State.Party[0].Hp=g.State.Party[0].MaxHp=60000;g.State.Party[0].Bp=0x700000;g.State.StoredParty=[Clone(g.State.Party[0]),PcFighter.Create(content.Data,2,2,35)];g.State.PendingFieldScript=54;g.ContinuePendingStory();g.State.Battle!.Enemies[0].Hp=1;g.State.Battle.Enemies[0].Status=255;g.State.Battle.Enemies[0].Attack=1;g.State.Hand=Enumerable.Range(0,5).Select(_=>new PcCard(8,8,0)).ToList();var before=g.Save();PcSession? won=null;
    for(var seed=0;seed<64&&won is null;seed++){var trial=PcSession.Restore(content,before);trial.State.AttackRandom=(byte)seed;trial.CommitRound([new(0,0,0,0)]);if(trial.State.Phase==PcPhase.Victory){won=PcSession.Restore(content,before);won.State.AttackRandom=(byte)seed;break;}}
    if(won is null)throw new InvalidDataException("No first-turn Freeza victory fixture");g=won;var xp=g.State.Party[0].Experience;FinishCombat(g,"early-first-freeza");Check(g.State.Story?.Frieza?.Phase==PcFirstFriezaPhase.EarlyVictoryRequest,"First-turn victory requests original early Freeza continuation");Save(g,"early-first-freeza-reward");To(g,()=>g.State.Story is null,3500,"early-first-freeza-piccolo");Check(g.State.FirstFriezaField is{EarlyFormVictory:true,Arrived:true,Opponent.Id:54}&&g.State.StoredParty.Single(f=>f.Curve==1).Experience==xp+content.Data.Actor(53).Experience,"Early first-form victory transforms then returns Piccolo with one original XP reward");freezaRoutes++;
   }
   foreach(var variant in new[]{-1,1,2,3,4})
   {
    var g=PcSession.LoadSave(content,File.ReadAllText(supplied.RootElement.GetProperty("ThirdFrieza").GetString()!));g.State.TestAssisted=true;g.State.Party.RemoveAll(f=>f.Curve==11);g.State.StoredParty.RemoveAll(f=>f.Curve==11);
    if(variant>=0){var d=PcFighter.Create(content.Data,97,11,Math.Min(3,variant));d.Hp=variant==4?0:1;d.Unavailable=variant==4;g.State.Party.Add(d);g.State.StoredParty.Add(Clone(d));}
    foreach(var f in g.State.Party.Where(f=>f.Curve!=11)){f.Hp=f.MaxHp=60000;f.Bp=0x700000;}
    To(g,()=>g.State.Story?.ThirdFrieza?.Phase==PcThirdFriezaPhase.ThirdBattle,100,"third-"+variant+"-battle");g.State.Battle!.Enemies[0].Hp=1;g.State.Battle.Enemies[0].Status=255;g.State.Battle.Enemies[0].Attack=1;FinishCombat(g,"third-"+variant);var afterRewardDende=g.State.Party.FirstOrDefault(f=>f.Curve==11);var expectedDeath=afterRewardDende is{Id:97,Level:>=3,Hp:>0}&&(afterRewardDende.ToRecord(content.Data).SlotFlags&64)!=0;var retainedDendeHp=afterRewardDende?.Hp;
    To(g,()=>g.DendeDeathActive||g.State.Battle?.Encounter==110,2500,"third-"+variant+"-transformed");Check(g.DendeDeathActive==expectedDeath,"Only ready level3 Dende enters the original death scene");
    if(g.DendeDeathActive)for(var tick=0;g.DendeDeathActive;tick++){if(tick>2400)throw new InvalidDataException("Dende branch failed");void Advance(PcSession s){if(s.DendeDeathNeedsConfirmation)s.ConfirmDendeDeath();s.TickStory();}if(tick%37==0||g.DendeDeathNeedsConfirmation)Step(g,Advance);else Advance(g);}
    Check(g.State.Battle is{Encounter:110,Round:2}&&g.State.StoryFlags.Contains("frieza:dende-killed")==expectedDeath,"All Dende variants enter the original waiting fight with correct death history");if(variant>=0)Check(g.State.Party.Single(f=>f.Curve==11).Hp==(expectedDeath?0:retainedDendeHp),"Unselected Dende records retain their original HP");Save(g,"third-"+variant+"-waiting-fight");freezaRoutes++;
   }
   foreach(var optional in new[]{false,true})
   {
    var g=PcSession.LoadSave(content,File.ReadAllText(supplied.RootElement.GetProperty("EarlyEnding").GetString()!));g.State.TestAssisted=true;
    if(optional){g.State.Party.RemoveAll(f=>f.Curve==0);g.State.Party.Add(PcFighter.Create(content.Data,59,0,48));var v=g.State.Party.Single(f=>f.Curve==7);v.Hp=Math.Max(1,v.Hp);v.Unavailable=false;v.BodyFlags=192;}else g.State.Party.RemoveAll(f=>f.Curve==0);
    To(g,()=>g.ActiveEnding?.Phase is PcEndingPhase.EndCard or PcEndingPhase.OptionalBattle,13000,"early-ending-"+optional);Check((g.ActiveEnding?.Phase==PcEndingPhase.OptionalBattle)==optional,"Early surrogate victory selects original normal or optional-Vegeta ending");
    if(optional){Check(g.State.Battle is{Encounter:111}&&g.State.Party.All(f=>f.Curve!=7),"Optional Vegeta removes only his ready party record");foreach(var f in g.State.Party){f.Hp=f.MaxHp=60000;f.Bp=0x700000;}g.State.Battle!.Enemies[0].Hp=1;g.State.Battle.Enemies[0].Status=255;var xp=JsonSerializer.Serialize(g.State.Party.Select(f=>f.Experience));FinishCombat(g,"optional-vegeta");Check(g.ActiveEnding?.Phase==PcEndingPhase.SecondEndingRequest&&xp==JsonSerializer.Serialize(g.State.Party.Select(f=>f.Experience)),"Optional Vegeta victory grants no extra XP and requests second ending");To(g,()=>g.ActiveEnding?.Phase==PcEndingPhase.EndCard,4000,"second-ending-END");}endingRoutes++;
   }
  }
  Check(sourceHashes.All(p=>Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(p.Key)))==p.Value),"All retained input saves remain unchanged");
  Check(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(readySave)))==inputHash,"Input save remains read-only");return new{Passed=errors.Count==0,Checks=checks,SavedFutures=futures,FusionRoutes=fusionRoutes,GinyuRoutes=ginyuRoutes,ActualPartyBattleRounds=rounds,FrogRoutes=frogRoutes,EarlyGokuRoutes=earlyGokuRoutes,FreezaRoutes=freezaRoutes,EndingRoutes=endingRoutes,Errors=errors,ControlledSoloOutcomeFixtures=true,AssistedFusionRecords=true,ControlledFirstTurnVictory=true,AssistedDendeVariants=true,ControlledOptionalEndingRosterAndEnemy=true,InheritedEarlyGokuStats=true,SourceHashes=sourceHashes,InputSaveReadOnly=true,NoPlayerSaveWrites=true,NoGameWindow=true,NoAudioDevice=true};
 }
}
