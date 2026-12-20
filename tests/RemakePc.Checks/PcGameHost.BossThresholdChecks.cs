using System.Text.Json;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakePc;
internal sealed partial class PcGameHost
{
 internal static object VerifyBossThreshold(PcContent content,string output)
 {
  Directory.CreateDirectory(output);var checks=0;var futures=0;var errors=new List<string>();
  void Check(bool ok,string why){checks++;if(!ok)errors.Add(why);}
  void Step(PcSession g,Action<PcSession> action){var saved=g.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Canonical Zarbon save");action(g);action(copy);Check(copy.Save()==g.Save(),"Exact Zarbon saved future");futures++;}
  void Save(PcSession g,string tag)=>File.WriteAllText(Path.Combine(output,tag+".pcsave.json"),g.Save());
  void Dialogue(PcSession g){var script=g.State.Dialogue?.Script;for(var i=0;g.State.Dialogue?.Script==script&&i<100;i++)Step(g,s=>s.AdvanceDialogue());}
  var z=PcSession.New(content,skipOpening:true);z.State.TestAssisted=true;z.State.Map=11;z.State.X=856;z.State.Y=984;z.State.WorldPlayerGroup=1;z.State.Party=[PcFighter.Create(content.Data,9,1,25)];z.State.StoredParty=[PcFighter.Create(content.Data,57,0,25)];z.State.StoryFlags.Add("quest:2");z.State.PendingFieldScript=46;z.ContinuePendingStory();
  for(var i=0;z.State.Dialogue is null&&i<500;i++)z.TickStory();Dialogue(z);Dialogue(z);Check(z.State.Story?.Zarbon?.Phase==PcZarbonPhase.FirstBattle,"Original Zarbon opening enters first form");
  var template=z.Save();PcSession? selected=null;var attempts=0;
  foreach(var bp in new[]{100L,1000L,10000L,30000L})
  {
   for(var latch=0;latch<16&&selected is null;latch++)
   {
    var g=PcSession.Restore(content,template);g.State.Party[0].Bp=bp;g.State.AttackRandom=(byte)latch;g.State.Hand=Enumerable.Range(0,5).Select(_=>new PcCard(1,8,0)).ToList();var foe=g.State.Battle!.Enemies[0];foe.Hp=31;foe.Status=255;foe.Attack=1;var before=g.Save();g.CommitRound([new(0,0,0,0)]);attempts++;
    if(g.State.Battle!.Enemies[0].Hp is >0 and <=30&&g.State.Battle.Events.Any(e=>!e.EnemyActor&&e.Damage>0))
    {selected=PcSession.Restore(content,before);Save(selected,"zarbon-before-threshold");Step(selected,s=>s.CommitRound([new(0,0,0,0)]));}
   }
   if(selected is not null)break;
  }
  Check(selected is not null,"Ordinary nonlethal player hit crosses Zarbon threshold");
  if(selected is null)return new{Passed=false,Checks=checks,Attempts=attempts,Errors=errors};
  var battle=selected.State.Battle!;Check(battle.Enemies[0] is{Hp:30,BodyFlags:0},"Zarbon retains30HP and leaves the combat roster at the source boundary");
  while(selected.State.Battle is{} b&&b.EventCursor<b.Events.Count)Step(selected,s=>s.AdvanceEvent());
  Check(selected.State.Phase==PcPhase.Victory,"Threshold hit completes first-form battle without a lethal hit");Save(selected,"zarbon-threshold-result");
  var xp=selected.State.Party[0].Experience;
  if(selected.State.Phase==PcPhase.Victory)
  {
   Step(selected,s=>s.CompleteVictory());while(selected.State.Battle?.RewardReceipt is not null)Step(selected,s=>s.AdvanceEvent());
   Check(selected.State.Dialogue?.Script==65536+314&&selected.State.Party[0].Experience==xp+content.Data.Actor(30).Experience,"Threshold grants one ordinary reward and transformation threat");Save(selected,"zarbon-threshold-threat");Dialogue(selected);Check(selected.State.Dialogue?.Script==65536+61,"Original transformation announcement follows threshold");Dialogue(selected);
   for(var i=0;selected.TransformationActive&&i<1800;i++){if(i%37==0)Step(selected,s=>s.TickStory());else selected.TickStory();}
   Check(selected.State.Story?.Zarbon?.Phase==PcZarbonPhase.SecondBattle&&selected.State.Battle is{Encounter:57}&&selected.State.Battle.Enemies[0].Id==31,"Threshold transition reaches fresh transformed Zarbon");Save(selected,"zarbon-transformed-battle");
  }
  return new{Passed=errors.Count==0,Checks=checks,SavedFutures=futures,Attempts=attempts,Errors=errors,OrdinaryHit=true,AssistedThresholdFixture=true,NoPlayerSaveWrites=true,NoGameWindow=true,NoAudioDevice=true};
 }
}
