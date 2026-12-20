using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakePc;
internal sealed partial class PcGameHost
{
 internal static object VerifyNamekLogic(PcContent content,string input,string output)
 {
  Directory.CreateDirectory(output);var checks=0;var futures=0;var frames=0;var checkpoints=0;
  void Check(bool ok,string why){checks++;if(!ok)throw new InvalidDataException(why);}
  var raw=File.ReadAllText(input);var digest=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(input)));var loaded=PcSession.LoadSave(content,raw);
  List<PcFighter> Clone(IEnumerable<PcFighter> p)=>JsonSerializer.Deserialize<List<PcFighter>>(JsonSerializer.Serialize(p))!;
  PcSession Arrival(bool held,bool full=false)
  {
   var g=PcSession.New(content,skipOpening:true);g.State.Map=9;g.State.WorldPlayerGroup=1;g.State.X=384;g.State.Y=880;g.State.Facing=3;
   g.State.Party=Clone(loaded.State.Party.Where(p=>(p.RosterIdentity??p.Curve) is not(0 or 9 or 10 or 11 or 12)));g.State.StoredParty=Clone(g.State.Party);
   g.State.Story=new(){Stage=PcStoryStage.NamekJourney,Namek=new(){PartyOrder=g.State.Party.Select(p=>p.Curve!.Value).ToArray()},Scene=new(){Kind=PcEarlySceneKind.NamekFieldEntry,Step=4,Timer=47}};
   g.State.Inventory=full?Enumerable.Range(0,24).Select(_=>new PcInventoryItem(1,64)).ToList():[];if(held){if(full)g.State.Inventory.RemoveAt(23);g.State.Inventory.Add(new(23,80));}
   g.State.StoryFlags.UnionWith(["chapter:namek","namek:arrival-flags-v2","quest:197"]);foreach(var p in g.State.Party)g.State.StoryFlags.Add($"quest:{p.Curve}");
   return g;
  }
  void Step(PcSession g,Action<PcSession> action)
  {var saved=g.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Canonical Namek progression save.");action(g);action(copy);Check(g.Save()==copy.Save(),"Namek saved future.");futures++;}
  void Save(PcSession g,string name){File.WriteAllText(Path.Combine(output,name+".pcsave.json"),g.Save());checkpoints++;}
  void Finish(PcSession g,int limit=10000)
  {
   for(var i=0;g.State.Story is not null;i++)
   {
    Check(i<limit,"Namek story owner terminates.");
    void Advance(PcSession s){if(s.State.Dialogue?.PendingGift is not null)s.ReplaceForGift(0);else if(s.State.Dialogue is not null)s.AdvanceDialogue();else if(s.StoryNeedsTicks)s.TickStory();else throw new InvalidDataException("No story continuation.");}
    if(i%128==0||g.State.Dialogue is not null)Step(g,Advance);else Advance(g);frames++;
   }
  }
  void Radar(PcSession g,string name)
  {
   Step(g,s=>s.UseFieldUtility(s.State.Inventory.FindIndex(i=>i.Id==23)));for(var i=0;i<3;i++)Step(g,s=>s.TickRadar());
   var expected=new List<PcRadarPoint>();
   expected.Add(g.State.Inventory.Any(i=>i.Id==34)?new(g.State.X,g.State.Y):new(2432,584));
   expected.Add(g.State.Inventory.Any(i=>i.Id==38)?new(g.State.X,g.State.Y):new(560,2196));if(!g.QuestFlag(153))expected.Add(new(904,320));
   Check(g.State.Radar is{Phase:PcRadarPhase.Active} r&&r.Points.SequenceEqual(expected),"Native radar shows actual first-map ball locations, updates owned balls and removes departed Freeza marker.");
   Save(g,name);var pixels=PcFieldRenderer.Render(g,256,239);PcRadarRenderer.Overlay(g,pixels,256,239);var copy=PcSession.Restore(content,g.Save());var replay=PcFieldRenderer.Render(copy,256,239);PcRadarRenderer.Overlay(copy,replay,256,239);Check(pixels.SequenceEqual(replay),"Native radar markers survive saving with identical pixels.");
   Step(g,s=>s.TickRadar(closePressed:true));
  }
  PcSession? main=null;
  foreach(var held in new[]{false,true})foreach(var full in new[]{false,true})
  {
   var g=Arrival(held,full);Save(g,$"arrival-{held}-{full}");Step(g,s=>s.TickStory());Finish(g);
   Check(g.State.Story is null&&g.State.Inventory.Count(i=>i.Id==23)==1&&g.QuestFlag(6)&&Enumerable.Range(0,6).All(i=>!g.QuestFlag(i))&&!g.QuestFlag(7),"Both held/gift Scouter paths clear temporary roster flags before field control.");
   Check(g.VisibleNpcs.Any(n=>n.Id==60)&&!g.VisibleNpcs.Any(n=>n.Id==62),"New arrival exposes standing Namekians and hides wounded copies.");
   var old=Arrival(held,full);old.State.StoryFlags.Remove("namek:arrival-flags-v2");if(!old.State.StoryFlags.Remove("quest:0"))old.State.StoryFlags.Add("quest:0");var restored=PcSession.Restore(content,old.Save());
   Check(restored.State.StoryFlags.Contains("namek:arrival-flags-v2"),"Older mid-arrival scratch migrates.");restored.TickStory();Finish(restored);Check(!restored.QuestFlag(3)&&!restored.QuestFlag(4)&&!restored.QuestFlag(5),"Older mid-arrival continuation also cleans flags.");
   if(!held)
   {
    var gift=Arrival(false,full);gift.TickStory();gift.State.StoryFlags.Remove("namek:arrival-flags-v2");gift.State.StoryFlags.Add("quest:0");Save(gift,$"legacy-gift-{full}");
    var migrated=PcSession.Restore(content,gift.Save());Check(migrated.State.Story?.Scene?.Step==5&&!migrated.QuestFlag(0),"Old pending Scouter gift migrates before stricter source validation.");Finish(migrated);Check(!migrated.QuestFlag(3)&&migrated.QuestFlag(6)&&migrated.State.Inventory.Count(i=>i.Id==23)==1,"Old pending gift completes once with clean chapter flags.");
   }
   if(held&&!full)main=g;
  }
  var game=main!;Save(game,"clean-arrival");Radar(game,"radar-arrival");
  game.State.X=336;game.State.Y=896;Step(game,g=>g.Move(0,0));Check(game.State.Story is null&&!game.QuestFlag(24),"Ship encounter unavailable on first arrival.");
  game.State.X=850;game.State.Y=300;Step(game,g=>g.Move(0,0));Check(game.State.Story?.Stage==PcStoryStage.NamekVillage,"Native village contact starts rescue/chase owner.");Finish(game);
  Check(game.QuestFlag(7)&&!game.QuestFlag(3)&&!game.QuestFlag(28)&&game.State.Party.Any(p=>(p.RosterIdentity??p.Curve)==11),"Dende rescue does not invent Cargo rescue or a prior Namekian approach.");Save(game,"after-dende");Radar(game,"radar-after-dende");
  game.State.X=2432;game.State.Y=604;game.State.Facing=1;Step(game,g=>g.Talk());while(game.State.Story is null&&game.State.Dialogue is not null)Step(game,g=>g.AdvanceDialogue());
  Check(game.State.Story?.Survivors?.Phase==PcNamekSurvivorPhase.FriendlyReward,"Untouched Namekians take friendly no-donation route after Dende.");Finish(game);Check(game.State.Inventory.Any(i=>i.Id==34),"Two-star Dragon Ball received at original northeastern village.");Save(game,"after-two-star");
  // Assisted position at the already-passed boulder corridor; no movement/terrain bypass is claimed.
  game.State.X=560;game.State.Y=2216;for(var i=0;i<8&&game.State.Map==9;i++)Step(game,g=>g.Move(0,-1));Check(game.State.Map==10,"Original southwestern entrance leads into cave10.");
  game.State.X=1408;game.State.Y=400;game.State.Facing=1;game.State.StoryFlags.Add("quest:20");game.State.FieldEncounterInitialized=false;
  Step(game,g=>g.Move(0,-1));Check(game.State.Story?.Stage==PcStoryStage.NamekCaveBall,"Actual cave-ball contact starts native pickup.");Finish(game);Check(game.State.Inventory.Any(i=>i.Id==38)&&game.QuestFlag(0),"Six-star Dragon Ball at original cave end.");Save(game,"after-six-star");
  game.State.X=1408;game.State.Y=16;Step(game,g=>g.Move(0,-1));Check(game.State.Map==9&&game.State.X==560&&game.State.Y==2216,"Actual cave exit returns to original first-map entrance.");Save(game,"before-cui");
  var beforeCui=game.Save();Step(game,g=>g.Move(0,0));Check(game.State.Story?.Stage==PcStoryStage.NamekCui,"Cui is the first boss requested after leaving cave with the six-star ball.");
  while(game.StoryNeedsTicks)Step(game,g=>g.TickStory());while(game.State.Dialogue is not null)Step(game,g=>g.AdvanceDialogue());Check(game.State.Battle?.Encounter==36,"Cui dialogue reaches original encounter36.");Save(game,"cui-battle");
  // Explicit controlled boss milestone. This tests story guards, not an earned combat victory.
  game=PcSession.Restore(content,beforeCui);game.State.StoryFlags.Add("quest:29");game.State.X=336;game.State.Y=896;Step(game,g=>g.Move(0,0));
  Check(game.State.Story is null&&!game.QuestFlag(24),"Even after both balls and Cui, ship fight waits for Cargo.");Save(game,"waiting-for-cargo");Radar(game,"radar-both-balls");
  Step(game,g=>g.EnterRoom(40));game.State.X=120;game.State.Y=92;game.State.Facing=1;Step(game,g=>g.Search());Check(game.State.Story?.Stage==PcStoryStage.NamekChild,"Original pot search finds Cargo.");Finish(game);
  Check(game.QuestFlag(3)&&game.State.Party.Any(p=>(p.RosterIdentity??p.Curve)==12),"Cargo construction supplies real roster identity12 before ship gate opens.");Step(game,g=>g.ExitRoom());Save(game,"cargo-rescued");
  game.State.X=800;game.State.Y=1500;for(var t=0;t<128&&game.State.Dialogue is null;t++)game.Move(0,0);Check(game.State.Dialogue?.Script==209,"Return-to-ship reminder only after all milestones.");while(game.State.Dialogue is not null)Step(game,g=>g.AdvanceDialogue());
  game.State.X=336;game.State.Y=896;Step(game,g=>g.Move(0,0));Check(game.State.Story?.Stage==PcStoryStage.NamekDodoria,"Dodoria starts at ship after genuine Cargo rescue.");Save(game,"dodoria-ready");
  var broken=Arrival(true);broken.State.Story=null;broken.State.StoryFlags.Remove("namek:arrival-flags-v2");broken.State.StoryFlags.UnionWith(["quest:3","quest:7","quest:27","quest:29","quest:0"]);
  var stock=JsonSerializer.Serialize(new{broken.State.Party,broken.State.StoredParty,broken.State.Inventory});var repaired=PcSession.Restore(content,broken.Save());
  Check(!repaired.QuestFlag(3)&&repaired.State.StoryFlags.Contains("namek:repaired-premature-cargo")&&JsonSerializer.Serialize(new{repaired.State.Party,repaired.State.StoredParty,repaired.State.Inventory})==stock,"Unambiguous older false Cargo flag repairs without resource changes.");
  var control=Arrival(true);control.State.Story=null;control.State.StoryFlags.Remove("namek:arrival-flags-v2");control.State.StoryFlags.UnionWith(["quest:0","quest:3","quest:7","quest:27","quest:29"]);control.Move(0,0);Check(!control.QuestFlag(3)&&control.State.Story is null,"Returning ordinary field control repairs the false Cargo flag before checking the ship trigger.");
  var earned=JsonSerializer.Deserialize<PcSave>(broken.Save())!;earned.StoredParty.Add(new(){Id=84,Curve=12,RosterIdentity=12,Hp=0,MaxHp=51,Ki=0,MaxKi=6,Bp=0,Level=0,Unavailable=true});
  Check(PcSession.Restore(content,JsonSerializer.Serialize(earned)).QuestFlag(3),"Genuine Cargo rescue, including stored KO record, remains earned.");
  Check(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(input)))==digest,"Actual player save stays untouched.");
  return new{Passed=true,Checks=checks,SavedFutures=futures,Frames=frames,Checkpoints=checkpoints,ScouterRoutes=4,LegacyArrivalRoutes=4,LegacyGiftRoutes=2,NativeRadarContexts=3,ArrivalThroughCuiAndCargo=true,ControlledBossMilestones=1,AssistedPositions=true,NoEarnedCampaignClaim=true,PlayerSaveReadOnly=true,InputSha256=digest,CurrentSaveCargoFlagRepaired=loaded.State.StoryFlags.Contains("namek:repaired-premature-cargo"),NoGameWindow=true,NoAudioDevice=true};
 }
}
