using System.Text.Json;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakePc;
internal sealed partial class PcGameHost
{
 internal static object VerifyNamekNpcAnimations(PcContent content,string output)
 {
  Directory.CreateDirectory(output);var checks=0;var futures=0;var frames=0;var routes=0;
  void Check(bool ok,string why){if(!ok)throw new InvalidDataException(why);checks++;}
  void Step(PcSession g,Action<PcSession> action){var saved=g.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Canonical NPC save");action(g);action(copy);Check(copy.Save()==g.Save(),"Exact NPC saved future");_=PcSession.Restore(content,g.Save());futures++;}
  void Save(PcSession g,string tag)=>File.WriteAllText(Path.Combine(output,tag+".pcsave.json"),g.Save());
  PcSession Ship(){var g=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;g.State.Map=62;g.State.RoomDoor=159;g.State.X=128;g.State.Y=88;g.State.Facing=1;g.State.WorldPlayerGroup=0;g.State.GokuShipField=new(){NamekOrder=[1]};g.State.StoredParty=[PcFighter.Create(content.Data,9,1,20)];g.State.Party=[PcFighter.Create(content.Data,57,0,20)];g.State.Party[0].Hp=1;g.State.Party[0].Ki=0;return PcSession.Restore(content,g.Save());}
  foreach(var accept in new[]{false,true})
  {
   var g=Ship();var p=g.State.Party[0];var hp=p.Hp;var ki=p.Ki;Step(g,s=>s.Talk());while(g.State.Dialogue?.Choice is null)Step(g,s=>s.AdvanceDialogue());Check(g.State.Dialogue is{Script:291,Choice:37},"Actual ship NPC reaches Eat/Nothing choice");Save(g,"food-choice");Step(g,s=>s.ChooseDialogue(accept?0:1));routes++;
   if(!accept){Check(!g.HealerServiceActive&&g.State.Party[0].Hp==hp&&g.State.Party[0].Ki==ki,"Nothing declines without healing or fade");while(g.State.Dialogue is not null)Step(g,s=>s.AdvanceDialogue());continue;}
   Check(g.HealerServiceActive&&g.State.Party[0].Hp==p.MaxHp&&g.State.Party[0].Ki==p.MaxKi,"Eat restores HP/Ki before its original fade");var ticks=0;var seen=new HashSet<int>();
   while(g.HealerServiceActive){Check(++ticks<=131&&g.CurrentDialoguePage is null,"Finite food fade hides following dialogue");seen.Add(g.HealerServiceBrightness);if(ticks is 1 or 9 or 34 or 98 or 131){Save(g,"food-"+ticks);File.WriteAllBytes(Path.Combine(output,"food-"+ticks+".rgba"),PcFieldRenderer.Render(g));frames++;}Step(g,s=>s.TickDialogue());}
   Check(ticks==131&&seen.Count==16&&g.State.Dialogue is{Script:292,WaitTicks:0},"33/64/33 fades and separate completion request the original farewell without an invented wait");Save(g,"food-farewell");while(g.State.Dialogue is not null)Step(g,s=>s.AdvanceDialogue());Check(g.State.RoomDoor==159&&g.State.Story is null,"Food returns field control in the ship");
  }
  // Existing post-meal64-tick saves keep their canonical, already resolved history.
  var legacy=Ship();legacy.State.Dialogue=new(){Script=292,WaitTicks=64};var old=legacy.Save();Check(PcSession.Restore(content,old).Save()==old,"Earlier food wait saves remain canonical");for(var i=0;i<64;i++)Step(legacy,s=>s.TickDialogue());Check(legacy.State.Dialogue is{Script:292,WaitTicks:0},"Earlier food wait still completes");
  foreach(var flags in new byte[]{0xC0,0x80,0xE0,0xE4})foreach(var rage in new byte[]{1,63})
  {
   var g=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;g.State.Map=9;g.State.WorldPlayerGroup=1;g.State.Party=Enumerable.Range(0,9).Select(_=>PcFighter.Create(content.Data,9,1,20)).ToList();var oldFighter=g.State.Party[8];oldFighter.BodyFlags=flags;oldFighter.PowerCard=(byte?)((flags&32)!=0?6:null);oldFighter.BattlePowerBackup=oldFighter.PowerCard is null?null:oldFighter.Bp;oldFighter.BattleRage=rage;oldFighter.BattleDefense=29;oldFighter.BattleFavorite=6;oldFighter.Status=0x85;oldFighter.ActionCursor=3;g.EnterRoom(40);g.State.X=112;g.State.Y=96;g.State.Facing=1;
   Step(g,s=>s.Search());var guard=0;while(g.State.Story?.Child is{Phase:<PcNamekChildPhase.Appearance}){Check(++guard<40,"Cargo spawn terminates");if(g.State.Dialogue is not null)Step(g,s=>s.AdvanceDialogue());else Step(g,s=>s.TickStory());}
   var child=g.State.Party[8];var record=child.ToRecord(content.Data);Check(record.SlotFlags==0xC0&&record.PriorityValue==1&&child.PowerCard is null,"Cargo resets old KO/boost/rage slot metadata");Check(child.Status==0x85&&child.ActionCursor==3&&record.FavoriteCardStyle==6&&record.DefenseScale==29,"Cargo retains the original untouched tail fields");Save(g,$"cargo-{flags}-{rage}");while(g.State.Story is not null){if(g.State.Dialogue is not null)Step(g,s=>s.AdvanceDialogue());else Step(g,s=>s.TickStory());}Check(g.QuestFlag(3)&&g.QuestFlag(5)&&g.State.Party.Count==9,"Cargo rescue completes once at full capacity");routes++;
  }
  return new{Passed=true,Checks=checks,Routes=routes,SavedFutures=futures,RenderedFrames=frames,AssistedFixtures=true,NoPlayerSaveWrites=true,NoGameWindow=true,NoAudioDevice=true};
 }
}
