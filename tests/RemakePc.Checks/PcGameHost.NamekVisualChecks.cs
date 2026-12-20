using System.Text.Json;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakePc;
internal sealed partial class PcGameHost
{
 internal static object VerifyNamekVisuals(PcContent content,string manifest,string output)
 {
  Directory.CreateDirectory(output);using var config=JsonDocument.Parse(File.ReadAllBytes(manifest));var c=config.RootElement;var checks=0;var frames=0;var futures=0;var pixels=0L;
  void Check(bool ok,string why){checks++;if(!ok)throw new InvalidDataException(why);}
  void Compare(byte[] rgba,string argbFile){var argb=File.ReadAllBytes(argbFile);Check(rgba.Length==256*239*4&&argb.Length==rgba.Length,"Complete239-row original picture dimensions");for(var at=0;at<rgba.Length;at+=4){if(rgba[at]>>3!=argb[at+2]>>3||rgba[at+1]>>3!=argb[at+1]>>3||rgba[at+2]>>3!=argb[at]>>3)throw new InvalidDataException($"SNES pixel differs at {argbFile}/{at/4%256}/{at/1024}");pixels++;}frames++;}
  void Step(PcSession g,Action<PcSession> action){var saved=g.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Canonical visual checkpoint");action(g);action(copy);Check(copy.Save()==g.Save(),"Exact visual saved future");futures++;}
  foreach(var field in c.GetProperty("Fields").EnumerateArray())
  {var g=PcSession.Restore(content,File.ReadAllText(field.GetProperty("Save").GetString()!));var rgba=PcFieldRenderer.Render(g,256,239);File.WriteAllBytes(Path.Combine(output,"field-"+g.State.Map+".rgba"),rgba);Compare(rgba,field.GetProperty("Argb").GetString()!);Check(PcSession.Restore(content,g.Save()).Save()==g.Save(),"Field comparison preserves canonical save");}
  var game=PcSession.New(content,skipOpening:true);game.State.TestAssisted=true;game.State.Map=9;game.State.X=896;game.State.Y=328;game.State.WorldPlayerGroup=1;game.State.Party=[PcFighter.Create(content.Data,9,1,15)];game.State.StoredParty=[];game.State.PendingFieldScript=22;game.ContinuePendingStory();
  void Until(PcVillagePhase phase){for(var guard=0;game.State.Story?.Village?.Phase!=phase;guard++){Check(guard<1000,"Village control reaches next film");if(game.State.Dialogue is{WaitTicks:>0})game.TickDialogue();else if(game.State.Dialogue is not null)game.AdvanceDialogue();else game.TickStory();}}
  foreach(var scene in c.GetProperty("Scenes").EnumerateArray())
  {
   var first=scene.GetProperty("Property").GetString()=="FirstBattleFrames";var phase=first?PcVillagePhase.FirstBattle:PcVillagePhase.SecondBattle;Until(phase);var count=first?487:243;var rows=scene.GetProperty("Rows").EnumerateArray().ToArray();Check(rows.Length==count,"Original complete film catalogue");var folder=scene.GetProperty("SourceCapture").GetString()!;
   for(var index=0;index<count;index++)
   {
    Check(game.State.Story!.Village!.Phase==phase&&game.State.Story.Village.Timer==index,"Actual story owner displays each picture once");var saved=game.Save();var rgba=PcEarlyStoryRenderer.Render(game);Compare(rgba,Path.Combine(folder,$"frame{rows[index].GetProperty("SourceFrame").GetInt32():D4}.argb32"));Check(game.Save()==saved,"Rendering does not change game state");
    if(index%61==0||index==count-1){var copy=PcSession.Restore(content,saved);Check(PcEarlyStoryRenderer.Render(copy).SequenceEqual(rgba),"Saved movie resumes the exact SNES picture");File.WriteAllText(Path.Combine(output,$"{phase}-{index}.pcsave.json"),saved);File.WriteAllBytes(Path.Combine(output,$"{phase}-{index}.rgba"),rgba);Step(game,s=>s.TickStory());}else game.TickStory();
   }
  }
  Until(PcVillagePhase.Pursuit);Check(game.State.Story!.Village!.Pursuit is not null,"Corrected films remain connected through Dende rescue into Dodoria chase");File.WriteAllText(Path.Combine(output,"chase.pcsave.json"),game.Save());
  return new{Passed=true,Checks=checks,ComparedPictures=frames,Compared15BitPixels=pixels,SavedFutures=futures,Source="Actual pinned BSNES frame buffers, ordered exact actor/background stage match; not wall-clock equality",AssistedFixtures=true,NoPlayerSaveWrites=true,NoGameWindow=true,NoAudioDevice=true};
 }
}
