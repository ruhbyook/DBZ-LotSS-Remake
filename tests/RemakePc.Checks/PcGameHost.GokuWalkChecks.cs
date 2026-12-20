using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakePc;
internal sealed partial class PcGameHost
{
 internal static object VerifyGokuWalk(PcContent content,string input,string output)
 {
  Directory.CreateDirectory(output);var checks=0;var futures=0;var frames=0;var pages=0;var routes=0;
  void Check(bool ok,string why){checks++;if(!ok)throw new InvalidDataException(why);}
  var digest=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(input)));var loaded=PcSession.LoadSave(content,File.ReadAllText(input));
  List<PcFighter> Clone(IEnumerable<PcFighter> p)=>JsonSerializer.Deserialize<List<PcFighter>>(JsonSerializer.Serialize(p))!;
  PcSession Fixture(bool flying)
  {
   var g=PcSession.New(content,skipOpening:true);g.State.Map=16;g.State.X=1920;g.State.Y=896;g.State.WorldPlayerGroup=1;g.State.Flying=flying;
   g.State.Party=Clone(loaded.State.Party.Where(p=>(p.RosterIdentity??p.Curve) is 1 or 3 or 4 or 5 or 6));g.State.StoredParty=Clone(loaded.State.StoredParty);
   g.State.StoredParty.RemoveAll(p=>p.Curve==0);g.State.StoredParty.Add(PcFighter.Create(content.Data,57,0,36));
   foreach(var p in g.State.Party){g.State.StoredParty.RemoveAll(s=>s.Curve==p.Curve);g.State.StoredParty.Add(Clone([p])[0]);}
   g.State.Inventory=loaded.State.Inventory.Where(i=>i.Id is <33 or >40).ToList();g.State.StoredGravityWins=new byte[10];
   g.State.StoryFlags.RemoveWhere(f=>f.StartsWith("quest:")&&int.Parse(f.AsSpan(6))<128);g.State.StoryFlags.UnionWith(["quest:10","quest:14","quest:18","quest:19","quest:20","quest:21","quest:22","quest:23","quest:27","quest:28","quest:31","quest:197"]);return g;
  }
  void Step(PcSession g,Action<PcSession> a)
  {var saved=g.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Walking/flying arrival canonical save.");a(g);a(copy);Check(g.Save()==copy.Save(),"Walking/flying arrival saved future.");futures++;}
  string Stats(PcFighter p)=>JsonSerializer.Serialize(new{p.Id,p.Curve,p.Level,p.Hp,p.MaxHp,p.Ki,p.MaxKi,p.Bp,p.Experience});
  void Save(PcSession g,string name)=>File.WriteAllText(Path.Combine(output,name+".pcsave.json"),g.Save());
  foreach(var flying in new[]{false,true})
  {
   var g=Fixture(flying);var tag=flying?"flying":"walking";var stock=JsonSerializer.Serialize(g.State.Inventory);var gokuBefore=Stats(g.State.StoredParty.Single(p=>p.Curve==0));Save(g,tag+"-before");
   Step(g,s=>s.Move(0,0));Check(g.State.Story?.GokuCapsule is{Script:50}&&g.QuestFlag(34),"Northern rendezvous starts Goku arrival on foot and in flight.");
   Check(g.QuestFlag(8)==flying&&g.State.Story.GokuCapsule!.Phase==(flying?PcGokuCapsulePhase.Landing:PcGokuCapsulePhase.PrepareFadeOut),"Only flying arrival requests the source landing sequence.");Save(g,tag+"-triggered");
   var initialPhase=g.State.Story.GokuCapsule.Phase;var phaseCount=0;
   while(g.State.Story?.GokuCapsule is{} n&&n.Phase!=PcGokuCapsulePhase.GinyuBattleRequest)
   {
    Check(phaseCount++<3000,"Goku arrival reaches next battle handoff.");
    void Advance(PcSession s){if(s.NamekStoryConfirmation){s.ContinueNamekStoryPage();}else if(s.State.Dialogue is not null)s.AdvanceDialogue();else if(s.StoryNeedsTicks)s.TickStory();else throw new InvalidDataException("Arrival lost its continuation.");}
    if(g.NamekStoryConfirmation||g.State.Dialogue is not null){pages++;Step(g,Advance);}else if(frames%37==0||n.Phase!=initialPhase){Step(g,Advance);initialPhase=n.Phase;}else Advance(g);frames++;
    if(n.Phase==PcGokuCapsulePhase.Playback&&n.Frame==100)Save(g,tag+"-movie");
   }
   Check(g.State.Story?.GokuCapsule?.Phase==PcGokuCapsulePhase.GinyuBattleRequest&&g.State.Party is{Count:1}&&g.State.Party[0].Curve==0,"Both approaches finish the original arrival and restore trained Goku for Ginyu.");
   Check(JsonSerializer.Serialize(g.State.Inventory)==stock&&Stats(g.State.StoredParty.Single(p=>p.Curve==0))==gokuBefore,"Arrival grants no extra inventory or trained-Goku stat changes.");Save(g,tag+"-ginyu-ready");routes++;
  }
  foreach(var flying in new[]{false,true})
  {
   var g=Fixture(flying);g.State.StoryFlags.Add("quest:34");Step(g,s=>s.Move(0,0));Check(g.State.Story is null,"Completed Goku arrival cannot repeat.");
  }
  Check(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(input)))==digest,"Actual player save remains unchanged.");
  return new{Passed=true,Checks=checks,SavedFutures=futures,Frames=frames,Pages=pages,Routes=routes,WalkingTrigger=true,FlyingLandingRetained=true,RepeatGuard=true,AssistedLaterChapterFixture=true,InputSha256=digest,PlayerFilesUntouched=true,NoGameWindow=true,NoAudioDevice=true};
 }
}
